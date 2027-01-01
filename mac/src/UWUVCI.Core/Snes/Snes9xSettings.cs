using System.Globalization;

namespace UWUVCI.Core.Snes;

/// <summary>The <c>settings.xml</c> a bundled Snes9x GX reads for its game.</summary>
public static class Snes9xSettings
{
    /// <summary>
    /// A 4:3 column on the 16:9 screen, Sharp Bilinear, and the black lines the game keeps grown out of the screen by the emulator
    /// itself, which measures every frame as the game plays. The file is written over the one on the SD card, which only loses the
    /// keys named here.
    /// </summary>
    public static string Build(SnesGame game)
    {
        var keys = new (string Name, object Value)[]
        {
            ("videoAspectRatioCorrection", 0), ("videoZoomHor", 0.75), ("videoZoomVert", 1),
            ("videoXshift", 0), ("videoYshift", 0), ("videoAutoCrop", 1), ("videoAutoCropSides", game.Sides),
            ("videoUpscalingFilter", 2 /* sharp bilinear */), ("videoBilinearFilter", 0), ("videoScanlines", 0),
            ("controller", game.Players > 2 ? 7 /* four pads */ : 6 /* two pads */), ("sfxOverclock", 0), ("hiResolution", 1),
        };
        var lines = keys.Select(k => string.Create(CultureInfo.InvariantCulture, $"    <setting name=\"{k.Name}\" value=\"{k.Value}\"/>"));
        return "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<file app=\"Snes9xGX\">\n  <section name=\"Game\">\n" +
            string.Join('\n', lines) + "\n  </section>\n</file>\n";
    }
}
