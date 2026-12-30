using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using UWUVCI.Core.Injection;

namespace UWUVCI.Mac.Services;

/// <summary>What is known about a ROM when looking for its artwork.</summary>
/// <param name="GameCode">Four character code from the ROM header. It is untrusted.</param>
/// <param name="MenuName">Name drawn on a placeholder when no artwork exists.</param>
/// <param name="Names">File, database and header names, used to search libretro-thumbnails.</param>
/// <param name="Region">"USA", "Europe" or "Japan".</param>
/// <param name="Players">Number of players for the "Players" line of the TV screen, 0 when not known.</param>
/// <param name="Console">NES, SNES, N64 or Genesis, which decides where the pictures come from and the Virtual Console frame around them.</param>
public sealed record ArtRequest(string GameCode, string MenuName, IReadOnlyList<string> Names, string Region, int Players = 0,
    GameConsole Console = GameConsole.N64);

/// <summary>Images ready for the Wii U menu: file paths, null only when nothing could be written.</summary>
/// <param name="Icon">The menu icon.</param>
/// <param name="TvBoot">The TV boot screen, also used on the GamePad.</param>
/// <param name="Logo">The boot logo.</param>
/// <param name="Note">Where they came from, shown to the user.</param>
public sealed record GameArtFiles(string? Icon, string? TvBoot, string? Logo, string Note);

/// <summary>The name and artwork of a game, so the user does not have to type or find them.</summary>
public static partial class GameArt
{
    private const string Community = "https://raw.githubusercontent.com/UWUVCI-PRIME/UWUVCI-IMAGES/master/n64/";
    private const string Libretro = "https://raw.githubusercontent.com/libretro-thumbnails/Nintendo_-_Nintendo_64/master/";
    private const string LibretroGenesis = "https://raw.githubusercontent.com/libretro-thumbnails/Sega_-_Mega_Drive_-_Genesis/master/";
    private const string LibretroNes = "https://raw.githubusercontent.com/libretro-thumbnails/Nintendo_-_Nintendo_Entertainment_System/master/";
    private const string LibretroSnes = "https://raw.githubusercontent.com/libretro-thumbnails/Nintendo_-_Super_Nintendo_Entertainment_System/master/";
    private const int MaxNameLength = 100;
    private const int MaxLinkBytes = 512;

    private enum Kind { Icon, Tv, Logo }

    private sealed record Slot(string File, int Width, int Height, string Folders, Kind Kind);

    // Folders: the libretro kinds to try, best first. The icon and the TV screen go inside the Virtual Console template.
    private static readonly Slot IconSlot = new("iconTex.png", 128, 128, "b", Kind.Icon);
    private static readonly Slot TvSlot = new("bootTvTex.png", 1280, 720, "tsb", Kind.Tv);
    private static readonly Slot LogoSlot = new("bootLogoTex.png", 170, 42, "l", Kind.Logo);

    // Bump when the composition changes, so that images made by an older one are not reused.
    private const string Composition = "v3";

    private static byte[]? Compose(Slot slot, byte[] picture, ArtRequest request) => slot.Kind switch
    {
        Kind.Icon => ArtComposer.VcIcon(picture),
        Kind.Tv => ArtComposer.VcTv(picture, request.MenuName, request.Players, Frame(request)),
        _ => ArtComposer.Fit(picture, slot.Width, slot.Height),
    };

