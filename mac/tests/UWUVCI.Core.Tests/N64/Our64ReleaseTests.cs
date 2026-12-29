using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using UWUVCI.Core.N64;

namespace UWUVCI.Core.Tests.N64;

public sealed class Our64ReleaseTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("uwuvci-release-");

    public void Dispose() => _root.Delete(true);

    private sealed class Web(Dictionary<string, byte[]> files) : HttpMessageHandler
    {
        public int Requests { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Requests++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(files[request.RequestUri!.Segments[^1]]),
            });
        }
    }

    private static Dictionary<string, byte[]> Files()
    {
        using var zip = new MemoryStream();
        using (var archive = new ZipArchive(zip, ZipArchiveMode.Create, leaveOpen: true))
            foreach (var name in new[] { "games/A.keys", "games/sub/B.keys", "../C.keys", "other.txt" })
                using (var entry = archive.CreateEntry(name).Open())
                    entry.WriteByte(7);
        return new() { ["GLideN64.custom.ini"] = "ini"u8.ToArray(), ["shaders.zip"] = zip.ToArray() };
    }

    private static (string, string)[] Hashes(Dictionary<string, byte[]> files) =>
        [.. files.Select(f => (f.Key, Convert.ToHexStringLower(SHA256.HashData(f.Value))))];

    private string Dest => Path.Combine(_root.FullName, "our64");

    [Fact]
    public async Task Fetch_KeepsTheIniAndTheGameShaders_AndDownloadsOnce()
    {
        var files = Files();
        var web = new Web(files);
        using var http = new HttpClient(web);

        Assert.Equal(Dest, await Our64Release.FetchAsync(Dest, http, Hashes(files), default));
        await Our64Release.FetchAsync(Dest, http, Hashes(files), default);

        Assert.Equal(2, web.Requests);
        Assert.Equal(["GLideN64.custom.ini", "games/A.keys"],
            Directory.GetFiles(Dest, "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(Dest, f)).Order(StringComparer.Ordinal));
        Assert.Single(_root.GetDirectories());
    }

    [Fact]
    public async Task Fetch_RefusesAFileThatIsNotOfTheRelease_AndLeavesNothing()
    {
        var files = Files();
        var hashes = Hashes(files);
        files["shaders.zip"] = [1, 2, 3];
        using var http = new HttpClient(new Web(files));

        await Assert.ThrowsAsync<InvalidDataException>(() => Our64Release.FetchAsync(Dest, http, hashes, default));

        Assert.Empty(_root.GetFileSystemInfos());
    }
}
