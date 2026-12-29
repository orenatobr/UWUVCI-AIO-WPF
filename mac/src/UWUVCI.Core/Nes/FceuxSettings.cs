namespace UWUVCI.Core.Nes;

/// <summary>The <c>settings.xml</c> a bundled FCE Ultra GX reads for its game.</summary>
public static class FceuxSettings
{
    /// <summary>
    /// A 4:3 picture on the 16:9 screen, Sharp Bilinear, and the game's borders cut. The console's own sprite limit stays, since games
    /// lean on it. The file is applied over the one on the SD card, which only loses the keys named here.
    /// </summary>
    public static string Build(NesGame game)
    {
        var keys = new (string Name, object Value)[]
        {
            ("videoAspectRatioCorrection", 1 /* 4:3 on a 16:9 screen */), ("hideOverscan", (int)game.Overscan),
            ("videoZoomHor", 1), ("videoZoomVert", 1), ("videoXshift", 0), ("videoYshift", 0),
            ("videoUpscalingFilter", 2 /* sharp bilinear */), ("videoBilinearFilter", 0), ("videoScanlines", 0),
            ("controller", game.Players > 2 ? 3 /* four pads */ : 2 /* two pads */), ("spriteLimit", 1),
            ("timing", 2 /* by the ROM */),
        };
        var lines = keys.Select(k => $"    <setting name=\"{k.Name}\" value=\"{k.Value}\"/>");
        return "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<file app=\"FCE Ultra GX\" version=\"4.1.0\">\n  <section name=\"Game\">\n" +
            string.Join('\n', lines) + "\n  </section>\n</file>\n";
    }
}
