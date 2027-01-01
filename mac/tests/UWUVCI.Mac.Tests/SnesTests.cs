using System.Net;
using UWUVCI.Core.Injection;
using UWUVCI.Mac.Services;
using UWUVCI.Mac.ViewModels;

namespace UWUVCI.Mac.Tests;

public sealed class SnesTests
{
    private static string Rom(Fixture f, string name = "Super Game (Europe).sfc") => f.Dir.File(name, new byte[0x8000]);

    private static MainViewModel Snes(Fixture f)
    {
        var vm = new MainViewModel(f.Settings, f.Vm) { RevealAction = _ => { } };
        vm.SelectConsoleCommand.Execute(vm.Consoles.Single(c => c.Console == GameConsole.Snes));
        return vm;
    }

    [Fact]
    public async Task SnesJob_WalksTheFourSteps_AndInjects()
    {
        using var f = new Fixture();
        var vm = Snes(f);
        vm.NextCommand.Execute(null);
        f.Vm.SetRom(Rom(f));
        vm.NextCommand.Execute(null);
        Assert.Equal(WizardStep.Details, vm.Step);
        Assert.Equal("Super Game", f.Vm.GameName);
        vm.NextCommand.Execute(null);
        Assert.Equal(WizardStep.Output, vm.Step);
        vm.BackCommand.Execute(null);
        Assert.Equal(WizardStep.Details, vm.Step);

        f.Vm.SetOutput(Path.Combine(f.Dir.Path, "out"));
        await f.Vm.InjectCommand.ExecuteAsync(null);
        Assert.Equal(GameConsole.Snes, f.Service.Request!.Console);
    }

    [Fact]
    public void SetRom_ReadsTheRegionFromTheName_AndShowsNothingOfN64()
    {
        using var f = new Fixture();
        Snes(f);
        f.Vm.SetRom(Rom(f));
        Assert.True(f.Vm.IsRomValid);
        Assert.False(f.Vm.RomInDatabase);
        Assert.Equal("Europe", f.Vm.RomRegion);
        Assert.Equal("4:3, without the black lines the game draws, measured while it plays", f.Vm.RomPicture);
        var request = Assert.Single(f.Service.ArtRequests);
        Assert.Equal(GameConsole.Snes, request.Console);
        Assert.Equal("Europe", request.Region);
    }

    [Fact]
    public void SetRom_RefusesAnN64RomAndATruncatedOne()
    {
        using var f = new Fixture();
        Snes(f);
        f.Vm.SetRom(f.Dir.File("bt.z64", TestData.BanjoTooie()));
        Assert.Contains(".sfc", f.Vm.RomError);
        f.Vm.SetRom(f.Dir.File("cut.sfc", new byte[100]));
        Assert.Equal("This is not a SNES ROM.", f.Vm.RomError);
        Assert.False(f.Vm.IsRomValid);
    }

    [Fact]
    public void ChangingTheConsole_ForgetsTheRom()
    {
        using var f = new Fixture();
        var vm = Snes(f);
        f.Vm.SetRom(Rom(f));
        vm.SelectConsoleCommand.Execute(vm.Consoles.Single(c => c.Console == GameConsole.N64));
        Assert.False(f.Vm.IsRomValid);
        Assert.Equal("", f.Vm.GameName);
    }

    [Fact]
    public void As4By3_StretchesAScreen_AndRefusesAHugeOne()
    {
        Assert.NotNull(ArtComposer.As4By3(ArtComposer.Placeholder("x", 256, 224)));
        Assert.Null(ArtComposer.As4By3(ArtComposer.Placeholder("x", 9000, 16)));
        Assert.Null(ArtComposer.As4By3([1, 2, 3]));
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
    public async Task Art_OfASnesGame_ComesFromItsOwnRepository_AndIsDrawnWhenThatHasNone()
    {
        using var dir = new TempDir();
        var handler = new Recorder();
        using var http = new HttpClient(handler);
        var art = await GameArt.FetchAsync(http, dir.Path,
            new ArtRequest("", "Super Mario World", ["Super Mario World (USA)"], "USA", 2, GameConsole.Snes), CancellationToken.None);
        Assert.NotEmpty(handler.Urls);
        Assert.All(handler.Urls, u => Assert.Contains("Super_Nintendo_Entertainment_System/master/Named_", u));
        Assert.Contains(handler.Urls, u => u.EndsWith("Named_Boxarts/Super Mario World (USA).png", StringComparison.Ordinal));
        Assert.True(File.Exists(art.Icon) && File.Exists(art.TvBoot) && File.Exists(art.Logo));
    }
}
