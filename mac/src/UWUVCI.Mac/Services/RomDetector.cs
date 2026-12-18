using UWUVCI.Core.Compat;
using UWUVCI.Core.N64;

namespace UWUVCI.Mac.Services;

/// <summary>What was recognised in a ROM file, plus what the ini would contain.</summary>
public sealed class RomDetection
{
    private readonly N64Game? _game;
    private readonly RomHeader _header;

    internal RomDetection(string path, RomHeader header, N64Game? game)
    {
        Path = path;
        _header = header;
        _game = game;
        var region = header.RegionCode switch { 'E' => "US", 'J' => "JP", _ => "EU" };
        // A known dump goes by its database name; hacks and translations by their file name.
        Compat = CompatList.For("N64").Find(
            game is not null ? [game.Name] : [System.IO.Path.GetFileNameWithoutExtension(path), header.Title], region);
    }

    /// <summary>What the UWUVCI compatibility list says about this game.</summary>
    public CompatResult Compat { get; }

    /// <summary>Canonical path of the ROM.</summary>
    public string Path { get; }

    /// <summary>Game name from the database, or the header title for unknown ROMs.</summary>
    public string Name => _game?.Name ?? _header.Title;

    /// <summary>The name to show in the Wii U menu. Unknown ROMs go by their file name.</summary>
    public string MenuName
    {
        get
        {
            var name = GameArt.MenuName(_game?.Name ?? System.IO.Path.GetFileNameWithoutExtension(Path));
            return name.Length > 0 ? name : GameArt.MenuName(_header.Title);
        }
    }

    /// <summary>The four character game code of the header.</summary>
    public string GameCode => _header.GameCode;

    /// <summary>What the artwork search needs to know about this ROM.</summary>
    public ArtRequest ArtRequest => new(_header.GameCode, MenuName,
        [System.IO.Path.GetFileNameWithoutExtension(Path), _game?.Name ?? "", _header.Title],
        _header.RegionCode switch { 'E' => "USA", 'J' => "Japan", _ => "Europe" }, _game?.Players ?? 0);

    /// <summary>True when the ROM checksums were found in the game database.</summary>
    public bool InDatabase => _game is not null;

    /// <summary>The database entry, if any.</summary>
    public N64Game? Game => _game;

    /// <summary>The ini options chosen for this game.</summary>
    public VcIniOptions Profile() => N64Profiles.For(_game, _header, null);

    /// <summary>The ini text that will be written; <paramref name="community"/> is the community's ini for the game, when there is one.</summary>
    public string BuildIni(string? community = null)
    {
        var ini = VcIni.Build(Profile());
        return community is not null && _game is { IsVerifiedDump: true } ? VcIni.WithCommunity(ini, community) : ini;
    }
}

/// <summary>Reads an N64 ROM header and looks the game up.</summary>
public static class RomDetector
{
    /// <summary>Detects a ROM. Returns null and sets <paramref name="error"/> when the file is not a usable N64 ROM.</summary>
    public static RomDetection? Detect(string? path, out string? error)
    {
        var check = InputGuard.CheckFile(path, InputGuard.MaxRomBytes, InputGuard.RomExtensions);
        if (!check.IsValid)
        {
            error = check.Error;
            return null;
        }
        try
        {
            var header = N64Rom.ReadHeader(File.ReadAllBytes(check.Path!));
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
