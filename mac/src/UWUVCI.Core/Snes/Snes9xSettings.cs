using System.Globalization;

namespace UWUVCI.Core.Snes;

/// <summary>The <c>settings.xml</c> a bundled Snes9x GX reads for its game.</summary>
public static class Snes9xSettings
{
    /// <summary>
    /// A 4:3 column on the 16:9 screen, Sharp Bilinear, and the game's own black margins grown out of the screen. The file is written over
    /// the one on the SD card, which only loses the keys named here.
    /// </summary>
    /// <exception cref="InvalidDataException">The crop is more than the emulator can zoom.</exception>
    public static string Build(SnesGame game)
    {
        var (top, bottom, left, right, height) = game.Crop;
        // Half a percent over on a cropped picture: the shift is a whole number, and rounding must not show black.
        var zoomVert = (double)height / (height - top - bottom) * (top + bottom > 0 ? 1.005 : 1);
        var zoomHor = 0.75 * 256 / (256 - left - right);
        // Keep what is left centred. Shift units are 1/640 of the screen width and 1/480 of its height.
        var shiftX = (int)Math.Round((right - left) / 2.0 / 256 * zoomHor * 640);
        var shiftY = (int)Math.Round((bottom - top) / 2.0 / height * zoomVert * 480);
        // Snes9x GX silently resets a zoom outside (0.5, 1.5) to 1.
        if (zoomHor is <= 0.5 or >= 1.5 || zoomVert is <= 0.5 or >= 1.5) throw new InvalidDataException("The crop is too large.");
        // Where the first and last lines kept land, in 1/480 of the screen's height: at its edges or just outside.
        double Row(int line) => 240 - 240 * zoomVert + shiftY + 480 * zoomVert * line / height;
        if (Row(top) is < -3 or > 0 || Row(height - bottom) is < 480 or > 483) throw new InvalidDataException("The crop moves the picture off screen.");

        var keys = new (string Name, object Value)[]
        {
            ("videoAspectRatioCorrection", 0), ("videoZoomHor", zoomHor), ("videoZoomVert", zoomVert),
            ("videoXshift", shiftX), ("videoYshift", shiftY),
            ("videoUpscalingFilter", 2 /* sharp bilinear */), ("videoBilinearFilter", 0), ("videoScanlines", 0),
            ("controller", game.Players > 2 ? 7 /* four pads */ : 6 /* two pads */), ("sfxOverclock", 0), ("hiResolution", 1),
        };
        var lines = keys.Select(k => string.Create(CultureInfo.InvariantCulture, $"    <setting name=\"{k.Name}\" value=\"{k.Value}\"/>"));
        return "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<file app=\"Snes9xGX\">\n  <section name=\"Game\">\n" +
            string.Join('\n', lines) + "\n  </section>\n</file>\n";
    }
}
