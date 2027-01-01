namespace UWUVCI.Core.Snes;

/// <summary>What one game needs from the emulator.</summary>
/// <param name="Players">Number of players.</param>
/// <param name="Sides">Most columns, in SNES pixels, the emulator may trim at each side: only for a game with side bars of its own.</param>
public sealed record SnesGame(int Players, int Sides = 0);

/// <summary>The measured games, by the hash of the ROM (see <see cref="SnesRom.Hash"/>).</summary>
public static class SnesGames
{
    /// <summary>For a game that is not listed: two pads, no side bars.</summary>
    public static SnesGame Default { get; } = new(2);

    /// <summary>Every measured game.</summary>
    public static IReadOnlyDictionary<string, SnesGame> All { get; } = Load();

    /// <summary>The measured values of a ROM, or null.</summary>
    public static SnesGame? Find(string hash) => All.GetValueOrDefault(hash);

    private static Dictionary<string, SnesGame> Load()
    {
        using var stream = typeof(SnesGames).Assembly.GetManifestResourceStream("snes-games.tsv")
            ?? throw new InvalidOperationException("Embedded snes-games.tsv is missing.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries).Skip(1)
            .Select(line => line.TrimEnd('\r').Split('\t'))
            .ToDictionary(f => f[0], f => new SnesGame(int.Parse(f[1]), int.Parse(f[2])));
    }
}
