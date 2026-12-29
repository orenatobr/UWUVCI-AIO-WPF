using System.IO.Compression;
using System.Security.Cryptography;

namespace UWUVCI.Core.N64;

/// <summary>
/// The files of the Our64 release that are too big to carry in the app: the precompiled shaders (34 MB unpacked) and GLideN64's per game
/// settings. Downloaded once, from the exact release the bundled emulator was built from, and checked by hash.
/// </summary>
public static class Our64Release
{
    /// <summary>The release the bundled emulator was built from.</summary>
    public const string Version = "1.4.0";

    private const string Url = "https://github.com/Ch0nbo/Our64/releases/download/v" + Version + "/";

    private static readonly (string File, string Sha256)[] Assets =
    [
        ("GLideN64.custom.ini", "7a31cfff4e7872657e0eed0ef4ea9fae03662ddc9fae5e0e738aeb4722416967"),
        ("shaders.zip", "d6a8911ccab6cc91a245f8ceeeb06f251a6d61d6e49eeba16c3c68fff1da7bc1"),
    ];

    /// <summary>Makes sure <paramref name="dir"/> holds the files (GLideN64.custom.ini and games/) and returns it.</summary>
    /// <param name="dir">Folder that keeps them between builds.</param>
    /// <param name="http">HTTP client; a default one is used when null.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <exception cref="InvalidDataException">A download is not the file of the release.</exception>
    public static Task<string> FetchAsync(string dir, HttpClient? http = null, CancellationToken ct = default) =>
        FetchAsync(dir, http, Assets, ct);

    internal static async Task<string> FetchAsync(string dir, HttpClient? http, (string File, string Sha256)[] assets, CancellationToken ct)
    {
        dir = Path.GetFullPath(dir);
        if (File.Exists(Path.Combine(dir, "GLideN64.custom.ini")) && Directory.Exists(Path.Combine(dir, "games"))) return dir;

        using var owned = http is null ? new HttpClient { MaxResponseContentBufferSize = 64 * 1024 * 1024 } : null;
        var client = http ?? owned!;
        // Built beside the final folder and moved in whole, so an interrupted download is never used.
        var partial = dir + "." + Path.GetRandomFileName();
        Directory.CreateDirectory(Path.Combine(partial, "games"));
        try
        {
            foreach (var (file, sha256) in assets)
            {
                var bytes = await client.GetByteArrayAsync(Url + file, ct).ConfigureAwait(false);
                if (!Convert.ToHexStringLower(SHA256.HashData(bytes)).Equals(sha256, StringComparison.Ordinal))
                    throw new InvalidDataException($"{file} is not the file of the Our64 {Version} release.");
                await File.WriteAllBytesAsync(Path.Combine(partial, file), bytes, ct).ConfigureAwait(false);
            }

            var zip = Path.Combine(partial, "shaders.zip");
            using (var archive = ZipFile.OpenRead(zip))
                foreach (var entry in archive.Entries.Where(e => e.FullName == "games/" + e.Name && e.Name.Length > 0))
                    entry.ExtractToFile(Path.Combine(partial, "games", entry.Name));
            File.Delete(zip);

            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            Directory.Move(partial, dir);
            return dir;
        }
        finally
        {
            if (Directory.Exists(partial)) Directory.Delete(partial, true);
        }
    }
}
