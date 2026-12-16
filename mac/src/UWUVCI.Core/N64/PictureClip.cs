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
    /// <summary>
    /// Cut for a game nobody has measured: the usual N64 overscan margin, which a TV of the time hid. Measured borders run
    /// from 11 to 31 pixels, and games that fill the frame lose about 3% of each edge.
    /// </summary>
    public static readonly PictureClip Overscan = new(16, 16, 16, 16);

    // By game code. Measured values are the smallest border seen over several scenes in Cemu 2.6 (COMPATIBILITY.md); the
    // others come from the inis published by UWUVCI (UWUVCI-IMAGES) and by Nintendo in the official releases.
    private static readonly Dictionary<string, PictureClip> Known = new(StringComparer.Ordinal)
    {
        ["CFZE"] = new(15, 17, 23, 23),                                   // F-Zero X, measured
        ["CLBE"] = new(6, 6, 8, 8), ["NLBP"] = new(6, 6, 8, 8),           // Mario Party 2
        ["NMWE"] = new(6, 6, 8, 8), ["NMWJ"] = new(6, 6, 8, 8), ["NMWP"] = new(6, 6, 8, 8),
        ["NBIE"] = new(0, 47, 0, 55), ["NBZE"] = new(0, 47, 0, 55),       // NFL Blitz
        ["NFBE"] = new(0, 47, 0, 55), ["NSZE"] = new(0, 47, 0, 55),
        ["NBKE"] = new(0, 47, 0, 55), ["NBKP"] = new(0, 0, 0, 55),        // Banjo-Kazooie
        ["NBME"] = new(11, 13, 15, 17),                                   // Bomberman 64, measured
        ["NDOP"] = new(14, 14, 11, 14),                                   // Donkey Kong 64 (EU), measured
        ["NKTE"] = new(0, 0, 0, 2), ["NKTJ"] = new(0, 0, 0, 2),           // Mario Kart 64
        ["NM8E"] = new(2, 0, 2, 2), ["NM8J"] = new(2, 0, 2, 2),           // Mario Tennis
        ["NOBE"] = new(0, 3, 0, 5), ["NOBJ"] = new(0, 3, 4, 5),           // Ogre Battle 64
        ["NSUE"] = new(28, 28, 36, 36),
        ["NTEA"] = new(9, 0, 12, 4),                                      // 1080 Snowboarding
        ["NYSE"] = new(4, 4, 4, 4), ["NYSJ"] = new(4, 4, 4, 4),           // Yoshi's Story
        ["NYWE"] = default,                                               // Harvest Moon 64 fills the frame
        // Majora's Mask: only the side cut. Its bars in cutscenes are the game's own letterbox.
        ["NZSE"] = new(0, 0, 5, 0), ["NZSJ"] = new(0, 0, 5, 0), ["NZSP"] = new(0, 0, 5, 0),
    };

    /// <summary>The cut for a game code, or <see cref="Overscan"/> for one that is not in the table.</summary>
    /// <param name="gameCode">Four letter code of the ROM header, such as NBKP.</param>
    public static PictureClip ForCode(string gameCode) => Known.GetValueOrDefault(gameCode, Overscan);

    /// <summary>The cut as shares of the picture for the frame layout, or null when nothing is cut.</summary>
    public FrameCrop? ToCrop() => this == default ? null : new FrameCrop(Right / 640f, Bottom / 480f, Left / 640f, Top / 480f);
}
