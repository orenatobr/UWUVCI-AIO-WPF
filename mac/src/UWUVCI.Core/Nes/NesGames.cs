namespace UWUVCI.Core.Nes;

/// <summary>The 8 pixel borders the emulator cuts, the values of its <c>hideOverscan</c> setting.</summary>
public enum NesOverscan
{
    /// <summary>The whole 256 x 240 picture.</summary>
    None = 0,

    /// <summary>Top and bottom, which a TV did not show.</summary>
    Vertical = 1,

    /// <summary>Left and right.</summary>
    Horizontal = 2,

    /// <summary>All four.</summary>
    Both = 3,
}

/// <summary>What one game needs from the emulator.</summary>
/// <param name="Players">Number of players.</param>
/// <param name="Overscan">Borders to cut.</param>
public sealed record NesGame(int Players, NesOverscan Overscan);

/// <summary>The measured games, by the hash of the ROM (see <see cref="NesRom.Hash"/>).</summary>
public static class NesGames
{
    /// <summary>For a game that was not measured: two pads, without the top and bottom lines.</summary>
    public static NesGame Default { get; } = new(2, NesOverscan.Vertical);

    /// <summary>Every measured game.</summary>
    public static IReadOnlyDictionary<string, NesGame> All { get; } = Load();

    /// <summary>The measured values of a ROM, or null.</summary>
    public static NesGame? Find(string hash) => All.GetValueOrDefault(hash);

    private static Dictionary<string, NesGame> Load()
    {
        using var stream = typeof(NesGames).Assembly.GetManifestResourceStream("nes-games.tsv")
            ?? throw new InvalidOperationException("Embedded nes-games.tsv is missing.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries).Skip(1)
            .Select(line => line.TrimEnd('\r').Split('\t'))
            .ToDictionary(f => f[0], f => new NesGame(int.Parse(f[1]), Enum.Parse<NesOverscan>(f[2])));
    }
}
