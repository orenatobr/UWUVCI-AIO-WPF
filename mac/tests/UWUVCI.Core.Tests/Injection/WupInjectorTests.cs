using UWUVCI.Core.Injection;
using UWUVCI.Core.Tests.N64;

namespace UWUVCI.Core.Tests.Injection;

public class WupInjectorTests
{
    [Fact]
    public void Prepare_OtherConsoles_AreReportedAsUnsupported()
    {
        using var f = new Our64Fixture();
        var req = new InjectRequest(GameConsole.Gba, f.MarioKart(), "x");
        Assert.Throws<NotSupportedException>(() => WupInjector.Prepare(req, f.Dir.FullName));
    }

    [Fact]
    public void Prepare_MissingRom_Throws()
    {
        using var f = new Our64Fixture();
        Assert.Throws<FileNotFoundException>(() => WupInjector.Prepare(f.Request("/nope.z64"), f.Dir.FullName));
    }

    [Fact]
    public void UniqueOutput_SanitizesNameAndAvoidsCollisions()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var first = WupInjector.UniqueOutput(root.FullName, GameConsole.N64, "Banjo: Tooie!");
            Assert.EndsWith("[WUP][N64] Banjo Tooie", first);
            Directory.CreateDirectory(first);
            Assert.EndsWith("[WUP][N64] Banjo Tooie_0", WupInjector.UniqueOutput(root.FullName, GameConsole.N64, "Banjo: Tooie!"));
            Assert.EndsWith("[WUP][N64] NoName", WupInjector.UniqueOutput(root.FullName, GameConsole.N64, "???"));
        }
        finally { root.Delete(true); }
    }

    [Theory]
    [InlineData("zz")]
    [InlineData("")]
    public void Pack_RejectsBadKey(string key) =>
        Assert.Throws<ArgumentException>(() => WupPacker.Pack("/x", "/y", key));

    [Fact]
    public void Pack_RejectsIncompleteBase()
    {
        using var b = new TestBase();
        Directory.Delete(Path.Combine(b.Root.FullName, "meta"), true);
        Assert.Throws<DirectoryNotFoundException>(() =>
            WupPacker.Pack(b.Root.FullName, "/tmp/out", new string('A', 32)));
    }

    [Fact]
    public void Run_N64_PacksAnInstallableTitle_WithTheTitleIdOfItsAppXml()
    {
        // CNUSPACKER looks for app.xml under "<in>\\code\\app.xml"; without the shim it found nothing on macOS and packed title id 0.
        using var f = new Our64Fixture();
        var output = WupInjector.Run(f.Request(f.MarioKart(), "Pack Test"), f.Dir.FullName, new string('0', 32));
        Assert.EndsWith("[WUP][N64] Pack Test", output);
        foreach (var file in new[] { "title.tmd", "title.tik", "title.cert", "00000000.app" })
            Assert.True(File.Exists(Path.Combine(output, file)), file);
        var id = Convert.ToHexString(File.ReadAllBytes(Path.Combine(output, "title.tmd")).AsSpan(0x18C, 8)); // title id in the TMD header
        Assert.NotEqual("0000000000000000", id);
        Assert.StartsWith("00050002", id);
    }

    [Fact]
    public void Pack_RefusesStrayFilesInBaseRoot()
    {
        using var b = new TestBase();
        File.WriteAllText(Path.Combine(b.Root.FullName, "stray.z64"), "x");
        Assert.Throws<InvalidDataException>(() =>
            WupPacker.Pack(b.Root.FullName, Path.Combine(b.Root.FullName, "..", "o"), new string('0', 32)));
    }
}
