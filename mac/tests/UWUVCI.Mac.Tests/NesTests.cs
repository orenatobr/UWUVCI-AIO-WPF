using System.Net;
using UWUVCI.Core.Injection;
using UWUVCI.Mac.Services;
using UWUVCI.Mac.ViewModels;

namespace UWUVCI.Mac.Tests;

public sealed class NesTests
{
    private static string Rom(Fixture f, string name = "Super Game (Europe).nes") =>
        f.Dir.File(name, [.. "NES\u001a"u8, .. new byte[12 + 0x4000]]);

    private static MainViewModel Nes(Fixture f)
    {
        var vm = new MainViewModel(f.Settings, f.Vm) { RevealAction = _ => { } };
        vm.SelectConsoleCommand.Execute(vm.Consoles.Single(c => c.Console == GameConsole.Nes));
        return vm;
    }

    [Fact]
    public async Task NesJob_WalksTheFourSteps_AndInjects()
    {
        using var f = new Fixture();
        var vm = Nes(f);
        vm.NextCommand.Execute(null);
        f.Vm.SetRom(Rom(f));
        vm.NextCommand.Execute(null);
        Assert.Equal(WizardStep.Details, vm.Step);
        Assert.Equal("Super Game", f.Vm.GameName);
        vm.NextCommand.Execute(null);
        Assert.Equal(WizardStep.Output, vm.Step);

        f.Vm.SetOutput(Path.Combine(f.Dir.Path, "out"));
        await f.Vm.InjectCommand.ExecuteAsync(null);
        Assert.Equal(GameConsole.Nes, f.Service.Request!.Console);
    }

    [Fact]
    public void SetRom_ReadsTheRegionFromTheName_AndTrimsTopAndBottom()
    {
        using var f = new Fixture();
        Nes(f);
        f.Vm.SetRom(Rom(f));
        Assert.True(f.Vm.IsRomValid);
        Assert.False(f.Vm.RomInDatabase);
        Assert.Equal("Europe", f.Vm.RomRegion);
        Assert.Equal("4:3, without the top and bottom lines a TV did not show, nor the black ones the game draws", f.Vm.RomPicture);
        Assert.Equal(GameConsole.Nes, Assert.Single(f.Service.ArtRequests).Console);
    }

    [Fact]
    public void SetRom_RefusesAnotherConsolesRomAndOneWithoutAHeader()
    {
        using var f = new Fixture();
        Nes(f);
        f.Vm.SetRom(f.Dir.File("bt.z64", TestData.BanjoTooie()));
        Assert.Contains(".nes", f.Vm.RomError);
        f.Vm.SetRom(f.Dir.File("raw.nes", new byte[0x8000]));
        Assert.Equal("This is not a NES ROM.", f.Vm.RomError);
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
    public async Task Art_OfANesGame_ComesFromItsOwnRepository_AndIsDrawnWhenThatHasNone()
    {
        using var dir = new TempDir();
        var handler = new Recorder();
        using var http = new HttpClient(handler);
        var art = await GameArt.FetchAsync(http, dir.Path,
            new ArtRequest("", "Super Mario Bros.", ["Super Mario Bros. (World)"], "USA", 2, GameConsole.Nes), CancellationToken.None);
        Assert.NotEmpty(handler.Urls);
        Assert.All(handler.Urls, u => Assert.Contains("Nintendo_-_Nintendo_Entertainment_System/master/Named_", u));
        // The icon asks for the title screen first.
        Assert.Contains("Named_Titles/", handler.Urls[0]);
        Assert.True(File.Exists(art.Icon) && File.Exists(art.TvBoot) && File.Exists(art.Logo));
    }
}
