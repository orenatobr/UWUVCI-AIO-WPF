using UWUVCI.Core.N64;

namespace UWUVCI.Core.Tests.N64;

public class VcIniRenderKeysTests
{
    [Fact]
    public void AddsARenderSectionWithEveryKeyOnItsOwnLine()
    {
        var ini = VcIni.WithRenderKeys("[RomOption]\nBackupType = 3\n", [("CanvasWidth", "864"), ("CanvasHeight", "648")]);
        Assert.Contains("[Render]\n", ini);
        Assert.Contains("\nCanvasWidth = 864\n", ini);
        Assert.Contains("\nCanvasHeight = 648\n", ini);
        Assert.DoesNotContain("\n\nCanvas", ini);   // no blank line is needed any more: the ini is written with CRLF
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(ini, @"\[Render\]"));
    }

    [Fact]
    public void PutsTheKeysInsideAnExistingRenderSection()
    {
        var ini = VcIni.WithRenderKeys("[RomOption]\nA = 1\n\n[Render]\nClipRight = 33\n", [("CanvasWidth", "864")]);
        Assert.Contains("[Render]\nCanvasWidth = 864\nClipRight = 33\n", ini);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(ini, @"\[Render\]"));
    }

    [Fact]
    public void LeavesTheIniAloneWithNoKeys() =>
        Assert.Equal("[RomOption]\nA = 1\n", VcIni.WithRenderKeys("[RomOption]\nA = 1\n", []));
}
