namespace UWUVCI.Core.Nes;

/// <summary>The <c>settings.xml</c> a bundled FCE Ultra GX reads for its game.</summary>
public static class FceuxSettings
{
    /// <summary>
    /// A 4:3 picture on the 16:9 screen, Sharp Bilinear, the game's borders cut, and the black lines it draws beyond them measured and
    /// cut as it plays. The console's own sprite limit stays, since games lean on it. A is A and B is B on every pad, with no turbo buttons. The file is applied over the one on the SD card, which only
    /// loses what is named here.
    /// </summary>
    public static string Build(NesGame game)
    {
        var keys = new (string Name, object Value)[]
        {
            ("videoAspectRatioCorrection", 1 /* 4:3 on a 16:9 screen */), ("hideOverscan", (int)game.Overscan),
            ("videoZoomHor", 1), ("videoZoomVert", 1), ("videoXshift", 0), ("videoYshift", 0), ("videoAutoCrop", 1),
            ("videoUpscalingFilter", 2 /* sharp bilinear */), ("videoBilinearFilter", 0), ("videoScanlines", 0),
            ("controller", game.Players > 2 ? 3 /* four pads */ : 2 /* two pads */), ("spriteLimit", 1),
            ("timing", 2 /* by the ROM */),
        };
        var lines = keys.Select(k => $"    <setting name=\"{k.Name}\" value=\"{k.Value}\"/>");
        // NES B, NES A, turbo B and turbo A, in the emulator's button bits (A 1, B 2). Its own default puts a turbo on A.
        var pads = new[] { "gcpad", "classic", "wupc", "wiidrc" }.Select(pad => $"    <controller name=\"btnmapping_pad_{pad}\">" +
            string.Concat(new[] { 2, 1, 0, 0 }.Select((bit, i) => $"<button number=\"{i}\" assignment=\"{bit}\"/>")) + "</controller>");
        return "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<file app=\"FCE Ultra GX\" version=\"4.1.0\">\n  <section name=\"Game\">\n" +
            string.Join('\n', lines.Concat(pads)) + "\n  </section>\n</file>\n";
    }
}
