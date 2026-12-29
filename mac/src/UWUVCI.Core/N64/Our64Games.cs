using System.Globalization;

namespace UWUVCI.Core.N64;

/// <summary>What an Our64 title is built with for one game. The overscan is in pixels of the 320 x 240 screen.</summary>
/// <param name="Resolution">"480p" or "720p".</param>
/// <param name="AutoResume">Whether the game starts where it was left.</param>
/// <param name="Left">Black columns cut on the left.</param>
/// <param name="Right">Black columns cut on the right.</param>
/// <param name="Top">Black lines cut at the top.</param>
/// <param name="Bottom">Black lines cut at the bottom.</param>
public sealed record Our64Game(string Resolution, bool AutoResume, int Left, int Right, int Top, int Bottom)
{
    // our64-games.tsv: code, resolution, auto resume, left,right,top,bottom, and why.
    private static readonly Lazy<Dictionary<string, Our64Game>> Table = new(Load);

    /// <summary>For a game that was not measured: Our64's own resolution and the usual overscan margin.</summary>
    public static Our64Game Default { get; } = new("480p", true, 4, 4, 0, 3);

    /// <summary>The values of a game by its header code (US releases), or null when it was not measured.</summary>
    public static Our64Game? Find(string gameCode) => Table.Value.GetValueOrDefault(gameCode);

    private static Dictionary<string, Our64Game> Load()
    {
        using var stream = typeof(Our64Game).Assembly.GetManifestResourceStream("our64-games.tsv")
            ?? throw new InvalidOperationException("Embedded our64-games.tsv is missing.");
        using var reader = new StreamReader(stream);
        reader.ReadLine(); // header
        var table = new Dictionary<string, Our64Game>(StringComparer.Ordinal);
        while (reader.ReadLine() is { } line)
        {
            var f = line.Split('\t');
            var o = f[3].Split(',').Select(v => int.Parse(v, CultureInfo.InvariantCulture)).ToArray();
            table.Add(f[0], new Our64Game(f[1], f[2] == "on", o[0], o[1], o[2], o[3]));
        }
        return table;
    }
}
