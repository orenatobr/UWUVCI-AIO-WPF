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
        Assert.Equal("On (8 MB)", f.Vm.RomExpansionPak);
        Assert.Equal("Rumble Pak", f.Vm.RomControllers);
        Assert.Contains("EEPROM", f.Vm.RomSave);
        Assert.Contains("[RomOption]", f.Vm.IniPreview);
        Assert.Equal("United States", f.Vm.RomRegion);
    }

    [Fact]
    public void SetRom_UnknownGame_SaysSo()
    {
        using var f = new Fixture();
        f.Vm.SetRom(f.Dir.File("x.z64", TestData.Rom(1, 2, "HOMEBREW")));
        Assert.True(f.Vm.IsRomValid);
        Assert.Equal("HOMEBREW", f.Vm.RomName);
        Assert.False(f.Vm.RomInDatabase);
    }

    [Fact]
    public void SetRom_Invalid_ClearsDetectionAndShowsError()
    {
        using var f = new Fixture();
        f.Vm.SetRom(f.Dir.File("ok.z64", TestData.BanjoTooie()));
        f.Vm.SetRom(f.Dir.File("bad.z64", new byte[64]));
        Assert.False(f.Vm.IsRomValid);
        Assert.NotNull(f.Vm.RomError);
        Assert.Equal("", f.Vm.IniPreview);
    }

    [Theory]
    [InlineData(0x3E5055B6u, 0x2E92DA52u, "NKTE", "Controller Pak", "On (8 MB)")]        // Mario Kart 64
    [InlineData(0xEC58EABFu, 0xAD7C7169u, "NDOE", "Rumble Pak", "On (8 MB)")]            // Donkey Kong 64
    [InlineData(0xB30ED978u, 0x3003C9F9u, "CFZE", "Rumble Pak", "Off: this game runs with 4 MB")] // F-Zero X
    [InlineData(0x62269B3Du, 0xFE11B1E8u, "NGRE", "Controller Pak, where this game saves (one accessory at a time, so no Rumble)", "On (8 MB)")]
    [InlineData(0x7F43E701u, 0x536328D1u, "NGRP", "Rumble Pak (one accessory at a time, so no Controller Pak)", "On (8 MB)")]
    public void SetRom_ShowsTheAccessoryAndExpansionPakChosen(uint crc1, uint crc2, string code, string accessory, string pak)
    {
        using var f = new Fixture();
        f.Vm.SetRom(f.Dir.File("g.z64", TestData.Rom(crc1, crc2, "G", code)));
        Assert.Equal(accessory, f.Vm.RomControllers);
        Assert.Equal(pak, f.Vm.RomExpansionPak);
    }

    [Fact]
    public void SetBase_ValidatesFolder()
    {
        using var f = new Fixture();
        f.Vm.SetBase(f.Dir.Path);
        Assert.False(f.Vm.IsBaseValid);
        Assert.NotNull(f.Vm.BaseError);
        f.Vm.SetBase(f.Dir.Base());
        Assert.True(f.Vm.IsBaseValid);
        Assert.Null(f.Vm.BaseError);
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

        f.Vm.SetBase(f.Dir.Path);
        Assert.False(f.Vm.CanInject);
        f.Vm.SetBase(f.Dir.Base());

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

    [Theory]
    [InlineData(ResolutionChoice.Auto, null)]        // the game decides
    [InlineData(ResolutionChoice.Original, 640)]
    [InlineData(ResolutionChoice.Sharp, 864)]
    public async Task Inject_ResolutionFollowsTheGameUnlessChosen(ResolutionChoice choice, int? width)
    {
        using var f = new Fixture();
        f.MakeValid();
        f.Vm.ResolutionChoice = choice;
        await f.Vm.InjectCommand.ExecuteAsync(null);
        Assert.Equal(width, f.Service.Request!.N64.Canvas?.Width);
    }

    [Fact]
    public async Task Inject_UsesVirtualConsole_WithTheProfileDefaults()
    {
        using var f = new Fixture();
        f.MakeValid();
        await f.Vm.InjectCommand.ExecuteAsync(null);
        var n64 = f.Service.Request!.N64;
        Assert.Null(n64.CustomIniPath);
        Assert.Null(n64.SaveType);
        Assert.Equal(UWUVCI.Core.N64.FramePacing.Auto, n64.Pacing);
        Assert.Null(n64.ShadowEllipses);
        Assert.False(n64.ShadowAlways);
    }

    [Fact]
    public async Task Inject_SendsRequestAndFinishes()
    {
        using var f = new Fixture();
        f.MakeValid();
        f.Vm.WideScreen = true;
        f.Vm.DarkFilter = true;
        f.Vm.Icon.Set(f.Dir.File("i.png", TestData.Png()));

        await f.Vm.InjectCommand.ExecuteAsync(null);

        var r = f.Service.Request!;
        Assert.Equal(UWUVCI.Core.Injection.GameConsole.N64, r.Console);
        Assert.Equal("Banjo|Tooie", r.GameName);
        Assert.True(r.N64.WideScreen);
        Assert.True(r.N64.DarkFilter);
        Assert.Null(r.N64.ExpansionPak); // decided from the game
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
        f.Service.Fail = new InvalidDataException("The base has no ROM in content/rom.");
        await f.Vm.InjectCommand.ExecuteAsync(null);
        Assert.Equal(InjectPhase.Editing, f.Vm.Phase);
        Assert.Contains("no ROM", f.Vm.ErrorMessage);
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
    public async Task Reset_ClearsJobButKeepsBaseAndOutput()
    {
        using var f = new Fixture();
        f.MakeValid();
        await f.Vm.InjectCommand.ExecuteAsync(null);
        f.Vm.Reset();
        Assert.Equal(InjectPhase.Editing, f.Vm.Phase);
        Assert.False(f.Vm.IsRomValid);
        Assert.Equal("", f.Vm.GameName);
        Assert.True(f.Vm.IsBaseValid);
        Assert.True(f.Vm.IsOutputValid);
        Assert.Null(f.Vm.ResultPath);
    }

}
