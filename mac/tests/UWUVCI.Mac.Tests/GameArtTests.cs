using System.Net;
using UWUVCI.Mac.Services;

namespace UWUVCI.Mac.Tests;

public class GameArtTests
{
    private sealed class Repo(params string[] files) : HttpMessageHandler
    {
        public List<string> Asked { get; } = [];
        public bool Offline { get; init; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var path = request.RequestUri!.AbsolutePath.Split("/master/")[1];
            Asked.Add(path);
            if (Offline) throw new HttpRequestException("offline");
            return Task.FromResult(files.Contains(path)
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(TestData.Png()) }
                : new HttpResponseMessage(HttpStatusCode.NotFound));
        }
    }

    private static Task<GameArtFiles> Fetch(Repo repo, TempDir dir, string code) =>
        GameArt.FetchAsync(new HttpClient(repo), dir.Path, code, CancellationToken.None);

    [Fact]
    public async Task ExactCode_DownloadsIconAndTvScreen_AndIsCached()
    {
        using var dir = new TempDir();
        var repo = new Repo("n64/NB7E/iconTex.png", "n64/NB7E/bootTvTex.png");
        var art = await Fetch(repo, dir, "NB7E");
        Assert.True(InputGuard.CheckImage(art.Icon).IsValid);
        Assert.True(InputGuard.CheckImage(art.TvBoot).IsValid);
        Assert.StartsWith(dir.Path, art.Icon);

        var offline = new Repo { Offline = true };
        Assert.Equal(art, await Fetch(offline, dir, "NB7E"));
        Assert.Empty(offline.Asked);
    }

    [Fact]
    public async Task MissingRegion_FallsBackToAnother()
    {
        using var dir = new TempDir();
        var repo = new Repo("n64/NB7E/iconTex.png", "n64/NB7E/bootTvTex.png");
        var art = await Fetch(repo, dir, "NB7P");
        Assert.EndsWith(Path.Combine("NB7E", "iconTex.png"), art.Icon);
        Assert.Equal(["n64/NB7P/iconTex.png", "n64/NB7E/iconTex.png", "n64/NB7E/bootTvTex.png"], repo.Asked);
    }

    [Theory]
    [InlineData("../x")]
    [InlineData("NB7")]
    [InlineData("nb7e")]
    [InlineData("N/7E")]
    [InlineData("\0\0\0\0")]
    public async Task UnsafeCode_MakesNoRequest(string code)
    {
        using var dir = new TempDir();
        var repo = new Repo();
        Assert.Equal(new GameArtFiles(null, null), await Fetch(repo, dir, code));
        Assert.Empty(repo.Asked);
    }

    [Fact]
    public async Task Offline_GivesNothingAfterOneAttempt()
    {
        using var dir = new TempDir();
        var repo = new Repo { Offline = true };
        Assert.Equal(new GameArtFiles(null, null), await Fetch(repo, dir, "NB7P"));
        Assert.Single(repo.Asked);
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
