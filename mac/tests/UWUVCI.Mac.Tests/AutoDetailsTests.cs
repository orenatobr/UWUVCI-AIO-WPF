using UWUVCI.Mac.Services;

namespace UWUVCI.Mac.Tests;

public class AutoDetailsTests
{
    private static string Banjo(Fixture f) => f.Dir.File("banjo.z64", TestData.BanjoTooie());

    private static string Other(Fixture f) => f.Dir.File("My Homebrew (U).z64", TestData.Rom(1, 2, "X", "NXXE"));

    private static GameArtFiles Art(Fixture f, string folder) => new(
        f.Dir.File(Path.Combine(folder, "iconTex.png"), TestData.Png()),
        f.Dir.File(Path.Combine(folder, "bootTvTex.png"), TestData.Png()),
        f.Dir.File(Path.Combine(folder, "bootLogoTex.png"), TestData.Png()),
        "Artwork from UWUVCI-IMAGES.");

    [Fact]
    public void ChoosingARom_FillsNameAndEveryImage()
    {
        using var f = new Fixture();
        f.Service.Art["NB7E"] = Task.FromResult(Art(f, "banjo"));
        f.Vm.SetRom(Banjo(f));
        Assert.Equal("Banjo-Tooie", f.Vm.GameName);
        Assert.True(f.Vm.Icon.HasImage);
        Assert.True(f.Vm.TvBoot.HasImage);
        Assert.Equal(f.Vm.TvBoot.Path, f.Vm.DrcBoot.Path);
        Assert.True(f.Vm.Logo.HasImage);
        Assert.Contains("UWUVCI-IMAGES", f.Vm.ArtStatus);
        Assert.Equal("Banjo-Tooie", f.Service.ArtRequests.Single().MenuName);
        Assert.Contains("banjo", f.Service.ArtRequests.Single().Names);
    }

    [Fact]
    public void TheCommunityIni_IsInThePreview_AndGoesToTheInject()
    {
        using var f = new Fixture();
        f.Service.Inis["NB7E"] = "[RomOption]\r\nUseTimer = 1\r\n";
        f.Vm.SetRom(Banjo(f));
        Assert.Contains("UseTimer = 1", f.Vm.IniPreview);
        Assert.Contains("BackupType", f.Vm.IniPreview);          // what the profile adds is still there
        Assert.Equal(f.Service.Inis["NB7E"], f.Vm.BuildRequest().N64!.CommunityIni);
    }

    [Fact]
    public void AGameWithoutACommunityIni_KeepsTheProfileAlone()
    {
        using var f = new Fixture();
        f.Vm.SetRom(Banjo(f));
        Assert.DoesNotContain("UseTimer", f.Vm.IniPreview);
        Assert.Null(f.Vm.BuildRequest().N64!.CommunityIni);
    }

    [Fact]
    public void AnIniThatArrivesLate_ForAPreviousRom_IsDropped()
    {
        using var f = new Fixture();
        f.Service.Inis["NB7E"] = "[RomOption]\r\nUseTimer = 1\r\n";
        f.Vm.SetRom(Banjo(f));
        f.Vm.SetRom(Other(f));
        Assert.DoesNotContain("UseTimer", f.Vm.IniPreview);
    }

    [Fact]
    public void WhatTheUserChose_IsKept()
    {
        using var f = new Fixture();
        var mine = f.Dir.File("mine.png", TestData.Png());
        f.Vm.GameName = "Mine";
        f.Vm.Icon.Set(mine);
        f.Service.Art["NB7E"] = Task.FromResult(Art(f, "banjo"));
        f.Vm.SetRom(Banjo(f));
        Assert.Equal("Mine", f.Vm.GameName);
        Assert.EndsWith("mine.png", f.Vm.Icon.Path);
        Assert.True(f.Vm.TvBoot.HasImage);
    }

    [Fact]
    public void AnOwnTvImage_IsAlsoTheGamePadImage()
    {
        using var f = new Fixture();
        f.Service.Art["NB7E"] = Task.FromResult(Art(f, "banjo"));
        f.Vm.SetRom(Banjo(f));
        f.Vm.TvBoot.Set(f.Dir.File("mine.png", TestData.Png()));
        // Empty means the injector copies the TV image.
        Assert.False(f.Vm.DrcBoot.HasImage);
    }

    [Fact]
    public void AnotherRom_ReplacesWhatWasFilledIn()
    {
        using var f = new Fixture();
        f.Service.Art["NB7E"] = Task.FromResult(Art(f, "banjo"));
        f.Vm.SetRom(Banjo(f));
        f.Vm.SetRom(Other(f));
        Assert.Equal("My Homebrew", f.Vm.GameName);
        Assert.All(f.Vm.ImageSlots, slot => Assert.False(slot.HasImage));
        Assert.Contains("No artwork", f.Vm.ArtStatus);
    }

    [Fact]
    public void ABlockedRom_DoesNotKeepThePreviousName()
    {
        using var f = new Fixture();
        f.Vm.SetRom(Banjo(f));
        f.Vm.SetRom(f.Dir.File("Conker's Bad Fur Day (Europe).z64", TestData.Rom(1, 2, "X", "NFUP")));
        Assert.False(f.Vm.IsRomValid);
        Assert.Equal("", f.Vm.GameName);
    }

    [Fact]
    public void ArtThatArrivesLate_ForAPreviousRom_IsDropped()
    {
        using var f = new Fixture();
        var slow = new TaskCompletionSource<GameArtFiles>();
        f.Service.Art["NB7E"] = slow.Task;
        f.Vm.SetRom(Banjo(f));
        Assert.Contains("Looking", f.Vm.ArtStatus);
        f.Vm.SetRom(Other(f));
        slow.SetResult(Art(f, "banjo"));
        Assert.False(f.Vm.Icon.HasImage);
        Assert.Equal("My Homebrew", f.Vm.GameName);
    }

    [Fact]
    public void AFailedFetch_LeavesThePageUsable()
    {
        using var f = new Fixture();
        f.Service.Art["NB7E"] = Task.FromException<GameArtFiles>(new InvalidOperationException("boom"));
        f.Vm.SetRom(Banjo(f));
        Assert.Equal("Banjo-Tooie", f.Vm.GameName);
        Assert.True(f.Vm.IsDetailsValid);
        Assert.Contains("No artwork", f.Vm.ArtStatus);
    }
}
