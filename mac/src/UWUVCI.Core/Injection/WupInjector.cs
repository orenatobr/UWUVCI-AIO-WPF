using SkiaSharp;
using UWUVCI.Core.Snes;

namespace UWUVCI.Core.Injection;

/// <summary>Everything the user chose for one inject.</summary>
public sealed record InjectRequest(GameConsole Console, string RomPath, string BaseDir, string GameName)
{
    /// <summary>N64 specific options.</summary>
    public N64Options N64 { get; init; } = new();
    /// <summary>Menu icon (any image), 128x128 output.</summary>
    public string? IconPath { get; init; }
    /// <summary>TV boot screen (any image), 1280x720 output.</summary>
    public string? TvBootPath { get; init; }
    /// <summary>GamePad boot screen, 854x480 output. Falls back to the TV image.</summary>
    public string? DrcBootPath { get; init; }
    /// <summary>Boot logo, 170x42 output.</summary>
    public string? LogoPath { get; init; }
}

/// <summary>Runs the inject steps on a temporary copy of the base and packs the result.</summary>
public static class WupInjector
{
    /// <summary>
    /// Builds the unpacked title in a work folder and returns it. SNES titles are made around the bundled emulator; N64 ones are a copy of
    /// the base with the ROM, meta and images applied.
    /// </summary>
    public static string Prepare(InjectRequest req, string workRoot, Random? rng = null, IProgress<InjectProgress>? progress = null)
    {
        if (req.Console is not (GameConsole.N64 or GameConsole.Snes))
            throw new NotSupportedException($"{req.Console} injection is not available in the macOS build yet.");
        if (!File.Exists(req.RomPath)) throw new FileNotFoundException("ROM not found.", req.RomPath);
        if (req.Console == GameConsole.N64 && !Directory.Exists(req.BaseDir)) throw new DirectoryNotFoundException(req.BaseDir);

        var work = Path.Combine(workRoot, "base");
        if (Directory.Exists(work)) Directory.Delete(work, true);

        if (req.Console == GameConsole.Snes)
        {
            progress?.Report(new InjectProgress(25, "Building the title..."));
            SnesInjector.Inject(work, req.RomPath, req.GameName);
            progress?.Report(new InjectProgress(70, "Converting images..."));
            WriteImages(req, Path.Combine(work, "meta"), plainWhenMissing: true);
            return work;
        }

        progress?.Report(new InjectProgress(5, "Copying base..."));
        CopyDirectory(req.BaseDir, work);

        progress?.Report(new InjectProgress(25, "Injecting ROM..."));
        N64Injector.Inject(work, req.RomPath, req.N64);

        progress?.Report(new InjectProgress(60, "Editing meta.xml..."));
        MetaXml.Apply(Path.Combine(work, "meta", "meta.xml"), Path.Combine(work, "code", "app.xml"),
            req.GameName, rng ?? StableRandom(req.RomPath));

        progress?.Report(new InjectProgress(70, "Converting images..."));
        WriteImages(req, Path.Combine(work, "meta"));
        return work;
    }

    /// <summary>Full inject: prepare, pack and clean up. Returns the output title folder.</summary>
    public static string Run(InjectRequest req, string outputRoot, string commonKey, IProgress<InjectProgress>? progress = null)
    {
        var temp = Directory.CreateTempSubdirectory("uwuvci-work-");
        try
        {
            var work = Prepare(req, temp.FullName, null, progress);
            var output = UniqueOutput(outputRoot, req.Console, req.GameName);
            progress?.Report(new InjectProgress(85, "Packing..."));
            WupPacker.Pack(work, output, commonKey);
            progress?.Report(new InjectProgress(100, "Done"));
            return output;
        }
        finally
        {
            temp.Delete(true);
        }
    }

    /// <summary>
    /// Native engine inject: packs the not64 title and writes the SD card files next to it.
    /// Returns the packed title folder and the SD folder.
    /// </summary>
    public static NativeLayout RunNative(InjectRequest req, string templateDir, string outputRoot, string commonKey,
        IProgress<InjectProgress>? progress = null)
    {
        var temp = Directory.CreateTempSubdirectory("uwuvci-native-");
        try
        {
            progress?.Report(new InjectProgress(10, "Preparing native title..."));
            var layout = Not64Injector.Prepare(templateDir, req.RomPath, req.GameName, temp.FullName, Random.Shared);
            WriteImages(req, Path.Combine(layout.TitleDir, "meta"));

            var output = UniqueOutput(outputRoot, req.Console, req.GameName + " Native");
            progress?.Report(new InjectProgress(70, "Packing..."));
            WupPacker.Pack(layout.TitleDir, output, commonKey);

            var sdOut = output + " SD";
            CopyDirectory(layout.SdDir, sdOut);
            progress?.Report(new InjectProgress(100, "Done"));
            return new NativeLayout(output, sdOut);
        }
        finally
        {
            temp.Delete(true);
        }
    }

    /// <summary>
    /// A random source seeded by the ROM, so the same ROM always gets the same title id: installing a rebuilt package then replaces
    /// the earlier one (and keeps its save) instead of adding a second title with the same name.
    /// </summary>
    internal static Random StableRandom(string romPath)
    {
        using var stream = File.OpenRead(romPath);
        return new Random(BitConverter.ToInt32(System.Security.Cryptography.SHA256.HashData(stream)));
    }

    internal static string UniqueOutput(string root, GameConsole console, string name)
    {
        var clean = System.Text.RegularExpressions.Regex.Replace(name, "[^a-zA-Z0-9 -]", "").Trim();
        if (clean.Length == 0) clean = "NoName";
        var path = Path.Combine(root, $"[WUP][{console.ToString().ToUpperInvariant()}] {clean}");
        for (int i = 0; Directory.Exists(path); i++)
            path = Path.Combine(root, $"[WUP][{console.ToString().ToUpperInvariant()}] {clean}_{i}");
        return path;
    }

    // A base already has images, so a missing one is left alone there. A title built here has none, and gets a plain one.
    private static void WriteImages(InjectRequest r, string metaDir, bool plainWhenMissing = false)
    {
        void Write(string? src, string file, int w, int h, int bpp)
        {
            if (src is null && !plainWhenMissing) return;
            var image = src is null ? Plain() : File.ReadAllBytes(src);
            File.WriteAllBytes(Path.Combine(metaDir, file), TgaImage.FromImage(image, w, h, bpp));
        }
        Write(r.IconPath, "iconTex.tga", 128, 128, 32);
        Write(r.TvBootPath, "bootTvTex.tga", 1280, 720, 24);
        Write(r.DrcBootPath ?? r.TvBootPath, "bootDrcTex.tga", 854, 480, 24);
        Write(r.LogoPath, "bootLogoTex.tga", 170, 42, 32);
    }

    private static byte[] Plain()
    {
        using var bitmap = new SKBitmap(16, 16);
        bitmap.Erase(SKColors.Black);
        using var png = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        return png.ToArray();
    }

    private static void CopyDirectory(string src, string dst)
    {
        Directory.CreateDirectory(dst);
        foreach (var f in Directory.GetFiles(src))
            File.Copy(f, Path.Combine(dst, Path.GetFileName(f)), true);
        foreach (var d in Directory.GetDirectories(src))
            CopyDirectory(d, Path.Combine(dst, Path.GetFileName(d)));
    }
}
