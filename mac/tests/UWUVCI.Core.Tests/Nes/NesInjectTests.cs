using System.Xml.Linq;
using UWUVCI.Core.Injection;
using UWUVCI.Core.Nes;

namespace UWUVCI.Core.Tests.Nes;

public sealed class NesInjectTests : IDisposable
{
    private readonly DirectoryInfo _dir = Directory.CreateTempSubdirectory("uwuvci-nes-");

    public void Dispose() => _dir.Delete(true);

    private static byte[] Image(int program = 0x4000, byte flags = 0) => [.. "NES\u001a"u8, 1, 0, flags, .. new byte[9 + program]];

    private string Rom(string name, byte[]? image = null)
    {
        var path = Path.Combine(_dir.FullName, name);
        File.WriteAllBytes(path, image ?? Image());
        return path;
    }

    private string Prepare(string rom, string name = "Super Game") =>
        WupInjector.Prepare(new InjectRequest(GameConsole.Nes, rom, name), Path.Combine(_dir.FullName, "work"));

    [Fact]
    public void Hash_LeavesTheHeaderOut_AndRefusesWhatIsNotAnINesRom()
    {
        Assert.Equal(NesRom.Hash(Image()), NesRom.Hash(Image(flags: 2)));
        Assert.Throws<InvalidDataException>(() => NesRom.Hash(new byte[0x4010]));
        Assert.Throws<InvalidDataException>(() => NesRom.Hash(Image(program: 0x3FFF)));
        Assert.Throws<InvalidDataException>(() => NesRom.Hash([]));
    }

    [Theory]
    [InlineData(NesOverscan.None, "0")]
    [InlineData(NesOverscan.Vertical, "1")]
    [InlineData(NesOverscan.Both, "3")]
    public void Settings_Are4By3_WithTheGamesBorders(NesOverscan overscan, string value)
    {
        var doc = XDocument.Parse(FceuxSettings.Build(new NesGame(1, overscan)));
        string Value(string key) => doc.Descendants("setting").Single(s => (string?)s.Attribute("name") == key).Attribute("value")!.Value;
        Assert.Equal("1", Value("videoAspectRatioCorrection"));
        Assert.Equal(value, Value("hideOverscan"));
        Assert.Equal("1", Value("videoZoomHor"));
        Assert.Equal("1", Value("videoAutoCrop")); // black lines beyond the fixed cut, measured while it plays
        Assert.Equal("2", Value("controller"));
        Assert.Equal("1", Value("spriteLimit"));
    }

    [Theory]
    [InlineData("btnmapping_pad_wupc")]
    [InlineData("btnmapping_pad_wiidrc")]
    [InlineData("btnmapping_pad_classic")]
    [InlineData("btnmapping_pad_gcpad")]
    public void Settings_MapAToAAndBToB_WithNoTurbo(string pad)
    {
        var buttons = XDocument.Parse(FceuxSettings.Build(new NesGame(1, NesOverscan.None))).Descendants("controller")
            .Single(c => (string?)c.Attribute("name") == pad).Elements("button")
            .Select(b => $"{(string?)b.Attribute("number")}={(string?)b.Attribute("assignment")}");
        // NES B, NES A, turbo B, turbo A; the emulator's A is 1 and its B is 2.
        Assert.Equal(["0=2", "1=1", "2=0", "3=0"], buttons);
    }

    [Fact]
    public void Settings_FourPlayers_GetFourPads() =>
        Assert.Contains("name=\"controller\" value=\"3\"", FceuxSettings.Build(new NesGame(4, NesOverscan.Vertical)));

    [Fact]
    public void Games_HoldsTheMeasuredOnes() => Assert.NotEmpty(NesGames.All);

    [Fact]
    public void Games_CutsTheSidesOfAMeasuredGameWithBlankColumns() => // Mega Man 3 (USA)
        Assert.Equal(new NesGame(1, NesOverscan.Both), NesGames.Find("5b85c1ff632c6ac34742ac87b9c8ddee9a13827caf1212ecfa1d11f1f9dece50"));

    [Fact]
    public void Prepare_BuildsAWholeTitle_WithoutAnyBase()
    {
        var title = Prepare(Rom("Super Game (USA).nes"), "Super Game|The Sequel");

        foreach (var file in new[] { "code/fceugx-wiiu.rpx", "code/app.xml", "code/cos.xml", "content/Super Game (USA).nes", "content/autoboot.ini",
                     "content/settings.xml", "meta/meta.xml", "meta/iconTex.tga", "meta/bootTvTex.tga", "meta/bootDrcTex.tga", "meta/bootLogoTex.tga",
                     "meta/bootMovie.h264", "meta/bootSound.btsnd" })
            Assert.True(File.Exists(Path.Combine(title, file)), file);

        Assert.Equal("title = Super Game - The Sequel\nrom = Super Game (USA).nes\n", File.ReadAllText(Path.Combine(title, "content", "autoboot.ini")));
        Assert.Contains(">fceugx-wiiu.rpx<", File.ReadAllText(Path.Combine(title, "code", "cos.xml")));
        var meta = XDocument.Load(Path.Combine(title, "meta", "meta.xml")).Root!;
        Assert.Equal("FCE Ultra GX", meta.Element("publisher_en")!.Value);
        Assert.Equal("Super Game\nThe Sequel", meta.Element("longname_en")!.Value);
    }

    [Fact]
    public void OutputFolder_KeepsTheTwoLinesOfTheNameApart() =>
        Assert.EndsWith("[WUP][NES] Zelda II - The Adventure of Link",
            WupInjector.UniqueOutput(_dir.FullName, GameConsole.Nes, "Zelda II|The Adventure of Link"));

    [Fact]
    public void Prepare_NotARom_Throws() =>
        Assert.Throws<InvalidDataException>(() => Prepare(Rom("bad.nes", new byte[100])));
}
