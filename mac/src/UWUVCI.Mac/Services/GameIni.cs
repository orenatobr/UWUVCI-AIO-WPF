using System.Text;
using System.Text.RegularExpressions;

namespace UWUVCI.Mac.Services;

/// <summary>
/// The community's ini for a game (UWUVCI-IMAGES, <c>n64/&lt;code&gt;/game.ini</c>): the config that the UWUVCI compatibility list means by
/// "the config ini provided". Without it some games do not even start (Pokemon Stadium 2 needs <c>UseTimer</c>).
/// </summary>
public static partial class GameIni
{
    private const string Community = "https://raw.githubusercontent.com/UWUVCI-PRIME/UWUVCI-IMAGES/master/n64/";
    private const int MaxBytes = 256 * 1024;

    /// <summary>
    /// The ini text for a game code, from the cache or the repository, or null when there is none or it cannot be reached.
    /// The code must match exactly: the addresses in these inis belong to one release of the game.
    /// </summary>
    /// <param name="http">Client used for the download.</param>
    /// <param name="cacheDir">Folder that keeps what was downloaded.</param>
    /// <param name="gameCode">Four character code from the ROM header. It is untrusted.</param>
    /// <param name="ct">Cancels the download.</param>
    public static async Task<string?> FetchAsync(HttpClient http, string cacheDir, string gameCode, CancellationToken ct)
    {
        // The code becomes part of a URL and of a file path.
        if (!GameCode().IsMatch(gameCode)) return null;
        var path = Path.Combine(cacheDir, gameCode, "game.ini");
        try
        {
            if (File.Exists(path)) return Read(await File.ReadAllBytesAsync(path, ct).ConfigureAwait(false));
            var bytes = await GameArt.GetBytesAsync(http, Community + gameCode + "/game.ini", ct).ConfigureAwait(false);
            if (bytes is null) return null;
            var text = Read(bytes);
            if (text is null) return null;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var partial = path + "." + Path.GetRandomFileName();
            await File.WriteAllBytesAsync(partial, bytes, ct).ConfigureAwait(false);
            File.Move(partial, path, true);
            return text;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>The text of an ini, or null when it is too big or is not text.</summary>
    internal static string? Read(byte[] bytes)
    {
        if (bytes.Length == 0 || bytes.Length > MaxBytes || Array.IndexOf(bytes, (byte)0) >= 0) return null;
        return new UTF8Encoding(false, false).GetString(bytes);
    }

    [GeneratedRegex(@"\A[A-Z0-9]{4}\z")]
    private static partial Regex GameCode();
}
