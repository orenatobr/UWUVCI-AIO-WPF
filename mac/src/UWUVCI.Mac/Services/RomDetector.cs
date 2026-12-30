using UWUVCI.Core.Genesis;
using UWUVCI.Core.Injection;
using UWUVCI.Core.N64;
using UWUVCI.Core.Nes;
using UWUVCI.Core.Snes;

namespace UWUVCI.Mac.Services;

/// <summary>What was recognised in a ROM file.</summary>
public sealed class RomDetection
{
    private readonly N64Game? _game;
    private readonly RomHeader _header = null!; // N64 only

    // A Genesis ROM has no table of measured games.
    internal RomDetection(string path, GameConsole console)
    {
        Path = path;
        Console = console;
    }

    internal RomDetection(string path, NesGame? nes)
    {
        Path = path;
        Console = GameConsole.Nes;
        Nes = nes;
    }

    internal RomDetection(string path, SnesGame? snes)
    {
        Path = path;
        Console = GameConsole.Snes;
        Snes = snes;
    }

    internal RomDetection(string path, RomHeader header, N64Game? game)
    {
        Path = path;
        _header = header;
        _game = game;
    }

    /// <summary>The console the ROM was read as.</summary>
    public GameConsole Console { get; } = GameConsole.N64;

    /// <summary>The measured values of a NES game, or null when it was not measured.</summary>
    public NesGame? Nes { get; }

    /// <summary>The measured values of a SNES game, or null when it was not measured.</summary>
    public SnesGame? Snes { get; }

    /// <summary>Canonical path of the ROM.</summary>
    public string Path { get; }

    /// <summary>Game name from the database, or the header title for unknown ROMs. A game of another console goes by its file name.</summary>
    public string Name => Console != GameConsole.N64 ? MenuName.Replace("|", " - ") : _game?.Name ?? _header.Title;

    /// <summary>The name to show in the Wii U menu. Unknown ROMs go by their file name.</summary>
    public string MenuName
    {
        get
        {
            var name = GameArt.MenuName(_game?.Name ?? System.IO.Path.GetFileNameWithoutExtension(Path));
            return name.Length > 0 || Console != GameConsole.N64 ? name : GameArt.MenuName(_header.Title);
        }
    }

    /// <summary>The four character game code of the header.</summary>
    public string GameCode => Console != GameConsole.N64 ? "" : _header.GameCode;

    /// <summary>What the artwork search needs to know about this ROM.</summary>
    public ArtRequest ArtRequest => Console != GameConsole.N64
        ? new("", MenuName, [System.IO.Path.GetFileNameWithoutExtension(Path)], Region, Nes?.Players ?? Snes?.Players ?? 0, Console)
        : new(_header.GameCode, MenuName, [System.IO.Path.GetFileNameWithoutExtension(Path), _game?.Name ?? "", _header.Title],
            Region, _game?.Players ?? 0);

    /// <summary>"USA", "Europe" or "Japan": from the N64 header, or from the tag in another console's file name.</summary>
    public string Region
    {
        get
        {
            if (Console == GameConsole.N64) return _header.RegionCode switch { 'E' => "USA", 'J' => "Japan", _ => "Europe" };
            var file = System.IO.Path.GetFileNameWithoutExtension(Path);
            return file.Contains("(Europe)", StringComparison.Ordinal) ? "Europe"
                : file.Contains("(Japan)", StringComparison.Ordinal) ? "Japan" : "USA";
        }
    }

    /// <summary>True when the ROM checksums were found in the game database.</summary>
    public bool InDatabase => _game is not null || Nes is not null || Snes is not null;

    /// <summary>The database entry, if any.</summary>
    public N64Game? Game => _game;
}

/// <summary>Reads a ROM and looks the game up.</summary>
public static class RomDetector
{
    /// <summary>Detects a ROM. Returns null and sets <paramref name="error"/> when the file is not a usable ROM of the console.</summary>
    public static RomDetection? Detect(string? path, out string? error, GameConsole console = GameConsole.N64)
    {
        var (max, extensions) = console switch
        {
            GameConsole.Genesis => (InputGuard.MaxGenesisRomBytes, InputGuard.GenesisExtensions),
            GameConsole.Nes => (InputGuard.MaxNesRomBytes, InputGuard.NesExtensions),
            GameConsole.Snes => (InputGuard.MaxSnesRomBytes, InputGuard.SnesExtensions),
            _ => (InputGuard.MaxRomBytes, InputGuard.RomExtensions),
        };
        var check = InputGuard.CheckFile(path, max, extensions);
        if (!check.IsValid)
        {
            error = check.Error;
            return null;
        }
        try
        {
            var bytes = File.ReadAllBytes(check.Path!);
            if (console == GameConsole.Genesis)
            {
                GenesisInjector.Check(bytes);
                error = null;
                return new RomDetection(check.Path!, console);
            }
            if (console == GameConsole.Nes)
            {
                var game = NesGames.Find(NesRom.Hash(bytes));
                error = null;
                return new RomDetection(check.Path!, game);
            }
            if (console == GameConsole.Snes)
            {
                var game = SnesGames.Find(SnesRom.Hash(bytes));
                error = null;
                return new RomDetection(check.Path!, game);
            }
            var header = N64Rom.ReadHeader(bytes);
            error = null;
            return new RomDetection(check.Path!, header, N64GameDatabase.Find(header.Crc1, header.Crc2));
        }
        catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            error = e is InvalidDataException ? e.Message : "The file cannot be read.";
            return null;
        }
    }
}
