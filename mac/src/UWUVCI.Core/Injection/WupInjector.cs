using SkiaSharp;
using UWUVCI.Core.Genesis;
using UWUVCI.Core.N64;
using UWUVCI.Core.Nes;
using UWUVCI.Core.Snes;

namespace UWUVCI.Core.Injection;

/// <summary>Everything the user chose for one inject.</summary>
public sealed record InjectRequest(GameConsole Console, string RomPath, string GameName)
{
    /// <summary>For N64: the folder with the files of the Our64 release (see <see cref="Our64Release"/>).</summary>
    public string Our64Dir { get; init; } = "";
    /// <summary>Menu icon (any image), 128x128 output.</summary>
    public string? IconPath { get; init; }
    /// <summary>TV boot screen (any image), 1280x720 output.</summary>
    public string? TvBootPath { get; init; }
    /// <summary>GamePad boot screen, 854x480 output. Falls back to the TV image.</summary>
    public string? DrcBootPath { get; init; }
    /// <summary>Boot logo, 170x42 output.</summary>
    public string? LogoPath { get; init; }
}

/// <summary>Builds the title around the console's bundled emulator and packs the result.</summary>
public static class WupInjector
{
    /// <summary>Builds the unpacked title in a work folder and returns it.</summary>
    public static string Prepare(InjectRequest req, string workRoot, IProgress<InjectProgress>? progress = null)
    {
        if (req.Console is not (GameConsole.Nes or GameConsole.Snes or GameConsole.N64 or GameConsole.Genesis))
            throw new NotSupportedException($"{req.Console} injection is not available in the macOS build yet.");
        if (!File.Exists(req.RomPath)) throw new FileNotFoundException("ROM not found.", req.RomPath);

        var work = Path.Combine(workRoot, "base");
        if (Directory.Exists(work)) Directory.Delete(work, true);

        progress?.Report(new InjectProgress(25, "Building the title..."));
        if (req.Console == GameConsole.Nes) NesInjector.Inject(work, req.RomPath, req.GameName);
        else if (req.Console == GameConsole.Snes) SnesInjector.Inject(work, req.RomPath, req.GameName);
        else if (req.Console == GameConsole.Genesis) GenesisInjector.Inject(work, req.RomPath, req.GameName);
        else Our64Injector.Inject(work, req.RomPath, req.GameName, req.Our64Dir);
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
            var work = Prepare(req, temp.FullName, progress);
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

    internal static string UniqueOutput(string root, GameConsole console, string name)
    {
        var clean = System.Text.RegularExpressions.Regex.Replace(name.Replace("|", " - "), "[^a-zA-Z0-9 -]", "").Trim(); // | splits the menu name in two lines
        if (clean.Length == 0) clean = "NoName";
        var path = Path.Combine(root, $"[WUP][{console.ToString().ToUpperInvariant()}] {clean}");
        for (int i = 0; Directory.Exists(path); i++)
            path = Path.Combine(root, $"[WUP][{console.ToString().ToUpperInvariant()}] {clean}_{i}");
        return path;
    }

    // A title has no images of its own, so a missing one is a plain one.
    private static void WriteImages(InjectRequest r, string metaDir)
    {
        void Write(string? src, string file, int w, int h, int bpp) =>
            File.WriteAllBytes(Path.Combine(metaDir, file), TgaImage.FromImage(src is null ? Plain() : File.ReadAllBytes(src), w, h, bpp));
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
}
