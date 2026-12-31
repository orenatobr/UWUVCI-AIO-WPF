using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Xml.Linq;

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
    /// <remarks>
    /// The package can be installed over the same title: its title version, also written to the <c>app.xml</c> and <c>meta.xml</c> of
    /// <paramref name="baseDir"/>, is higher than that of earlier packages and its content ids are its own.
    /// </remarks>
    /// <exception cref="ArgumentException">Key is malformed.</exception>
    /// <exception cref="DirectoryNotFoundException">Base folder is missing a required subfolder.</exception>
    public static void Pack(string baseDir, string outDir, string commonKey) => Pack(baseDir, outDir, commonKey, DateTime.UtcNow);

    internal static void Pack(string baseDir, string outDir, string commonKey, DateTime utcNow)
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

        // Installed over the same title, the console keeps the file table it already has (WUP Installer GX2 only installs), so the new
        // content is read at the old offsets. A higher version and new content ids make it take the new table. Seen working on a console
        // with both together; either one alone was never tried.
        // ponytail: the version is the hours since 2026, so two packages of one hour share it, and its 16 bits end in mid 2033.
        var version = checked((ushort)(utcNow - new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalHours);
        SetTitleVersion(Path.Combine(input, "code", "app.xml"), version.ToString("X4"));
        SetTitleVersion(Path.Combine(input, "meta", "meta.xml"), version.ToString());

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
        RenewContentIds(output);
    }

    private static void SetTitleVersion(string xml, string value)
    {
        if (!File.Exists(xml)) return;
        var doc = XDocument.Load(xml);
        if (doc.Root?.Element("title_version") is not { } element) return;
        element.Value = value;
        doc.Save(xml);
    }

    // CNUSPACKER numbers the contents 0, 1, 2... in every package, and an id is also the file name. The new ids come from the content
    // records themselves and keep the low byte, which hashed contents may be encrypted with. The signature of the TMD is not checked by
    // the homebrew that installs these; its two hashes are.
    private static void RenewContentIds(string package)
    {
        var path = Path.Combine(package, "title.tmd");
        var tmd = File.ReadAllBytes(path);
        var records = tmd.AsSpan(0xB04, 0x30 * BinaryPrimitives.ReadUInt16BigEndian(tmd.AsSpan(0x1DE)));
        var prefix = (BinaryPrimitives.ReadUInt32BigEndian(SHA256.HashData(records)) & 0x7FFFFF00) | 0x100;

        for (var at = 0; at < records.Length; at += 0x30)
        {
            var old = BinaryPrimitives.ReadUInt32BigEndian(records[at..]);
            var id = prefix | (old & 0xFF);
            BinaryPrimitives.WriteUInt32BigEndian(records[at..], id);
            foreach (var extension in new[] { ".app", ".h3" })
            {
                var file = Path.Combine(package, $"{old:x8}{extension}");
                if (File.Exists(file)) File.Move(file, Path.Combine(package, $"{id:x8}{extension}"));
            }
        }

        SHA256.HashData(records, tmd.AsSpan(0x208, 32));
        SHA256.HashData(tmd.AsSpan(0x204, 64 * 0x24), tmd.AsSpan(0x1E4, 32));
        File.WriteAllBytes(path, tmd);
    }
}
