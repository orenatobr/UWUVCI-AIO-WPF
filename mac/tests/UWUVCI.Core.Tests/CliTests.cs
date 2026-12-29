using UWUVCI.Core.Tests.Injection;

namespace UWUVCI.Core.Tests;

public class CliTests
{
    private static string Rom(string dir)
    {
        var rom = new byte[0x100];
        rom[0] = 0x80; rom[1] = 0x37; rom[2] = 0x12; rom[3] = 0x40;
        var p = Path.Combine(dir, "g.z64");
        File.WriteAllBytes(p, rom);
        return p;
    }

    private static (int Code, string Out, string Err) Run(params string[] args)
    {
        var o = new StringWriter(); var e = new StringWriter();
        int code = Cli.Run(args, o, e);
        return (code, o.ToString(), e.ToString());
    }

    [Fact]
    public void VcLayout_InjectsIntoACopyAndPrintsTheCemuPath()
    {
        using var b = new TestBase();
        var work = Directory.CreateTempSubdirectory();
        try
        {
            var rom = Rom(work.FullName);
            var (code, o, _) = Run("vc-layout", rom, b.Root.FullName, "My Game", Path.Combine(work.FullName, "out"));
            Assert.Equal(0, code);
            var baseDir = Path.Combine(work.FullName, "out", "base");
            Assert.Contains(baseDir, o);
            Assert.Equal(0x100, new FileInfo(Path.Combine(baseDir, "content", "rom", "NAAE.z64")).Length);
            Assert.Contains("[RomOption]", File.ReadAllText(Path.Combine(baseDir, "content", "config", "NAAE.z64.ini")));
            Assert.Equal(new byte[] { 1, 2, 3, 4 }, File.ReadAllBytes(Path.Combine(b.Content, "rom", "NAAE.z64"))); // original untouched
        }
        finally { work.Delete(true); }
    }

    [Theory]
    [InlineData("on", true)]
    [InlineData("off", false)]
    public void VcLayout_PakFlag_SetsRamSize(string value, bool expected)
    {
        using var b = new TestBase();
        var work = Directory.CreateTempSubdirectory();
        try
        {
            var (code, _, _) = Run("vc-layout", Rom(work.FullName), b.Root.FullName, "G", Path.Combine(work.FullName, "o"), "--pak", value);
            Assert.Equal(0, code);
            var ini = File.ReadAllText(Path.Combine(work.FullName, "o", "base", "content", "config", "NAAE.z64.ini"));
            Assert.Equal(expected, ini.Contains("RamSize = 0x800000"));
        }
        finally { work.Delete(true); }
    }

    [Fact]
    public void VcLayout_WidescreenFlag_StretchesTheFrameLayout()
    {
        using var b = new TestBase();
        File.WriteAllBytes(Path.Combine(b.Content, "FrameLayout.arc"), FrameLayoutArc.Build());
        var work = Directory.CreateTempSubdirectory();
        try
        {
            var (code, _, _) = Run("vc-layout", Rom(work.FullName), b.Root.FullName, "G", Path.Combine(work.FullName, "o"), "--widescreen", "--no-dark-filter");
            Assert.Equal(0, code);
            var arc = File.ReadAllBytes(Path.Combine(work.FullName, "o", "base", "content", "FrameLayout.arc"));
            Assert.Equal(new byte[] { 0x44, 0xF0, 0x00, 0x00 }, arc[FrameLayoutArc.FrameWidthOffset..(FrameLayoutArc.FrameWidthOffset + 4)]);
            Assert.Equal(0, arc[FrameLayoutArc.MaskFlagOffset]);
        }
        finally { work.Delete(true); }
    }

    [Theory]
    [InlineData("1280x960")]
    [InlineData("912x684")]
    [InlineData("100x100")]
    [InlineData("864")]
    public void VcLayout_RejectsACanvasTheConsoleCannotAllocate(string size)
    {
        using var b = new TestBase();
        var work = Directory.CreateTempSubdirectory();
        try
        {
            var (code, _, err) = Run("vc-layout", Rom(work.FullName), b.Root.FullName, "G", Path.Combine(work.FullName, "o"), "--canvas", size);
            Assert.Equal(2, code);
            Assert.Contains("MEM1", err);
        }
        finally { work.Delete(true); }
    }

    [Fact]
    public void VcLayout_RejectsShadowAlwaysTogetherWithNoShadowAlways()
    {
        using var b = new TestBase();
        var work = Directory.CreateTempSubdirectory();
        try
        {
            var (code, _, err) = Run("vc-layout", Rom(work.FullName), b.Root.FullName, "G", Path.Combine(work.FullName, "o"), "--shadow-always", "--no-shadow-always");
            Assert.Equal(2, code);
            Assert.Contains("cannot be used together", err);
        }
        finally { work.Delete(true); }
    }

    [Theory]
    [InlineData("--pacing vsync --canvas 640x480")]   // one badly split argument must not be ignored silently
    [InlineData("--pacin")]
    [InlineData("--turbo")]
    public void VcLayout_RejectsAnOptionItDoesNotKnow(string option)
    {
        using var b = new TestBase();
        var work = Directory.CreateTempSubdirectory();
        try
        {
            var (code, _, err) = Run("vc-layout", Rom(work.FullName), b.Root.FullName, "G", Path.Combine(work.FullName, "o"), option);
            Assert.Equal(2, code);
            Assert.Contains("unknown option", err);
        }
        finally { work.Delete(true); }
    }

