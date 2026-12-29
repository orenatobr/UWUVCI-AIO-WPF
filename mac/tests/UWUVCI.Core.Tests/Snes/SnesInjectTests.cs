using System.Xml.Linq;
using UWUVCI.Core.Injection;
using UWUVCI.Core.Snes;

namespace UWUVCI.Core.Tests.Snes;

public sealed class SnesInjectTests : IDisposable
{
    private readonly DirectoryInfo _dir = Directory.CreateTempSubdirectory("uwuvci-snes-");

    public void Dispose() => _dir.Delete(true);

    private string Rom(string name, int length = 0x8000)
    {
        var path = Path.Combine(_dir.FullName, name);
        File.WriteAllBytes(path, new byte[length]);
        return path;
    }

    private string Prepare(string rom, string name = "Super Game") =>
        WupInjector.Prepare(new InjectRequest(GameConsole.Snes, rom, "", name), Path.Combine(_dir.FullName, "work"));

    [Theory]
    [InlineData(0x8000, true)]
    [InlineData(0x8000 + 512, true)]
    [InlineData(0x8000 + 1, false)]
    [InlineData(512, false)]
    [InlineData(0, false)]
    public void Hash_AcceptsWholeBanksWithOrWithoutACopierHeader(int length, bool valid)
    {
        if (valid) Assert.Equal(SnesRom.Hash(new byte[0x8000]), SnesRom.Hash(new byte[length]));
        else Assert.Throws<InvalidDataException>(() => SnesRom.Hash(new byte[length]));
    }

    [Fact]
    public void Games_HasTheMeasuredCrop()
    {
        Assert.Contains(SnesGames.All, g => g.Value.Crop.Top > 0);
        Assert.All(SnesGames.All.Values, g => Snes9xSettings.Build(g)); // every row is inside what the emulator accepts
    }

    [Fact]
    public void Settings_UnknownGame_Is4By3WithoutCrop()
    {
        var doc = XDocument.Parse(Snes9xSettings.Build(SnesGames.Default));
        string Value(string key) => doc.Descendants("setting").Single(s => (string?)s.Attribute("name") == key).Attribute("value")!.Value;
        Assert.Equal("0.75", Value("videoZoomHor"));
        Assert.Equal("1", Value("videoZoomVert"));
        Assert.Equal("6", Value("controller"));
    }

    [Fact]
    public void Settings_CropStretchesWhatIsLeft_AndFourPlayersGetFourPads()
    {
        var doc = XDocument.Parse(Snes9xSettings.Build(new SnesGame(4, new SnesCrop(8, 8, 0, 0))));
        string Value(string key) => doc.Descendants("setting").Single(s => (string?)s.Attribute("name") == key).Attribute("value")!.Value;
        Assert.Equal(224d / 208 * 1.005, double.Parse(Value("videoZoomVert"), System.Globalization.CultureInfo.InvariantCulture), 10);
        Assert.Equal("7", Value("controller"));
    }

    [Fact]
    public void Settings_CropThatLeavesTheEmulatorRange_Throws() =>
        Assert.Throws<InvalidDataException>(() => Snes9xSettings.Build(new SnesGame(1, new SnesCrop(60, 60, 0, 0))));

    [Fact]
    public void Prepare_BuildsAWholeTitle_WithoutAnyBase()
    {
        var title = Prepare(Rom("Super Game (USA).sfc"), "Super Game|The Sequel");

        foreach (var file in new[] { "code/snes9xgx-wiiu.rpx", "code/app.xml", "code/cos.xml", "content/Super Game (USA).sfc", "content/autoboot.ini",
                     "content/settings.xml", "meta/meta.xml", "meta/iconTex.tga", "meta/bootTvTex.tga", "meta/bootDrcTex.tga", "meta/bootLogoTex.tga",
                     "meta/bootMovie.h264", "meta/bootSound.btsnd" })
            Assert.True(File.Exists(Path.Combine(title, file)), file);

        Assert.Equal("title = Super Game - The Sequel\nrom = Super Game (USA).sfc\n", File.ReadAllText(Path.Combine(title, "content", "autoboot.ini")));
        Assert.Contains(">snes9xgx-wiiu.rpx<", File.ReadAllText(Path.Combine(title, "code", "cos.xml")));
        var meta = XDocument.Load(Path.Combine(title, "meta", "meta.xml")).Root!;
        var app = XDocument.Load(Path.Combine(title, "code", "app.xml")).Root!;
        Assert.Equal(meta.Element("title_id")!.Value, app.Element("title_id")!.Value);
        Assert.Equal("Snes9x GX", meta.Element("publisher_en")!.Value);
        Assert.Equal("Super Game\nThe Sequel", meta.Element("longname_en")!.Value);

        // The console refuses a title without a boot movie (error 157-1101).
        Assert.Equal([0, 0, 0, 1], File.ReadAllBytes(Path.Combine(title, "meta", "bootMovie.h264"))[..4]);
        var sound = File.ReadAllBytes(Path.Combine(title, "meta", "bootSound.btsnd"));
        Assert.Equal([0, 0, 0, 2, 0, 0, 0, 0], sound[..8]);
        Assert.True(sound.Length > 8 && sound.AsSpan(8).IndexOfAnyExcept((byte)0) < 0);
    }

    [Fact]
    public void Prepare_SameRomSameTitleId_AnotherRomAnotherId()
    {
        string Id(string title) => XDocument.Load(Path.Combine(title, "meta", "meta.xml")).Root!.Element("title_id")!.Value;
        var first = Id(Prepare(Rom("a.sfc")));
        Assert.Equal(first, Id(Prepare(Rom("a.sfc"))));
        Assert.NotEqual(first, Id(Prepare(Rom("b.sfc", 0x10000))));
    }

    [Fact]
    public void Prepare_ALineBreakInTheNames_AddsNoLineToTheAutoboot()
    {
        var title = Prepare(Rom("a\nrom = x.sfc"), "Game\r\nrom = y");
        Assert.Equal("title = Game__rom = y\nrom = a_rom = x.sfc\n", File.ReadAllText(Path.Combine(title, "content", "autoboot.ini")));
        Assert.True(File.Exists(Path.Combine(title, "content", "a_rom = x.sfc")));
    }

    [Fact]
    public void Prepare_NotARom_Throws() =>
        Assert.Throws<InvalidDataException>(() => Prepare(Rom("bad.sfc", 100)));
}
