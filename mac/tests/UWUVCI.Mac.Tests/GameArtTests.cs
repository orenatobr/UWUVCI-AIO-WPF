using System.Net;
using SkiaSharp;
using UWUVCI.Mac.Services;

namespace UWUVCI.Mac.Tests;

public class GameArtTests
{
    public GameArtTests() => GameArt.RetryDelay = TimeSpan.Zero;

    private const string Community = "UWUVCI-PRIME/UWUVCI-IMAGES/master/";
    private const string Libretro = "libretro-thumbnails/Nintendo_-_Nintendo_64/master/";

    private sealed class Web : HttpMessageHandler
    {
        public Dictionary<string, byte[]> Files { get; } = [];
        public List<string> Asked { get; } = [];
        /// <summary>Addresses containing this fail as if the server could not be reached.</summary>
        public string? Down { get; init; }
        /// <summary>The first calls fail as a slow server does (a time out), then it answers.</summary>
        public int FailFirst { get; set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var path = Uri.UnescapeDataString(request.RequestUri!.AbsolutePath.TrimStart('/'));
            Asked.Add(path);
            if (FailFirst > 0) { FailFirst--; throw new TaskCanceledException("timed out"); }
            if (Down is not null && path.Contains(Down)) throw new HttpRequestException("offline");
            return Task.FromResult(Files.TryGetValue(path, out var bytes)
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) }
                : new HttpResponseMessage(HttpStatusCode.NotFound));
        }
    }

    private static byte[] Picture(int width, int height)
    {
        using var bitmap = new SKBitmap(width, height);
        bitmap.Erase(SKColors.Red);
        return bitmap.Encode(SKEncodedImageFormat.Png, 100).ToArray();
    }

    private static (int, int) Size(string? path)
    {
        using var bitmap = SKBitmap.Decode(path);
        return (bitmap.Width, bitmap.Height);
    }

    private static ArtRequest Stadium(string code = "NP3P") =>
        new(code, "Pokemon Stadium 2", ["Pokemon Stadium 2 (Europe)"], "Europe");

    private static void AddLibretro(Web web, string name = "Pokemon Stadium 2 (Europe)")
    {
        web.Files[Libretro + "Named_Boxarts/" + name + ".png"] = Picture(500, 366);
        web.Files[Libretro + "Named_Titles/" + name + ".png"] = Picture(320, 240);
        web.Files[Libretro + "Named_Logos/" + name + ".png"] = Picture(400, 300);
    }

    private static Task<GameArtFiles> Fetch(Web web, TempDir dir, ArtRequest request) =>
        GameArt.FetchAsync(new HttpClient(web), dir.Path, request, CancellationToken.None);

    [Fact]
    public async Task ASlowServer_IsTriedAgain_InsteadOfDrawingAPlaceholder()
    {
        using var dir = new TempDir();
        var web = new Web { FailFirst = 2 };
        AddLibretro(web);
        var art = await Fetch(web, dir, Stadium());
        Assert.Contains("libretro", art.Note);
        Assert.DoesNotContain(Path.Combine(dir.Path, "drawn"), art.TvBoot);
    }

    [Fact]
    public async Task TheVirtualConsoleTemplate_FramesTheTvScreenAndTheIcon()
    {
        using var dir = new TempDir();
        var web = new Web();
        AddLibretro(web);
        var art = await Fetch(web, dir, Stadium() with { Players = 2 });
        using var tv = SKBitmap.Decode(art.TvBoot);
        using var template = SKBitmap.Decode(typeof(GameArt).Assembly.GetManifestResourceStream("vc-tv-n64.png"));
        // The corner, the "Virtual Console" mark and the NINTENDO 64 logo of the template stay as they are; the picture box does not.
        Assert.Equal(template.GetPixel(10, 10), tv.GetPixel(10, 10));
        Assert.Equal(template.GetPixel(100, 130), tv.GetPixel(100, 130));
        Assert.NotEqual(template.GetPixel(330, 400), tv.GetPixel(330, 400));
        Assert.Equal(SKColors.Red, tv.GetPixel(330, 400));        // the (all red) test picture fills the box
        using var icon = SKBitmap.Decode(art.Icon);
        using var frame = SKBitmap.Decode(typeof(GameArt).Assembly.GetManifestResourceStream("vc-icon-frame.png"));
        Assert.Equal(frame.GetPixel(64, 120), icon.GetPixel(64, 120));   // the Virtual Console strip
        Assert.Equal(frame.GetPixel(64, 3), icon.GetPixel(64, 3));        // the top band
        Assert.Equal(SKColors.Red, icon.GetPixel(64, 55));
    }

    [Fact]
    public async Task WithNoArtAtAll_TheDrawnCardIsInsideTheTemplateToo()
    {
        using var dir = new TempDir();
        var art = await Fetch(new Web(), dir, Stadium());
        using var tv = SKBitmap.Decode(art.TvBoot);
        using var template = SKBitmap.Decode(typeof(GameArt).Assembly.GetManifestResourceStream("vc-tv-n64.png"));
        Assert.Equal(template.GetPixel(100, 130), tv.GetPixel(100, 130));
        Assert.Equal((1280, 720), (tv.Width, tv.Height));
        Assert.Equal((128, 128), Size(art.Icon));
    }

    [Fact]
    public async Task Community_IconAndTvScreen_AreUsedAsTheyAre_AndCached()
    {
        using var dir = new TempDir();
        var web = new Web();
        web.Files[Community + "n64/NKTE/iconTex.png"] = Picture(128, 128);
        web.Files[Community + "n64/NKTE/bootTvTex.png"] = Picture(1280, 720);
        var request = new ArtRequest("NKTE", "Mario Kart 64", ["Mario Kart 64 (U) [!]"], "USA");
        var art = await Fetch(web, dir, request);
        Assert.EndsWith(Path.Combine("NKTE", "iconTex.png"), art.Icon);
        Assert.EndsWith(Path.Combine("NKTE", "bootTvTex.png"), art.TvBoot);
        Assert.Equal((170, 42), Size(art.Logo));

        var offline = await Fetch(new Web { Down = "" }, dir, request);
        Assert.Equal((art.Icon, art.TvBoot), (offline.Icon, offline.TvBoot));
    }

    [Fact]
    public async Task Community_MissingRegion_FallsBackToAnother()
    {
        using var dir = new TempDir();
        var web = new Web();
        web.Files[Community + "n64/NKTE/iconTex.png"] = Picture(128, 128);
        var art = await Fetch(web, dir, new ArtRequest("NKTP", "Mario Kart 64", ["Mario Kart 64"], "Europe"));
        Assert.EndsWith(Path.Combine("NKTE", "iconTex.png"), art.Icon);
    }

    [Theory]
    [InlineData("NB7E")]
    [InlineData("NB7P")]
    public async Task Community_BanjoTooieUsPictures_WhichLackTheFrame_AreSkipped(string code)
    {
        using var dir = new TempDir();
        var web = new Web();
        web.Files[Community + "n64/NB7E/iconTex.png"] = Picture(128, 128);
        web.Files[Community + "n64/NB7E/bootTvTex.png"] = Picture(1280, 720);
        await Fetch(web, dir, new ArtRequest(code, "Banjo-Tooie", ["Banjo-Tooie"], "USA"));
        Assert.DoesNotContain(web.Asked, a => a.Contains("/NB7E/"));
    }

    [Fact]
    public async Task GameWithoutCommunityArt_GetsLibretro_ComposedToSize()
    {
        using var dir = new TempDir();
        var web = new Web();
        AddLibretro(web);
        var art = await Fetch(web, dir, Stadium());
        Assert.Equal((128, 128), Size(art.Icon));
        Assert.Equal((1280, 720), Size(art.TvBoot));
        Assert.Equal((170, 42), Size(art.Logo));
        Assert.Contains("libretro", art.Note);
        Assert.DoesNotContain("drawn", art.Note);
    }

    [Fact]
    public async Task Libretro_SymlinkEntry_IsFollowedByItsName()
    {
        using var dir = new TempDir();
        var web = new Web();
        AddLibretro(web, "Pokemon Stadium 2 (USA)");
        foreach (var folder in new[] { "Named_Boxarts/", "Named_Titles/", "Named_Logos/" })
            web.Files[Libretro + folder + "Pokemon Stadium 2 (Europe).png"] = "Pokemon Stadium 2 (USA).png"u8.ToArray();
        var art = await Fetch(web, dir, Stadium());
        Assert.DoesNotContain("drawn", art.Note);
    }

    [Theory]
    [InlineData("../secret.png")]
    [InlineData("a/b.png")]
    [InlineData(".hidden.png")]
    public async Task Libretro_SymlinkOutsideItsFolder_IsNotFollowed(string target)
    {
        using var dir = new TempDir();
        var web = new Web();
        web.Files[Libretro + "Named_Boxarts/Pokemon Stadium 2 (Europe).png"] = System.Text.Encoding.UTF8.GetBytes(target);
        await Fetch(web, dir, Stadium());
        Assert.DoesNotContain(web.Asked, a => a.Contains("secret") || a.Contains("b.png") || a.Contains("hidden"));
    }

    [Fact]
    public async Task NothingAnywhere_DrawsEveryImageFromTheName()
    {
        using var dir = new TempDir();
        var art = await Fetch(new Web(), dir, new ArtRequest("NXXE", "My|Homebrew", ["zzz"], "USA"));
        Assert.Equal((128, 128), Size(art.Icon));
        Assert.Equal((1280, 720), Size(art.TvBoot));
        Assert.Equal((170, 42), Size(art.Logo));
        Assert.Contains("drawn", art.Note);
    }

    [Theory]
    [InlineData("UWUVCI-IMAGES")]
    [InlineData("libretro")]
    public async Task OneSourceDown_DoesNotBlockTheOther(string down)
    {
        using var dir = new TempDir();
        var web = new Web { Down = down };
        AddLibretro(web);
        web.Files[Community + "n64/NP3P/iconTex.png"] = Picture(128, 128);
        var art = await Fetch(web, dir, Stadium());
        var expected = down == "libretro" ? "NP3P" : "libretro";
        Assert.Contains(expected, art.Icon);
        Assert.NotNull(art.TvBoot);
        Assert.NotNull(art.Logo);
    }

    [Theory]
    [InlineData("../x")]
    [InlineData("NB7")]
    [InlineData("nb7e")]
    [InlineData("N/7E")]
    [InlineData("\0\0\0\0")]
    public async Task UnsafeCode_NeverReachesTheCommunityAddress(string code)
    {
        using var dir = new TempDir();
        var web = new Web();
        await Fetch(web, dir, new ArtRequest(code, "X", ["zzz"], "USA"));
        Assert.Empty(web.Asked);
    }

    [Theory]
    [InlineData("Pokemon Stadium 2 (Europe)", "Europe", "Pokemon Stadium 2 (Europe)")]
    [InlineData("Legend of Zelda, The - Majora's Mask (Europe) (En,Fr,De,Es) (Rev 1)", "Europe", "Legend of Zelda, The - Majora's Mask (Europe)")]
    [InlineData("Banjo-Tooie (E) (M4) [!]", "Europe", "Banjo-Tooie (Europe)")]
    [InlineData("Banjo-Tooie (U) [!]", "USA", "Banjo-Tooie (USA)")]
    public void Libretro_Find_MatchesTheTitleAndPrefersTheRegion(string name, string region, string expected) =>
        Assert.StartsWith(expected, LibretroArt.Find([name], region, 'b'));

    [Fact]
    public void Libretro_Aliases_AllPointAtAnEntry()
    {
        Assert.All(LibretroArt.Aliases, a =>
        {
            Assert.NotNull(LibretroArt.Find([a.Database], "USA", 'b'));
            Assert.NotNull(LibretroArt.Find([a.Libretro], "USA", 'b'));
        });
    }

    [Fact]
    public void Libretro_Find_TriesTheNextName_AndGivesUpOnUnknownGames()
    {
        Assert.StartsWith("Banjo-Tooie", LibretroArt.Find(["bt", "Banjo-Tooie (U) [!]"], "USA", 'b'));
        Assert.Null(LibretroArt.Find(["My Homebrew"], "USA", 'b'));
    }

    [Theory]
    [InlineData("Banjo-Tooie (U) [!]", "Banjo-Tooie")]
    [InlineData("Legend of Zelda, The - Majora's Mask (U) [!]", "The Legend of Zelda|Majora's Mask")]
    [InlineData("Legend of Zelda, The - Ocarina of Time - Master Quest (U) (GC) [!]", "The Legend of Zelda|Ocarina of Time - Master Quest")]
    [InlineData("New Tetris, The (U) [!]", "The New Tetris")]
    [InlineData("Bug's Life, A (U) [!]", "A Bug's Life")]
    [InlineData("Mario Kart 64 (USA) (Rev 1)", "Mario Kart 64")]
    [InlineData("my_hack|v2", "my hack v2")]
    [InlineData("(U) [!]", "")]
    public void MenuName_IsTheGameNameWithoutDumpTags(string raw, string expected) =>
        Assert.Equal(expected, GameArt.MenuName(raw));
}