    [Fact]
    public void VcLayout_AcceptsEveryOptionItDocuments()
    {
        using var b = new TestBase();
        var work = Directory.CreateTempSubdirectory();
        try
        {
            var (code, _, err) = Run("vc-layout", Rom(work.FullName), b.Root.FullName, "G", Path.Combine(work.FullName, "o"),
                "--pak", "off", "--save-type", "sram", "--pacing", "timer", "--canvas", "864x648", "--ini", "RomOption.UseTimer=1",
                "--widescreen", "--no-dark-filter", "--no-copy-depth", "--no-copy-color", "--shadow-always", "--no-sample-both");
            Assert.Equal(0, code);
            Assert.Equal(string.Empty, err);
        }
        finally { work.Delete(true); }
    }

    [Fact]
    public void VcLayout_RejectsAnUnknownPacing()
    {
        using var b = new TestBase();
        var work = Directory.CreateTempSubdirectory();
        try
        {
            var (code, _, err) = Run("vc-layout", Rom(work.FullName), b.Root.FullName, "G", Path.Combine(work.FullName, "o"), "--pacing", "fast");
            Assert.Equal(2, code);
            Assert.Contains("--pacing must be none, timer or vsync", err);
        }
        finally { work.Delete(true); }
    }

    [Theory]
    [InlineData("sram", "BackupType = 1")]
    [InlineData("flash", "BackupType = 2")]
    [InlineData("eeprom", "BackupType = 3")]
    [InlineData("auto", "BackupType = 0")]
    public void VcLayout_SaveTypeFlag_SetsBackupType(string value, string expected)
    {
        using var b = new TestBase();
        var work = Directory.CreateTempSubdirectory();
        try
        {
            var (code, _, _) = Run("vc-layout", Rom(work.FullName), b.Root.FullName, "G", Path.Combine(work.FullName, "o"), "--save-type", value);
            Assert.Equal(0, code);
            Assert.Contains(expected, File.ReadAllText(Path.Combine(work.FullName, "o", "base", "content", "config", "NAAE.z64.ini")));
        }
        finally { work.Delete(true); }
    }

    [Fact]
    public void VcLayout_UnknownSaveType_FailsWithAMessage()
    {
        var (code, _, err) = Run("vc-layout", "/nope.z64", "/nope-base", "G", "/tmp/uwuvci-never", "--save-type", "tape");
        Assert.NotEqual(0, code);
        Assert.Contains("--save-type", err);
    }

    [Fact]
    public void VcLayout_MissingBase_FailsWithAMessage()
    {
        var (code, _, err) = Run("vc-layout", "/nope.z64", "/nope-base", "G", "/tmp/uwuvci-never");
        Assert.Equal(2, code);
        Assert.False(string.IsNullOrWhiteSpace(err));
    }

    [Fact]
    public void VcPack_RequiresAValidKey()
    {
        using var b = new TestBase();
        var work = Directory.CreateTempSubdirectory();
        try
        {
            var (code, _, err) = Run("vc-pack", Rom(work.FullName), b.Root.FullName, "G", work.FullName, "--key", "zz");
            Assert.Equal(2, code);
            Assert.Contains("key", err, StringComparison.OrdinalIgnoreCase);
        }
        finally { work.Delete(true); }
    }

    [Fact]
    public void UnknownCommand_PrintsUsage()
    {
        var (code, _, err) = Run("bogus");
        Assert.Equal(2, code);
        Assert.Contains("vc-layout", err);
    }

    [Fact]
    public void BaseDownload_WithoutKeys_FailsBeforeAnyNetwork()
    {
        Environment.SetEnvironmentVariable("UWUVCI_TITLE_KEY", null);
        Environment.SetEnvironmentVariable("UWUVCI_COMMON_KEY", null);
        var (code, _, err) = Run("base-download", "00050000101a5900", "/tmp/uwuvci-never");
        Assert.Equal(2, code);
        Assert.Contains("UWUVCI_TITLE_KEY", err);
    }

    [Fact]
    public void BaseDownload_WrongTitleKey_IsRejectedWithoutEchoingIt()
    {
        const string wrong = "00000000000000000000000000000000";
        Environment.SetEnvironmentVariable("UWUVCI_TITLE_KEY", wrong);
        Environment.SetEnvironmentVariable("UWUVCI_COMMON_KEY", wrong);
        try
        {
            var (code, _, err) = Run("base-download", "00050000101a5900", "/tmp/uwuvci-never");
            Assert.Equal(2, code);
            Assert.Contains("does not match", err);
            Assert.DoesNotContain(wrong, err);
        }
        finally
        {
            Environment.SetEnvironmentVariable("UWUVCI_TITLE_KEY", null);
            Environment.SetEnvironmentVariable("UWUVCI_COMMON_KEY", null);
        }
    }

    [Fact]
    public void SnesLayout_BuildsTheTitleWithoutABase()
    {
        var dir = Directory.CreateTempSubdirectory("uwuvci-cli-snes-");
        try
        {
            var rom = Path.Combine(dir.FullName, "g.sfc");
            File.WriteAllBytes(rom, new byte[0x8000]);
            var output = new StringWriter();
            Assert.Equal(0, Cli.Run(["snes-layout", rom, "Game", dir.FullName], output, new StringWriter()));
            Assert.True(File.Exists(Path.Combine(dir.FullName, "base", "code", "snes9xgx-wiiu.rpx")));
            Assert.Equal(2, Cli.Run(["snes-layout", rom, "Game", dir.FullName, "--widescreen"], output, new StringWriter()));
            Assert.Equal(2, Cli.Run(["snes-pack", rom, "Game", dir.FullName], output, new StringWriter()));
        }
        finally { dir.Delete(true); }
    }
}
