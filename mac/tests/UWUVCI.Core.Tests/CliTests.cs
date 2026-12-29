using UWUVCI.Core.Tests.N64;

namespace UWUVCI.Core.Tests;

public class CliTests
{
    private static (int Code, string Out, string Err) Run(params string[] args)
    {
        var o = new StringWriter(); var e = new StringWriter();
        int code = Cli.Run(args, o, e);
        return (code, o.ToString(), e.ToString());
    }

    [Fact]
    public void Detect_PrintsWhatTheTitleWouldBeBuiltWith()
    {
        using var f = new Our64Fixture();
        var (code, o, _) = Run("detect", f.MarioKart());
        Assert.Equal(0, code);
        Assert.Contains("Mario Kart 64", o);
        Assert.Contains("720p, auto resume on, crop 4,3,0,3", o);
        Assert.DoesNotContain("defaults", o);
    }

    [Fact]
    public void N64Layout_BuildsTheTitleFromALocalRelease_AndRefusesBadOptions()
    {
        using var f = new Our64Fixture();
        var rom = f.MarioKart();
        var outDir = Path.Combine(f.Dir.FullName, "out");

        var (code, o, _) = Run("n64-layout", rom, "My Game", outDir, "--our64", f.Release);

        Assert.Equal(0, code);
        Assert.Contains(Path.Combine(outDir, "base"), o);
        Assert.True(File.Exists(Path.Combine(outDir, "base", "code", "our64.rpx")));
        Assert.Equal(2, Run("n64-layout", rom, "My Game", outDir, "--widescreen").Code);
    }

    [Fact]
    public void N64Pack_WithoutAKey_FailsBeforeAnyDownload()
    {
        using var f = new Our64Fixture();
        var outDir = Path.Combine(f.Dir.FullName, "out");
        var (code, _, err) = Run("n64-pack", f.MarioKart(), "G", outDir);
        Assert.Equal(2, code);
        Assert.Contains("--key", err);
        Assert.False(Directory.Exists(outDir));
    }

    [Fact]
    public void UnknownCommand_PrintsUsage()
    {
        var (code, _, err) = Run("bogus");
        Assert.Equal(2, code);
        Assert.Contains("n64-layout", err);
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
