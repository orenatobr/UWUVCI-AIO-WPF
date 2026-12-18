using System.Net;
using System.Text;
using UWUVCI.Mac.Services;

namespace UWUVCI.Mac.Tests;

public class GameIniTests
{
    public GameIniTests() => GameArt.RetryDelay = TimeSpan.Zero;

    private const string Address = "UWUVCI-PRIME/UWUVCI-IMAGES/master/n64/NP3E/game.ini";

    private sealed class Web : HttpMessageHandler
    {
        public Dictionary<string, byte[]> Files { get; } = [];
        public int Asked { get; private set; }
        public bool Down { get; set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Asked++;
            if (Down) throw new HttpRequestException("offline");
            return Task.FromResult(Files.TryGetValue(request.RequestUri!.AbsolutePath.TrimStart('/'), out var bytes)
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) }
                : new HttpResponseMessage(HttpStatusCode.NotFound));
        }
    }

    private static Task<string?> Fetch(Web web, TempDir dir, string code = "NP3E") =>
        GameIni.FetchAsync(new HttpClient(web), dir.Path, code, CancellationToken.None);

    [Fact]
    public async Task TheIni_IsDownloaded_ThenServedFromTheCache()
    {
        using var dir = new TempDir();
        var web = new Web();
        web.Files[Address] = Encoding.UTF8.GetBytes("[RomOption]\nUseTimer = 1\n");
        Assert.Contains("UseTimer = 1", await Fetch(web, dir));
        web.Down = true;
        Assert.Contains("UseTimer = 1", await Fetch(web, dir));
        Assert.Equal(1, web.Asked);
    }

    [Fact]
    public async Task AGameWithoutOne_GivesNull_AndSoDoesAServerThatCannotBeReached()
    {
        using var dir = new TempDir();
        var web = new Web();
        Assert.Null(await Fetch(web, dir));
        web.Down = true;
        Assert.Null(await Fetch(web, dir));
    }

    [Theory]
    [InlineData("../NP3E")]
    [InlineData("np3e")]
    [InlineData("NP3")]
    [InlineData("NP3EX")]
    public async Task ACodeThatIsNotFourCapitalLettersOrDigits_IsNeverAsked(string code)
    {
        using var dir = new TempDir();
        var web = new Web();
        Assert.Null(await Fetch(web, dir, code));
        Assert.Equal(0, web.Asked);
    }

    [Fact]
    public async Task ABinaryOrHugeFile_IsNotAnIni()
    {
        using var dir = new TempDir();
        var web = new Web();
        web.Files[Address] = [(byte)'[', 0, 1, 2];
        Assert.Null(await Fetch(web, dir));
        web.Files[Address] = new byte[300 * 1024].Select(_ => (byte)'a').ToArray();
        Assert.Null(await Fetch(web, dir));
    }
}
