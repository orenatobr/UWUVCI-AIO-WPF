using UWUVCI.Core.N64;

namespace UWUVCI.Core.Tests.N64;

public class VcIniTests
{
    [Fact]
    public void Build_Defaults_MatchesIniCreatorLayout()
    {
        var ini = VcIni.Build(new VcIniOptions("Test Game", "US"));
        Assert.Equal(";Test Game US\r\n[RomOption]\r\nBackupType = 0\r\nBackupSize = 512\r\n", ini);
    }

    [Fact]
    public void Build_WritesOptionalKeysInCreatorOrder()
    {
        var ini = VcIni.Build(new VcIniOptions("G", "EU")
        {
            BackupType = BackupType.Eeprom,
            BackupSize = "2048",
            RetraceByVsync = true,
            UseTimer = true,
            TrueBoot = true,
            ExpansionPak = true,
            Rumble = true,
        });
        Assert.Equal(
            ";G EU\r\n[RomOption]\r\nBackupType = 3\r\nBackupSize = 2048\r\nRetraceByVsync = 1\r\nUseTimer = 1\r\nTrueBoot = 1\r\nRamSize = 0x800000\r\nRumble = 1\r\n",
            ini);
    }

    [Fact]
    public void Build_RumbleWinsOverMemPack()
    {
        var ini = VcIni.Build(new VcIniOptions("G", "US") { Rumble = true, MemPack = true });
        Assert.Contains("Rumble = 1", ini);
        Assert.DoesNotContain("MemPak", ini);
    }

    [Fact]
    public void Build_MemPackAlone()
    {
        var ini = VcIni.Build(new VcIniOptions("G", "US") { MemPack = true });
        Assert.EndsWith("MemPak = 1\r\n", ini);   // the engine reads MemPak; MemPack is not a key it knows
    }

    [Theory]
    [InlineData("1024")]
    [InlineData("")]
    [InlineData("512\nRamSize = 1")]
    public void Build_RejectsUnknownBackupSize(string size) =>
        Assert.Throws<ArgumentException>(() => VcIni.Build(new VcIniOptions("G", "US") { BackupSize = size }));

    [Theory]
    [InlineData("Evil\n[RomOption]")]
    [InlineData("a\rb")]
    public void Build_RejectsNewlinesInName(string name) =>
        Assert.Throws<ArgumentException>(() => VcIni.Build(new VcIniOptions(name, "US")));

    [Fact]
    public void Build_NullBackupSize_OmitsKey()
    {
        var ini = VcIni.Build(new VcIniOptions("G", "US") { BackupType = BackupType.Flash, BackupSize = null });
        Assert.DoesNotContain("BackupSize", ini);
        Assert.Contains("BackupType = 2", ini);
    }

    [Fact]
    public void Build_AppendsExtraSectionsAfterBlankLine()
    {
        var ini = VcIni.Build(new VcIniOptions("G", "US") { ExtraSections = "[Input]\r\nStickModify = 2" });
        Assert.EndsWith("\r\n\r\n[Input]\r\nStickModify = 2\r\n", ini);
    }

    [Fact]
    public void Build_WritesTheEepromInitValueOnlyForAnEeprom()
    {
        var eeprom = VcIni.Build(new VcIniOptions("G", "EU") { BackupType = BackupType.Eeprom, BackupSize = "2048", EepromInitValue = 255 });
        Assert.Contains("BackupSize = 2048\r\nEEROMInitValue = 255\r\n", eeprom);
        var sram = VcIni.Build(new VcIniOptions("G", "EU") { BackupType = BackupType.Sram, BackupSize = null, EepromInitValue = 255 });
        Assert.DoesNotContain("EEROMInitValue", sram);
    }

    [Fact]
    public void Build_OmitsTheEepromInitValueByDefault() =>
        Assert.DoesNotContain("EEROMInitValue", VcIni.Build(new VcIniOptions("G", "EU") { BackupType = BackupType.Eeprom }));
}
