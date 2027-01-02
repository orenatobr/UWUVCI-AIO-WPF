using System.Net;
using UWUVCI.Core.Injection;
using UWUVCI.Mac.Services;
using UWUVCI.Mac.ViewModels;

namespace UWUVCI.Mac.Tests;

public sealed class GenesisTests
{
    internal static byte[] Image() => [.. new byte[0x100], .. "SEGA MEGA DRIVE "u8, .. new byte[0x300]];

    private static MainViewModel Genesis(Fixture f)
    {
        var vm = new MainViewModel(f.Settings, f.Vm) { RevealAction = _ => { } };
        vm.SelectConsoleCommand.Execute(vm.Consoles.Single(c => c.Console == GameConsole.Genesis));
        return vm;
    }

    [Fact]
    public async Task GenesisJob_WalksTheFourSteps_AndInjects()
    {
        using var f = new Fixture();
        var vm = Genesis(f);
        vm.NextCommand.Execute(null);
        Assert.Equal("Choose a Genesis ROM to continue.", vm.NextHint);
        f.Vm.SetRom(f.Dir.File("Super Game (Europe).md", Image()));
        Assert.Equal("Europe", f.Vm.RomRegion);
        Assert.Equal("4:3, sharp pixels, without the black margins the game draws, measured while it plays", f.Vm.RomPicture);
        Assert.Equal(GameConsole.Genesis, Assert.Single(f.Service.ArtRequests).Console);
        vm.NextCommand.Execute(null);
        Assert.Equal("Super Game", f.Vm.GameName);
        vm.NextCommand.Execute(null);
        Assert.Equal(WizardStep.Output, vm.Step);

        f.Vm.SetOutput(Path.Combine(f.Dir.Path, "out"));
        await f.Vm.InjectCommand.ExecuteAsync(null);
        Assert.Equal(GameConsole.Genesis, f.Service.Request!.Console);
    }

    [Fact]
    public void SetRom_RefusesAFileWithoutACartridgeHeader()
    {
        using var f = new Fixture();
        Genesis(f);
        f.Vm.SetRom(f.Dir.File("raw.bin", new byte[0x8000]));
        Assert.Contains("not a Genesis", f.Vm.RomError);
        Assert.False(f.Vm.IsRomValid);
    }

    private sealed class Recorder : HttpMessageHandler
    {
        public List<string> Urls { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Urls.Add(Uri.UnescapeDataString(request.RequestUri!.AbsoluteUri));
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
        }
    }

    [Fact]
    public async Task Art_OfAGenesisGame_ComesFromItsOwnRepository_AndIsFramed()
    {
        using var dir = new TempDir();
        var handler = new Recorder();
        using var http = new HttpClient(handler);
        var art = await GameArt.FetchAsync(http, dir.Path,
            new ArtRequest("", "Golden Axe", ["Golden Axe (World)"], "USA", 2, GameConsole.Genesis), CancellationToken.None);
        Assert.NotEmpty(handler.Urls);
        Assert.All(handler.Urls, u => Assert.Contains("Sega_-_Mega_Drive_-_Genesis/master/Named_", u));
        Assert.Contains("Named_Titles/", handler.Urls[0]);
        Assert.True(File.Exists(art.Icon) && File.Exists(art.TvBoot) && File.Exists(art.Logo));
    }
}
