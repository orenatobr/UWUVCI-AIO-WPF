using System.Globalization;
using System.Reflection;
using UWUVCI.Core.Injection;

namespace UWUVCI.Core.N64;

/// <summary>
/// Black border of the engine's picture, in pixels of its 640 x 480 canvas. It is cut in the frame layout, which stretches
/// what is left over the whole 4:3 frame. The layout works with every engine build and canvas size; the engine's own
/// [Render] Clip keys do not (the 2015 build of the Donkey Kong 64 base ignores them, and they count canvas pixels).
/// </summary>
/// <param name="Top">Lines cut at the top.</param>
/// <param name="Bottom">Lines cut at the bottom.</param>
/// <param name="Left">Columns cut on the left.</param>
/// <param name="Right">Columns cut on the right.</param>
public readonly record struct PictureClip(int Top, int Bottom, int Left, int Right)
{
    // n64-picture-clips.txt is also embedded by the Windows app, so both cut the same border.
    private static readonly Lazy<(Dictionary<string, PictureClip> Clips, HashSet<string> ReadBack, Dictionary<(uint, uint), List<(uint, uint)>> Cheats)> Table = new(Load);

    /// <summary>The cut for a game code; a code that is not in the table gets the usual overscan margin (the "*" line).</summary>
    /// <param name="gameCode">Four letter code of the ROM header, such as NBKP.</param>
    public static PictureClip ForCode(string gameCode) =>
        Table.Value.Clips.TryGetValue(gameCode, out var clip) ? clip : Table.Value.Clips["*"];

    /// <summary>
    /// True for a game that reads the drawn picture back (the "640" line): the console gets that wrong at any canvas other than
    /// 640 x 480, so it keeps the engine's own size.
    /// </summary>
    /// <param name="gameCode">Four letter code of the ROM header; the region letter does not matter.</param>
    public static bool ReadsPictureBack(string gameCode) => gameCode.Length >= 3 && Table.Value.ReadBack.Contains(gameCode[..3]);

    /// <summary>
    /// The instructions that stop a game from drawing its own letterbox (the "cheat" lines), empty for most games. They are tied
    /// to the exact ROM by its header checksums, so nothing is ever written into another game's memory.
    /// </summary>
    /// <param name="crc1">First header checksum.</param>
    /// <param name="crc2">Second header checksum.</param>
    public static IReadOnlyList<(uint Address, uint Instruction)> LetterboxPatches(uint crc1, uint crc2) =>
        Table.Value.Cheats.TryGetValue((crc1, crc2), out var patches) ? patches : [];

    /// <summary>The cut as shares of the picture for the frame layout, or null when nothing is cut.</summary>
    public FrameCrop? ToCrop() => this == default ? null : new FrameCrop(Right / 640f, Bottom / 480f, Left / 640f, Top / 480f);

    private static (Dictionary<string, PictureClip>, HashSet<string>, Dictionary<(uint, uint), List<(uint, uint)>>) Load()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("n64-picture-clips.txt")
            ?? throw new InvalidOperationException("Embedded n64-picture-clips.txt is missing.");
        using var reader = new StreamReader(stream);
        var table = new Dictionary<string, PictureClip>(StringComparer.Ordinal);
        var readBack = new HashSet<string>(StringComparer.Ordinal);
        var cheats = new Dictionary<(uint, uint), List<(uint, uint)>>();
        while (reader.ReadLine() is { } line)
        {
            var f = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (f.Length == 0 || f[0].StartsWith('#')) continue;
            if (f[0] == "640") { readBack.UnionWith(f[1..]); continue; }
            uint Hex(int i) => uint.Parse(f[i], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            if (f[0] == "cheat")
            {
                if (!cheats.TryGetValue((Hex(1), Hex(2)), out var list)) cheats[(Hex(1), Hex(2))] = list = [];
                list.Add((Hex(3), Hex(4)));
                continue;
            }
            int Side(int i) => int.Parse(f[i], CultureInfo.InvariantCulture);
            table.Add(f[0], new PictureClip(Side(1), Side(2), Side(3), Side(4)));
        }
        return (table, readBack, cheats);
    }
}
