using System.Xml.Linq;
using UWUVCI.Core.Injection;

namespace UWUVCI.Core.Tests.N64;

/// <summary>A folder with made up N64 ROMs and Our64 release files.</summary>
internal sealed class Our64Fixture : IDisposable
{
    public DirectoryInfo Dir { get; } = Directory.CreateTempSubdirectory("uwuvci-our64-");
    public string Release { get; }

    public Our64Fixture()
    {
        Release = Path.Combine(Dir.FullName, "release");
        Directory.CreateDirectory(Path.Combine(Release, "games"));
        File.WriteAllText(Path.Combine(Release, "GLideN64.custom.ini"), "[KEPT]\nx=1\n");
        File.WriteAllBytes(Path.Combine(Release, "games", "MARIOKART64.keys"), [1]);
        File.WriteAllBytes(Path.Combine(Release, "games", "MARIOKART64.pack"), [2]);
    }

    public static byte[] Bytes(uint crc1, uint crc2, string title, string code)
    {
        var b = new byte[0x1000];
        b[0] = 0x80; b[1] = 0x37; b[2] = 0x12; b[3] = 0x40;
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(b.AsSpan(0x10), crc1);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(b.AsSpan(0x14), crc2);
        b.AsSpan(0x20, 20).Fill((byte)' ');
        System.Text.Encoding.ASCII.GetBytes(title).CopyTo(b, 0x20);
        System.Text.Encoding.ASCII.GetBytes(code).CopyTo(b, 0x3B);
        return b;
    }

    public string Rom(string file, byte[] bytes)
    {
        var path = Path.Combine(Dir.FullName, file);
        File.WriteAllBytes(path, bytes);
        return path;
    }

    public string MarioKart(string file = "Mario Kart 64 (USA).z64") => Rom(file, Bytes(0x3E5055B6, 0x2E92DA52, "MARIOKART64", "NKTE"));

    public InjectRequest Request(string rom, string name = "Mario|Kart") => new(GameConsole.N64, rom, name) { Our64Dir = Release };

    public string Prepare(string rom) => WupInjector.Prepare(Request(rom), Path.Combine(Dir.FullName, "work" + Guid.NewGuid().ToString("N")));

    public void Dispose() => Dir.Delete(true);
}

public sealed class Our64InjectorTests : IDisposable
{
    private readonly Our64Fixture _f = new();

    public void Dispose() => _f.Dispose();

    private static string Read(string title, string file) => File.ReadAllText(Path.Combine(title, file));

    [Fact]
    public void Prepare_BuildsAWholeTitle_WithTheMeasuredSettings()
    {
        var v64 = File.ReadAllBytes(_f.MarioKart());
        for (var i = 0; i < v64.Length; i += 2) (v64[i], v64[i + 1]) = (v64[i + 1], v64[i]);
        var title = _f.Prepare(_f.Rom("Mario Kart 64 (USA).v64", v64));

        foreach (var file in new[] { "code/our64.rpx", "code/app.xml", "code/cos.xml", "meta/meta.xml", "meta/iconTex.tga",
                     "meta/bootTvTex.tga", "meta/bootDrcTex.tga", "meta/bootLogoTex.tga", "meta/bootMovie.h264", "meta/bootSound.btsnd" })
            Assert.True(File.Exists(Path.Combine(title, file)), file);

        Assert.Equal(File.ReadAllBytes(_f.MarioKart("copy.z64")), File.ReadAllBytes(Path.Combine(title, "content", "rom", "Mario Kart 64 (USA).z64")));
        Assert.Equal("NKTE-3E5055B6\nMario Kart 64 (USA).z64\n", Read(title, "content/our64-game.txt"));
        Assert.Contains("Resolution = 720p", Read(title, "content/seed/config/settings.cfg"));
        Assert.Contains("Picture = 4:3", Read(title, "content/seed/config/settings.cfg"));
        Assert.Equal(
            "[KEPT]\nx=1\n\n[MARIOKART64]\nframeBufferEmulation\\OverscanNtscLeft=4\nframeBufferEmulation\\OverscanNtscRight=3\n" +
            "frameBufferEmulation\\OverscanNtscTop=0\nframeBufferEmulation\\OverscanNtscBottom=3\n",
            Read(title, "content/seed/GLideN64.custom.ini"));
        Assert.Equal([1], File.ReadAllBytes(Path.Combine(title, "content/seed/shaders/games/MARIOKART64.keys")));
        Assert.Equal([2], File.ReadAllBytes(Path.Combine(title, "content/seed/shaders/games/MARIOKART64.pack")));
        Assert.False(File.Exists(Path.Combine(title, "content/seed/config/cheats.txt")));

        var meta = XDocument.Load(Path.Combine(title, "meta", "meta.xml")).Root!;
        Assert.Equal("Our64", meta.Element("publisher_en")!.Value);
        Assert.Contains(">our64.rpx<", Read(title, "code/cos.xml"));
    }

    [Fact]
    public void Prepare_GivesTheSameTitleIdToTheSameRomOnly()
    {
        string Id(string rom) => XDocument.Load(Path.Combine(_f.Prepare(rom), "meta", "meta.xml")).Root!.Element("title_id")!.Value;
        var other = _f.Rom("o.z64", Our64Fixture.Bytes(1, 2, "OTHER", "NXXE"));
        Assert.Equal(Id(_f.MarioKart()), Id(_f.MarioKart("another name.z64")));
        Assert.NotEqual(Id(_f.MarioKart()), Id(other));
    }

    [Fact]
    public void Prepare_AnUnmeasuredGame_GetsTheDefaults_AndALetterboxGameGetsItsCheat()
    {
        var title = _f.Prepare(_f.Rom("Zelda's.z64", Our64Fixture.Bytes(0x0A5D8F83, 0x98C5371A, "ZELDA'S GAME", "NXXE")));

        Assert.Contains("Resolution = 480p", Read(title, "content/seed/config/settings.cfg"));
        Assert.Contains("[ZELDA%27S%20GAME]\nframeBufferEmulation\\OverscanNtscLeft=4\n", Read(title, "content/seed/GLideN64.custom.ini"));
        Assert.StartsWith("No letterbox\n81161ED4 A320\n81161ED6 0001\n", Read(title, "content/seed/cheats/Zelda's.z64.txt"));
        Assert.Equal("Zelda's.z64\tNo letterbox\n", Read(title, "content/seed/config/cheats.txt"));
        Assert.False(Directory.Exists(Path.Combine(title, "content/seed/shaders")));
    }

    [Theory]
    [InlineData("NBKE")]
    [InlineData("NJFE")]
    [InlineData("NTUE")]
    public void Prepare_RunsTheListedGamesAtCounterFactor1(string code)
    {
        var title = _f.Prepare(_f.Rom(code + ".z64", Our64Fixture.Bytes(1, 2, "GAME", code)));

        Assert.Equal("1\n", Read(title, "content/seed/count-per-op"));
    }

    [Fact]
    public void Prepare_LeavesOtherGamesAtOur64sOwnCounterFactor() =>
        Assert.False(File.Exists(Path.Combine(_f.Prepare(_f.MarioKart()), "content/seed/count-per-op")));

    [Fact]
    public void Prepare_WithoutTheReleaseFiles_Throws() =>
        Assert.Throws<FileNotFoundException>(() => WupInjector.Prepare(
            _f.Request(_f.MarioKart()) with { Our64Dir = Path.Combine(_f.Dir.FullName, "nothing") }, Path.Combine(_f.Dir.FullName, "w")));
}
