using System.Globalization;
using System.Reflection;

namespace UWUVCI.Core.N64;

/// <summary>
/// The patches that stop a game from drawing its own letterbox. n64-picture-clips.txt is shared with the Windows app, which also reads
/// its other lines (borders of the Virtual Console picture); only the "cheat" lines are read here.
/// </summary>
public static class PictureClip
{
    private static readonly Lazy<Dictionary<(uint, uint), List<(uint, uint)>>> Cheats = new(Load);

    /// <summary>
    /// The instructions that stop a game from drawing its own letterbox, empty for most games. They are tied to the exact ROM by its
    /// header checksums, so nothing is ever written into another game's memory.
    /// </summary>
    /// <param name="crc1">First header checksum.</param>
    /// <param name="crc2">Second header checksum.</param>
    public static IReadOnlyList<(uint Address, uint Instruction)> LetterboxPatches(uint crc1, uint crc2) =>
        Cheats.Value.TryGetValue((crc1, crc2), out var patches) ? patches : [];

    private static Dictionary<(uint, uint), List<(uint, uint)>> Load()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("n64-picture-clips.txt")
            ?? throw new InvalidOperationException("Embedded n64-picture-clips.txt is missing.");
        using var reader = new StreamReader(stream);
        var cheats = new Dictionary<(uint, uint), List<(uint, uint)>>();
        while (reader.ReadLine() is { } line)
        {
            var f = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (f.Length == 0 || f[0] != "cheat") continue;
            uint Hex(int i) => uint.Parse(f[i], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            if (!cheats.TryGetValue((Hex(1), Hex(2)), out var list)) cheats[(Hex(1), Hex(2))] = list = [];
            list.Add((Hex(3), Hex(4)));
        }
        return cheats;
    }
}
