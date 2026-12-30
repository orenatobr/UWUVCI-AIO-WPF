using System.Text;
using System.Xml.Linq;
using UWUVCI.Core.Genesis;
using UWUVCI.Core.Injection;

namespace UWUVCI.Core.Tests.Genesis;

public sealed class GenesisInjectTests : IDisposable
{
    private readonly DirectoryInfo _dir = Directory.CreateTempSubdirectory("uwuvci-genesis-");

    public void Dispose() => _dir.Delete(true);

    private static byte[] Image(string system = "SEGA MEGA DRIVE ")
    {
        var rom = new byte[0x400];
        Encoding.ASCII.GetBytes(system).CopyTo(rom, 0x100);
        return rom;
    }

    private string Rom(string name, byte[]? image = null)
    {
        var path = Path.Combine(_dir.FullName, name);
        File.WriteAllBytes(path, image ?? Image());
        return path;
    }

    private string Prepare(string rom, string name = "Super Game") =>
        WupInjector.Prepare(new InjectRequest(GameConsole.Genesis, rom, name), Path.Combine(_dir.FullName, "work"));

    [Theory]
    [InlineData("SEGA MEGA DRIVE ")]
    [InlineData("SEGA GENESIS    ")]
    [InlineData(" SEGA GENESIS   ")]
    public void Check_AcceptsTheHeaderOfACartridge(string system) => GenesisInjector.Check(Image(system));

    [Fact]
    public void Check_RefusesWhatIsNotAMegaDriveRom()
    {
        Assert.Throws<InvalidDataException>(() => GenesisInjector.Check([]));
        Assert.Throws<InvalidDataException>(() => GenesisInjector.Check(new byte[0x400]));
        Assert.Throws<InvalidDataException>(() => GenesisInjector.Check(Image("SEGA 32X        ")));
    }

    [Fact]
    public void Prepare_BuildsAWholeTitle_WithoutAnyBase()
    {
        var title = Prepare(Rom("Super Game (USA).md"), "Super Game|The Sequel");

        foreach (var file in new[] { "code/genplusgx-wiiu.rpx", "code/app.xml", "code/cos.xml", "content/Super Game (USA).md", "content/genplusgx.ini",
                     "meta/meta.xml", "meta/iconTex.tga", "meta/bootTvTex.tga", "meta/bootDrcTex.tga", "meta/bootLogoTex.tga",
                     "meta/bootMovie.h264", "meta/bootSound.btsnd" })
            Assert.True(File.Exists(Path.Combine(title, file)), file);

        Assert.Equal("Super Game (USA).md\n", File.ReadAllText(Path.Combine(title, "content", "genplusgx.ini")));
        Assert.Contains(">genplusgx-wiiu.rpx<", File.ReadAllText(Path.Combine(title, "code", "cos.xml")));
        var meta = XDocument.Load(Path.Combine(title, "meta", "meta.xml")).Root!;
        Assert.Equal("Genesis Plus GX", meta.Element("publisher_en")!.Value);
        Assert.Equal("Super Game\nThe Sequel", meta.Element("longname_en")!.Value);
    }

    [Fact]
    public void Prepare_NotARom_Throws() =>
        Assert.Throws<InvalidDataException>(() => Prepare(Rom("bad.md", new byte[0x400])));
}
