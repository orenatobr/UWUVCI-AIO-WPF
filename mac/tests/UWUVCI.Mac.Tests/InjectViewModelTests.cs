using UWUVCI.Mac.ViewModels;

namespace UWUVCI.Mac.Tests;

public class InjectViewModelTests
{
    [Fact]
    public void NewViewModel_CannotInject()
    {
        using var f = new Fixture();
        Assert.False(f.Vm.CanInject);
        Assert.False(f.Vm.InjectCommand.CanExecute(null));
        Assert.Equal(InjectPhase.Editing, f.Vm.Phase);
    }

    [Fact]
    public void SetRom_KnownGame_FillsDetectionCard()
    {
        using var f = new Fixture();
        f.Vm.SetRom(f.Dir.File("bt.z64", TestData.BanjoTooie()));
        Assert.True(f.Vm.IsRomValid);
        Assert.Null(f.Vm.RomError);
        Assert.Contains("Banjo-Tooie", f.Vm.RomName);
        Assert.Equal("United States", f.Vm.RomRegion);
        Assert.NotEqual("Not known", f.Vm.RomPlayers);
    }

    [Fact]
    public void SetRom_UnknownGame_SaysSo()
    {
        using var f = new Fixture();
        f.Vm.SetRom(f.Dir.File("x.z64", TestData.Rom(1, 2, "HOMEBREW")));
        Assert.True(f.Vm.IsRomValid);
        Assert.Equal("HOMEBREW", f.Vm.RomName);
        Assert.False(f.Vm.RomInDatabase);
        Assert.Contains("not measured", f.Vm.RomPicture);
    }

    [Fact]
    public void SetRom_Invalid_ClearsDetectionAndShowsError()
    {
        using var f = new Fixture();
        f.Vm.SetRom(f.Dir.File("ok.z64", TestData.BanjoTooie()));
        f.Vm.SetRom(f.Dir.File("bad.z64", new byte[64]));
        Assert.False(f.Vm.IsRomValid);
        Assert.NotNull(f.Vm.RomError);
        Assert.Equal("", f.Vm.RomPicture);
    }

    [Fact]
    public void SetRom_ShowsTheMeasuredPicture()
    {
        using var f = new Fixture();
        f.Vm.SetRom(f.Dir.File("mk.z64", TestData.Rom(0x3E5055B6, 0x2E92DA52, "MARIOKART64", "NKTE")));
        Assert.Equal("4:3 at 480p, with the black margins the game keeps during play trimmed", f.Vm.RomPicture);
    }

    // The Virtual Console compatibility list blocked these; Our64 runs them.
    [Theory]
    [InlineData("NFUE")]
    [InlineData("NT2E")]
    public void SetRom_AcceptsAGameTheVirtualConsoleCouldNotRun(string code)
    {
        using var f = new Fixture();
        f.Vm.SetRom(f.Dir.File("Conker's Bad Fur Day (USA).z64", TestData.Rom(1, 2, "X", code)));
        Assert.True(f.Vm.IsRomValid);
        Assert.Null(f.Vm.RomError);
    }

