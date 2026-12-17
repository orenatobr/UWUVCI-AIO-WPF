namespace UWUVCI.Core.Injection;

/// <summary>Packs an edited base folder into an installable, encrypted Wii U title (WUP).</summary>
public static class WupPacker
{
    private static readonly System.Text.RegularExpressions.Regex Hex32 = new("^[0-9A-Fa-f]{32}$");
    // The working directory and Console.Out are process wide, and packing changes both.
    private static readonly Lock Gate = new();

    /// <summary>Encrypts and packs <paramref name="baseDir"/> into <paramref name="outDir"/>.</summary>
    /// <param name="baseDir">Folder with code, content and meta.</param>
    /// <param name="outDir">Destination folder, created by the packer.</param>
    /// <param name="commonKey">Wii U common key, 32 hex characters, supplied by the user.</param>
    /// <exception cref="ArgumentException">Key is malformed.</exception>
    /// <exception cref="DirectoryNotFoundException">Base folder is missing a required subfolder.</exception>
    public static void Pack(string baseDir, string outDir, string commonKey)
    {
        if (!Hex32.IsMatch(commonKey))
            throw new ArgumentException("The common key must be 32 hexadecimal characters.", nameof(commonKey));
        foreach (var sub in new[] { "code", "content", "meta" })
            if (!Directory.Exists(Path.Combine(baseDir, sub)))
                throw new DirectoryNotFoundException($"Base folder is missing '{sub}'.");

        // CNUSPACKER calls Environment.Exit on content it cannot map, which would kill the whole app.
        // Anything outside the three title folders is the known trigger, so refuse it up front.
        var stray = Directory.GetFileSystemEntries(baseDir)
            .Select(Path.GetFileName)
            .Where(n => n is not ("code" or "content" or "meta"))
            .ToArray();
        if (stray.Length > 0)
            throw new InvalidDataException($"The base folder contains unexpected entries: {string.Join(", ", stray)}.");

        var input = Path.GetFullPath(baseDir).TrimEnd(Path.DirectorySeparatorChar);
        var output = Path.GetFullPath(outDir);

        // CNUSPACKER finds app.xml with the path <in> + "\code\app.xml", backslashes included. On Windows that is the file; on
        // macOS it is a file whose NAME has backslashes in it, which does not exist, so the packer silently used title id 0 and
        // its default group id, os version and app type. Put a copy of app.xml under that name for the duration of the pack.
        var appXml = Path.Combine(input, "code", "app.xml");
        var shim = input + "\\code\\app.xml";
        bool shimmed = !OperatingSystem.IsWindows() && File.Exists(appXml);

        lock (Gate)
        {
            // CNUSPACKER writes to "tmp" under the working directory and deletes the files in it when done. Opened from
            // Finder the app runs in "/", so that was the system's /tmp. Give it a folder of its own.
            var scratch = Directory.CreateTempSubdirectory("uwuvci-pack-");
            var previous = Directory.GetCurrentDirectory();
            var console = Console.Out;
            try
            {
                if (shimmed) File.Copy(appXml, shim, overwrite: true);
                Directory.SetCurrentDirectory(scratch.FullName);
                Console.SetOut(TextWriter.Null); // it prints the common key
                CNUSPACKER.Program.Main(["-in", input, "-out", output, "-encryptKeyWith", commonKey]);
            }
            finally
            {
                Console.SetOut(console);
                Directory.SetCurrentDirectory(previous);
                if (shimmed && File.Exists(shim)) File.Delete(shim);
                scratch.Delete(true);
            }
        }
    }
}
