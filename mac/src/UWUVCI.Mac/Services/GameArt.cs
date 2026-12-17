using System.Net;
using System.Text.RegularExpressions;

namespace UWUVCI.Mac.Services;

/// <summary>Artwork found for a game: cached file paths, null when the repository has none.</summary>
/// <param name="Icon">The menu icon, or null.</param>
/// <param name="TvBoot">The TV boot screen, or null.</param>
public sealed record GameArtFiles(string? Icon, string? TvBoot);

/// <summary>The name and artwork of an N64 game, so the user does not have to type or find them.</summary>
public static partial class GameArt
{
    private const string Source = "https://raw.githubusercontent.com/UWUVCI-PRIME/UWUVCI-IMAGES/master/n64/";
    private const int MaxNameLength = 100;

    /// <summary>
    /// Fetches the icon and TV boot screen from UWUVCI-IMAGES, keeping a copy under <paramref name="cacheDir"/>.
    /// Falls back to the US, EU and JP releases of the same game. Network and disk failures give nothing.
    /// </summary>
    /// <param name="http">Client used for the downloads.</param>
    /// <param name="cacheDir">Folder that keeps the downloaded images.</param>
    /// <param name="gameCode">Four character code from the ROM header. It is untrusted.</param>
    /// <param name="ct">Cancels the download.</param>
    public static async Task<GameArtFiles> FetchAsync(HttpClient http, string cacheDir, string gameCode, CancellationToken ct)
    {
        // The code becomes part of a URL and of a file path.
        if (!GameCode().IsMatch(gameCode)) return new(null, null);
        var stem = gameCode[..3];
        try
        {
            foreach (var code in new[] { gameCode, stem + "E", stem + "P", stem + "J" }.Distinct())
            {
                var icon = await GetAsync(http, cacheDir, code, "iconTex.png", ct).ConfigureAwait(false);
                if (icon is not null)
                    return new(icon, await GetAsync(http, cacheDir, code, "bootTvTex.png", ct).ConfigureAwait(false));
            }
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or IOException or UnauthorizedAccessException)
        {
            // Offline or unwritable cache: the user can still pick images by hand.
        }
        return new(null, null);
    }

    private static async Task<string?> GetAsync(HttpClient http, string cacheDir, string code, string file, CancellationToken ct)
    {
        var path = Path.Combine(cacheDir, code, file);
        if (File.Exists(path)) return path;
        using var response = await http.GetAsync(Source + code + "/" + file, ct).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        response.EnsureSuccessStatusCode();
        var bytes = await response.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false);
        if (bytes.Length > InputGuard.MaxSmallFileBytes) return null;
        Directory.CreateDirectory(Path.Combine(cacheDir, code));
        // Written beside and moved, so an interrupted download is never used as an image.
        await File.WriteAllBytesAsync(path + ".partial", bytes, ct).ConfigureAwait(false);
        File.Move(path + ".partial", path, true);
        return path;
    }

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