    // The N64 frame is ArtComposer's own; the NES and SNES ones are those of the Windows app, SNES by region.
    private static byte[]? Frame(ArtRequest request)
    {
        if (request.Console == GameConsole.N64) return null;
        var name = request.Console == GameConsole.Genesis ? "vc-tv-genesis.png"
            : request.Console == GameConsole.Nes ? "NES.png"
            : request.Region switch { "Europe" => "SNES-PAL.png", "Japan" => "SFAM.png", _ => "SNES-USA.png" };
        using var stream = typeof(GameArt).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"Embedded {name} is missing.");
        var bytes = new byte[stream.Length];
        stream.ReadExactly(bytes);
        return bytes;
    }

    /// <summary>
    /// Gets every menu image of a game: from UWUVCI-IMAGES by game code, then from libretro-thumbnails by
    /// name, and drawn from the name when neither has it. Downloads are cached under <paramref name="cacheDir"/>.
    /// </summary>
    /// <param name="http">Client used for the downloads.</param>
    /// <param name="cacheDir">Folder that keeps the images.</param>
    /// <param name="request">The game.</param>
    /// <param name="ct">Cancels the downloads.</param>
    public static async Task<GameArtFiles> FetchAsync(HttpClient http, string cacheDir, ArtRequest request, CancellationToken ct)
    {
        // UWUVCI-IMAGES is by N64 game code; a request for another console has none.
        var (icon, tv) = await FromCommunityAsync(http, cacheDir, request.GameCode, ct).ConfigureAwait(false);
        var community = icon is not null || tv is not null;
        var libretro = false;
        var drawn = false;

        async Task<string?> CompleteAsync(string? have, Slot slot)
        {
            if (have is not null) return have;
            if (await FromLibretroAsync(http, cacheDir, request, slot, ct).ConfigureAwait(false) is { } found)
            {
                libretro = true;
                return found;
            }
            drawn = true;
            var path = Path.Combine(cacheDir, "drawn", Hash($"{CacheKey(request)}|{Composition}"), slot.File);
            var card = slot.Kind == Kind.Logo
                ? ArtComposer.Placeholder(request.MenuName, slot.Width, slot.Height)
                : Compose(slot, ArtComposer.Placeholder(request.MenuName, 640, 480), request);
            return card is null ? null : await SaveAsync(path, card, ct).ConfigureAwait(false);
        }

        icon = await CompleteAsync(icon, IconSlot).ConfigureAwait(false);
        tv = await CompleteAsync(tv, TvSlot).ConfigureAwait(false);
        var logo = await CompleteAsync(null, LogoSlot).ConfigureAwait(false);

        var sources = string.Join(" and ",
            new[] { community ? "UWUVCI-IMAGES" : null, libretro ? "libretro-thumbnails" : null }.OfType<string>());
        var note = sources.Length == 0
            ? "No artwork found online: the images were drawn from the name."
            : $"Artwork from {sources}." + (drawn ? " What neither has was drawn from the name." : "");
        return new(icon, tv, logo, note + " You can replace or remove any of them.");
    }

    private static async Task<(string?, string?)> FromCommunityAsync(HttpClient http, string cacheDir, string gameCode, CancellationToken ct)
    {
        // The code becomes part of a URL and of a file path.
        if (!GameCode().IsMatch(gameCode)) return (null, null);
        var stem = gameCode[..3];
        string? icon = null, tv = null;
        try
        {
            // ponytail: the Banjo-Tooie (US) pictures there lack the Virtual Console frame, the one such pair found. Skipped, so that
            // title is composed from libretro-thumbnails like the rest.
            foreach (var code in new[] { gameCode, stem + "E", stem + "P", stem + "J" }.Distinct().Where(c => c != "NB7E"))
            {
                async Task<string?> GetAsync(string file)
                {
                    var path = Path.Combine(cacheDir, code, file);
                    if (File.Exists(path)) return path;
                    var bytes = await DownloadAsync(http, Community + code + "/", file, ct).ConfigureAwait(false);
                    return bytes is null ? null : await SaveAsync(path, bytes, ct).ConfigureAwait(false);
                }

                icon = await GetAsync(IconSlot.File).ConfigureAwait(false);
                if (icon is null) continue;
                tv = await GetAsync(TvSlot.File).ConfigureAwait(false);
                break;
            }
        }
        catch (Exception e) when (IsUnavailable(e))
        {
            // The other source may still answer.
        }
        return (icon, tv);
    }

    private static async Task<string?> FromLibretroAsync(HttpClient http, string cacheDir, ArtRequest request, Slot slot, CancellationToken ct)
    {
        // NES and Genesis boxes stand upright and lose their top and bottom in the square icon, and a US Genesis box has a "GENESIS"
        // strip down one side: their icons are title screens, as the Virtual Console's NES icons are.
        var folders = request.Console is GameConsole.Nes or GameConsole.Genesis && slot.Kind == Kind.Icon ? "tsb" : slot.Folders;
        foreach (var kind in folders)
        {
            if (LibretroArt.Find(request.Names, request.Region, kind, request.Console) is not { } name) continue;
            var path = Path.Combine(cacheDir, "libretro", Hash($"{name}|{CacheKey(request)}|{Composition}"), slot.File);
            if (File.Exists(path)) return path;
            var folder = kind switch { 'b' => "Named_Boxarts/", 't' => "Named_Titles/", 's' => "Named_Snaps/", _ => "Named_Logos/" };
            try
            {
                var repository = request.Console switch { GameConsole.Genesis => LibretroGenesis, GameConsole.Nes => LibretroNes, GameConsole.Snes => LibretroSnes, _ => Libretro };
                var bytes = await DownloadAsync(http, repository + folder, name + ".png", ct).ConfigureAwait(false);
                if (bytes is null) continue;
                // A NES, SNES or Genesis screen is stretched to 4:3 first, as a TV showed it. One ArtComposer refuses is left to be refused below.
                if (request.Console != GameConsole.N64 && kind is 't' or 's') bytes = ArtComposer.As4By3(bytes) ?? bytes;
                var composed = Compose(slot, bytes, request);
                if (composed is not null) return await SaveAsync(path, composed, ct).ConfigureAwait(false);
            }
            catch (Exception e) when (IsUnavailable(e))
            {
                return null;
            }
        }
        return null;
    }

    // What the composed image depends on. N64 keys are as they were, so that its cache stays good.
    private static string CacheKey(ArtRequest r) =>
        $"{r.MenuName}|{r.Players}" + (r.Console == GameConsole.N64 ? "" : $"|{r.Console.ToString().ToLowerInvariant()}|{r.Region}");

    /// <summary>Pause before a second and a third try of a download that timed out or failed; tests set it to zero.</summary>
    internal static TimeSpan RetryDelay { get; set; } = TimeSpan.FromMilliseconds(500);

    /// <summary>Gets a file, trying up to three times: raw.githubusercontent.com is sometimes slow enough for a time out.</summary>
    internal static async Task<byte[]?> GetBytesAsync(HttpClient http, string url, CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                using var response = await http.GetAsync(url, ct).ConfigureAwait(false);
                if (response.StatusCode == HttpStatusCode.NotFound) return null;
                response.EnsureSuccessStatusCode();
                return await response.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false);
            }
            catch (Exception e) when (attempt < 3 && !ct.IsCancellationRequested && e is HttpRequestException or TaskCanceledException)
            {
                await Task.Delay(RetryDelay * attempt, ct).ConfigureAwait(false);
            }
        }
    }

    /// <summary>A PNG from a raw GitHub folder, or null when it is not there.</summary>
    private static async Task<byte[]?> DownloadAsync(HttpClient http, string folder, string file, CancellationToken ct, bool follow = true)
    {
        var bytes = await GetBytesAsync(http, folder + Uri.EscapeDataString(file), ct).ConfigureAwait(false);
        if (bytes is null) return null;
        if (bytes.Length > InputGuard.MaxSmallFileBytes) return null;
        if (bytes.AsSpan().StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47])) return bytes;
        // A symlink in the repository arrives as the name of its target, in the same folder.
        if (!follow || bytes.Length > MaxLinkBytes) return null;
        var target = Encoding.UTF8.GetString(bytes).Trim();
        return target.EndsWith(".png", StringComparison.Ordinal) && !target.StartsWith('.') && target.IndexOfAny(['/', '\\']) < 0
            ? await DownloadAsync(http, folder, target, ct, false).ConfigureAwait(false)
            : null;
    }

    private static async Task<string?> SaveAsync(string path, byte[] bytes, CancellationToken ct)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            // Written beside and moved, so an interrupted write is never used as an image.
            // The name is unique because the same game may be fetched twice at once.
            var partial = path + "." + Path.GetRandomFileName();
            await File.WriteAllBytesAsync(partial, bytes, ct).ConfigureAwait(false);
            File.Move(partial, path, true);
            return path;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static bool IsUnavailable(Exception e) =>
        e is HttpRequestException or TaskCanceledException or IOException or UnauthorizedAccessException;

    private static string Hash(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..16];

    /// <summary>
    /// The Wii U menu name for a database or file name: dump tags removed, a trailing article moved
    /// to the front and the subtitle on the second line.
    /// </summary>
    /// <param name="raw">For example "Legend of Zelda, The - Majora's Mask (U) [!]".</param>
    public static string MenuName(string raw)
    {
        var clean = Tags().Replace(raw, "").Replace('_', ' ').Replace('|', ' ');
        var parts = new string(clean.Where(c => !char.IsControl(c)).ToArray()).Trim().Split(" - ", 2);
        var title = TrailingArticle().Replace(parts[0], "$2 $1");
        var name = parts.Length == 2 ? $"{title}|{parts[1]}" : title;
        return name.Length > MaxNameLength ? name[..MaxNameLength].TrimEnd() : name;
    }

    [GeneratedRegex(@"\A[A-Z0-9]{4}\z")]
    private static partial Regex GameCode();

    [GeneratedRegex(@"\s*(\([^)]*\)|\[[^\]]*\])")]
    private static partial Regex Tags();

    [GeneratedRegex(@"\A(.+), (The|A|An)\z")]
    private static partial Regex TrailingArticle();
}