    [Theory]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData("Banjo|Tooie", true)]
    [InlineData("A|B|C", false)]
    [InlineData("Line\nBreak", false)]
    public void GameName_Validation(string name, bool ok)
    {
        using var f = new Fixture();
        f.Vm.GameName = name;
        Assert.Equal(ok, f.Vm.IsDetailsValid);
    }

    [Fact]
    public void GameName_TooLong_IsRejected()
    {
        using var f = new Fixture();
        f.Vm.GameName = new string('a', 101);
        Assert.NotNull(f.Vm.GameNameError);
    }

    [Fact]
    public void ImageSlot_ValidInvalidAndClear()
    {
        using var f = new Fixture();
        f.Vm.GameName = "x";
        f.Vm.Icon.Set(f.Dir.File("i.png", TestData.Png()));
        Assert.True(f.Vm.Icon.HasImage);
        Assert.True(f.Vm.IsDetailsValid);
        f.Vm.Logo.Set(f.Dir.File("l.png", [1, 2, 3, 4, 5, 6, 7, 8]));
        Assert.NotNull(f.Vm.Logo.Error);
        Assert.False(f.Vm.IsDetailsValid);
        f.Vm.Logo.Clear();
        Assert.True(f.Vm.IsDetailsValid);
        f.Vm.Icon.ClearCommand.Execute(null);
        Assert.False(f.Vm.Icon.HasImage);
    }

    [Fact]
    public void SetOutput_RejectsRelativePath()
    {
        using var f = new Fixture();
        f.Vm.SetOutput("relative/path");
        Assert.False(f.Vm.IsOutputValid);
        Assert.NotNull(f.Vm.OutputError);
    }

    [Fact]
    public void Output_DefaultsFromSettings()
    {
        using var f = new Fixture();
        Assert.Equal(f.Settings.OutputDir, f.Vm.OutputDir);
        Assert.True(f.Vm.IsOutputValid);
    }

    [Fact]
    public void CanInject_RequiresEverything()
    {
        using var f = new Fixture();
        f.MakeValid();
        Assert.True(f.Vm.CanInject);
        Assert.True(f.Vm.InjectCommand.CanExecute(null));

        f.Vm.GameName = "";
        Assert.False(f.Vm.CanInject);
        f.Vm.GameName = "Ok";
        Assert.True(f.Vm.CanInject);

        f.Vm.SetRom(null);
        Assert.False(f.Vm.CanInject);
        f.Vm.SetRom(f.Dir.File("game.z64", TestData.BanjoTooie()));

        f.Vm.SetOutput("nope");
        Assert.False(f.Vm.CanInject);
        f.Vm.SetOutput(Path.Combine(f.Dir.Path, "out"));
        Assert.True(f.Vm.CanInject);

        f.Settings.CommonKey = "bad";
        Assert.False(f.Vm.CanInject);
        Assert.False(f.Vm.HasCommonKey);
    }

    [Fact]
    public async Task Inject_SendsRequestAndFinishes()
    {
        using var f = new Fixture();
        f.MakeValid();
        f.Vm.Icon.Set(f.Dir.File("i.png", TestData.Png()));

        await f.Vm.InjectCommand.ExecuteAsync(null);

        var r = f.Service.Request!;
        Assert.Equal(UWUVCI.Core.Injection.GameConsole.N64, r.Console);
        Assert.Equal("Banjo|Tooie", r.GameName);
        Assert.NotNull(r.IconPath);
        Assert.Null(r.LogoPath);
        Assert.Equal(TestData.ValidKey, f.Service.CommonKeyUsed);
        Assert.Equal(InjectPhase.Done, f.Vm.Phase);
        Assert.EndsWith("[WUP][N64] Result", f.Vm.ResultPath);
        Assert.Equal(100, f.Vm.Percent);
        Assert.Equal("Done", f.Vm.ProgressMessage);
    }

    [Fact]
    public async Task Inject_Failure_ReturnsToEditingWithoutKeyInMessage()
    {
        using var f = new Fixture();
        f.MakeValid();
        f.Service.Fail = new InvalidDataException("Not an N64 ROM.");
        await f.Vm.InjectCommand.ExecuteAsync(null);
        Assert.Equal(InjectPhase.Editing, f.Vm.Phase);
        Assert.Contains("Not an N64 ROM", f.Vm.ErrorMessage);
        Assert.DoesNotContain(TestData.ValidKey, f.Vm.ErrorMessage);
    }

    [Fact]
    public async Task Inject_UnexpectedFailure_ShowsGenericMessage()
    {
        using var f = new Fixture();
        f.MakeValid();
        f.Service.Fail = new InvalidOperationException("boom " + TestData.ValidKey);
        await f.Vm.InjectCommand.ExecuteAsync(null);
        Assert.DoesNotContain(TestData.ValidKey, f.Vm.ErrorMessage);
        Assert.Equal(InjectPhase.Editing, f.Vm.Phase);
    }

    [Fact]
    public async Task Cancel_StopsRunningInject()
    {
        using var f = new Fixture();
        f.MakeValid();
        f.Service.Gate = new TaskCompletionSource();
        var run = f.Vm.InjectCommand.ExecuteAsync(null);
        Assert.Equal(InjectPhase.Running, f.Vm.Phase);
        Assert.Equal(40, f.Vm.Percent);
        Assert.Equal("Halfway", f.Vm.ProgressMessage);
        f.Vm.CancelCommand.Execute(null);
        await run;
        Assert.Equal(InjectPhase.Editing, f.Vm.Phase);
        Assert.Equal("Cancelled.", f.Vm.ErrorMessage);
    }

    [Fact]
    public async Task Reset_ClearsJobButKeepsOutput()
    {
        using var f = new Fixture();
        f.MakeValid();
        await f.Vm.InjectCommand.ExecuteAsync(null);
        f.Vm.Reset();
        Assert.Equal(InjectPhase.Editing, f.Vm.Phase);
        Assert.False(f.Vm.IsRomValid);
        Assert.Equal("", f.Vm.GameName);
        Assert.True(f.Vm.IsOutputValid);
        Assert.Null(f.Vm.ResultPath);
    }
}
