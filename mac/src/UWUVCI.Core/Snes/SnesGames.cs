namespace UWUVCI.Core.Snes;

/// <summary>Black lines a game keeps at the top or bottom during play, and columns at the sides, in SNES pixels.</summary>
/// <param name="Top">Lines at the top.</param>
/// <param name="Bottom">Lines at the bottom.</param>
/// <param name="Left">Columns at the left.</param>
/// <param name="Right">Columns at the right.</param>
/// <param name="Height">Height of the picture: 224, or 239 for a game in the 239 line mode.</param>
public sealed record SnesCrop(int Top, int Bottom, int Left, int Right, int Height = 224);

/// <summary>What one game needs from the emulator.</summary>
/// <param name="Players">Number of players.</param>
/// <param name="Crop">Margins to cut.</param>
public sealed record SnesGame(int Players, SnesCrop Crop);

/// <summary>The measured games, by the hash of the ROM (see <see cref="SnesRom.Hash"/>).</summary>
public static class SnesGames
{
    /// <summary>For a game that was not measured: two pads, nothing cut.</summary>
    public static SnesGame Default { get; } = new(2, new SnesCrop(0, 0, 0, 0));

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
            .ToDictionary(f => f[0], f =>
            {
                var c = f[2].Split(',').Select(int.Parse).ToArray();
                return new SnesGame(int.Parse(f[1]), new SnesCrop(c[0], c[1], c[2], c[3], c.Length > 4 ? c[4] : 224));
            });
    }
}
