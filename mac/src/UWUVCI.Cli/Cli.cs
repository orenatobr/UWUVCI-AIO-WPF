using UWUVCI.Core.Injection;
using UWUVCI.Core.N64;

/// <summary>Headless entry point: inspect ROMs and build titles without the GUI.</summary>
public static class Cli
{
    private const string Usage = """
        uwuvci-cli detect <rom>
            Show the detected N64 game and what its title would be built with.
        uwuvci-cli n64-layout <rom> <name> <out-dir> [--our64 <dir>] [--icon <png>] [--boot-tv <png>] [--boot-drc <png>] [--logo <png>]
            Build the unpacked N64 title around the bundled Our64, in <out-dir>/base. Run its code/our64.rpx in Cemu to test it.
        uwuvci-cli n64-pack <rom> <name> <out-dir> --key <32 hex> [--our64 <dir>] [--icon <png>] [--boot-tv <png>] [--boot-drc <png>] [--logo <png>]
            Same, then encrypt into an installable title with your Wii U common key.
        uwuvci-cli nes-layout <rom> <name> <out-dir> [--icon <png>] [--boot-tv <png>] [--boot-drc <png>] [--logo <png>]
            Build the unpacked NES title around the bundled FCE Ultra GX, in <out-dir>/base. Run its code/fceugx-wiiu.rpx in Cemu to test it.
        uwuvci-cli nes-pack <rom> <name> <out-dir> --key <32 hex> [--icon <png>] [--boot-tv <png>] [--boot-drc <png>] [--logo <png>]
            Same, then encrypt into an installable title with your Wii U common key.
        uwuvci-cli genesis-layout <rom> <name> <out-dir> [--icon <png>] [--boot-tv <png>] [--boot-drc <png>] [--logo <png>]
            Build the unpacked Genesis title around the bundled Genesis Plus GX, in <out-dir>/base. Run its code/genplusgx-wiiu.rpx in Cemu to test it.
        uwuvci-cli genesis-pack <rom> <name> <out-dir> --key <32 hex> [--icon <png>] [--boot-tv <png>] [--boot-drc <png>] [--logo <png>]
            Same, then encrypt into an installable title with your Wii U common key.
        uwuvci-cli snes-layout <rom> <name> <out-dir> [--icon <png>] [--boot-tv <png>] [--boot-drc <png>] [--logo <png>]
            Build the unpacked SNES title around the bundled Snes9x GX, in <out-dir>/base. Run its code/snes9xgx-wiiu.rpx in Cemu to test it.
        uwuvci-cli snes-pack <rom> <name> <out-dir> --key <32 hex> [--icon <png>] [--boot-tv <png>] [--boot-drc <png>] [--logo <png>]
            Same, then encrypt into an installable title with your Wii U common key.

        The N64 commands download Our64's shaders and video settings from its GitHub release into <out-dir>, unless --our64 names a folder
        that already has them (GLideN64.custom.ini and games/).
        """;

    /// <summary>Runs one command and returns the exit code (0 ok, 2 bad input or failure).</summary>
    public static int Run(string[] args, TextWriter output, TextWriter error)
    {
        try
        {
            return args switch
            {
                ["detect", var rom] => Detect(rom, output),
                ["n64-layout", var rom, var name, var outDir, ..var rest] => Build(GameConsole.N64, rom, name, outDir, rest, false, output),
                ["n64-pack", var rom, var name, var outDir, ..var rest] => Build(GameConsole.N64, rom, name, outDir, rest, true, output),
                ["nes-layout", var rom, var name, var outDir, ..var rest] => Build(GameConsole.Nes, rom, name, outDir, rest, false, output),
                ["nes-pack", var rom, var name, var outDir, ..var rest] => Build(GameConsole.Nes, rom, name, outDir, rest, true, output),
                ["genesis-layout", var rom, var name, var outDir, ..var rest] => Build(GameConsole.Genesis, rom, name, outDir, rest, false, output),
                ["genesis-pack", var rom, var name, var outDir, ..var rest] => Build(GameConsole.Genesis, rom, name, outDir, rest, true, output),
                ["snes-layout", var rom, var name, var outDir, ..var rest] => Build(GameConsole.Snes, rom, name, outDir, rest, false, output),
                ["snes-pack", var rom, var name, var outDir, ..var rest] => Build(GameConsole.Snes, rom, name, outDir, rest, true, output),
                _ => Fail(error, Usage),
            };
        }
        catch (Exception e) when (e is IOException or InvalidDataException or ArgumentException or HttpRequestException
                                      or UnauthorizedAccessException or NotSupportedException)
        {
            return Fail(error, $"error: {e.Message}");
        }
    }

    private static int Fail(TextWriter error, string message)
    {
        error.WriteLine(message);
        return 2;
    }

    private static int Detect(string rom, TextWriter output)
    {
        var bytes = File.ReadAllBytes(rom);
        var header = N64Rom.ReadHeader(bytes);
        var game = N64GameDatabase.Find(header.Crc1, header.Crc2);
        var values = Our64Game.Find(header.GameCode);
        output.WriteLine($"Format : {N64Rom.Detect(bytes)}");
        output.WriteLine($"Title  : {header.Title} ({header.GameCode})");
        output.WriteLine($"CRC    : {header.Crc1:X8} {header.Crc2:X8}");
        output.WriteLine($"Known  : {game?.Name ?? "no"}");
        var v = values ?? Our64Game.Default;
        output.WriteLine($"Our64  : {v.Resolution}, auto resume {(v.AutoResume ? "on" : "off")}, crop {v.Left},{v.Right},{v.Top},{v.Bottom}" +
                         (values is null ? " (defaults, not measured)" : ""));
        return 0;
    }

    private static int Build(GameConsole console, string rom, string name, string outDir, string[] rest, bool pack, TextWriter output)
    {
        string[] options = ["--key", "--icon", "--boot-tv", "--boot-drc", "--logo", .. console == GameConsole.N64 ? new[] { "--our64" } : []];
        for (int i = 0; i < rest.Length; i += 2)
            if (!options.Contains(rest[i])) throw new ArgumentException($"unknown option '{rest[i]}' (run with no arguments for the usage).");
        // Checked before the download, so a missing key or ROM does not cost one.
        var key = pack ? Option(rest, "--key") ?? throw new ArgumentException("--key is required to pack (32 hex characters).") : "";
        if (!File.Exists(rom)) throw new FileNotFoundException("ROM not found.", rom);
        var req = new InjectRequest(console, rom, name)
        {
            IconPath = Option(rest, "--icon"), TvBootPath = Option(rest, "--boot-tv"),
            DrcBootPath = Option(rest, "--boot-drc"), LogoPath = Option(rest, "--logo"),
        };
        Directory.CreateDirectory(outDir);
        if (console == GameConsole.N64)
            req = req with
            {
                Our64Dir = Option(rest, "--our64")
                    ?? Our64Release.FetchAsync(Path.Combine(outDir, ".our64-" + Our64Release.Version)).GetAwaiter().GetResult(),
            };
        if (pack)
        {
            output.WriteLine($"Title: {WupInjector.Run(req, outDir, key)}");
            return 0;
        }
        var work = Path.Combine(outDir, "work");
        var prepared = WupInjector.Prepare(req, work);
        var target = Path.Combine(outDir, "base");
        if (Directory.Exists(target)) Directory.Delete(target, true);
        Directory.Move(prepared, target);
        Directory.Delete(work, true);
        output.WriteLine($"Title folder: {target}");
        return 0;
    }

    private static string? Option(string[] args, string name)
    {
        int i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }
}
