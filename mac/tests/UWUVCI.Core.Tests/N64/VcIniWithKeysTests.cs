using UWUVCI.Core.N64;

namespace UWUVCI.Core.Tests.N64;

public class VcIniWithKeysTests
{
    [Fact]
    public void ReplacesTheValueOfAKeyThatAlreadyExistsInTheSection()
    {
        var ini = VcIni.WithKeys("[RomOption]\nRetraceByVsync = 1\nTrueBoot = 1\n", [("RomOption", "RetraceByVsync", "0")]);
        Assert.Equal("[RomOption]\nRetraceByVsync = 0\nTrueBoot = 1\n", ini);
    }

    [Fact]
    public void AddsAMissingKeyRightAfterTheSectionHeaderKeepingKeysConsecutive()
    {
        var ini = VcIni.WithKeys("[RomOption]\nA = 1\n\n[Input]\nStickModify = 2\n", [("RomOption", "UseTimer", "1")]);
        Assert.Contains("[RomOption]\nUseTimer = 1\nA = 1\n", ini);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(ini, @"UseTimer"));
    }

    [Fact]
    public void InsertsAKeyOfRenderRightAfterTheHeader()
    {
        var ini = VcIni.WithKeys("[Render]\nClipRight = 33\n", [("Render", "CanvasWidth", "864")]);
        Assert.Equal("[Render]\nCanvasWidth = 864\nClipRight = 33\n", ini);
    }

    [Fact]
    public void KeepsCrlfLineEndingsOfTheInput()
    {
        var ini = VcIni.WithKeys("[RomOption]\r\nBackupType = 3\r\n", [("RomOption", "UseTimer", "1"), ("Idle", "Count", "0")]);
        Assert.Equal("[RomOption]\r\nUseTimer = 1\r\nBackupType = 3\r\n\r\n[Idle]\r\nCount = 0\r\n", ini);
    }

    [Fact]
    public void CreatesTheSectionWhenItIsMissing()
    {
        var ini = VcIni.WithKeys("[RomOption]\nA = 1\n", [("Idle", "Count", "0")]);
        Assert.EndsWith("\n[Idle]\nCount = 0\n", ini);
    }

    [Fact]
    public void DoesNotTouchAKeyWithTheSameNameInAnotherSection()
    {
        var ini = VcIni.WithKeys("[RomOption]\nCount = 5\n\n[Idle]\nCount = 2\n", [("Idle", "Count", "0")]);
        Assert.Equal("[RomOption]\nCount = 5\n\n[Idle]\nCount = 0\n", ini);
    }

    [Fact]
    public void LeavesTheIniAloneWithNoKeys() =>
        Assert.Equal("[RomOption]\nA = 1\n", VcIni.WithKeys("[RomOption]\nA = 1\n", []));

    [Theory]
    [InlineData("Rom\nOption", "A", "1")]
    [InlineData("RomOption", "A\n[X]", "1")]
    [InlineData("RomOption", "A", "1\n[X]")]
    [InlineData("Rom]Option", "A", "1")]
    [InlineData("RomOption", "", "1")]
    public void RejectsNamesThatCouldInjectLinesOrSections(string section, string key, string value) =>
        Assert.Throws<ArgumentException>(() => VcIni.WithKeys("[RomOption]\n", [(section, key, value)]));
}
