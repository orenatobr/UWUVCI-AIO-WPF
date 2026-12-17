using UWUVCI.Mac.Services;

namespace UWUVCI.Mac.Tests;

public class AutoDetailsTests
{
    private static string Banjo(Fixture f) => f.Dir.File("banjo.z64", TestData.BanjoTooie());

    private static string Other(Fixture f) => f.Dir.File("My Homebrew (U).z64", TestData.Rom(1, 2, "X", "NXXE"));

    private static GameArtFiles Art(Fixture f, string folder) => new(
        f.Dir.File(Path.Combine(folder, "iconTex.png"), TestData.Png()),
        f.Dir.File(Path.Combine(folder, "bootTvTex.png"), TestData.Png()));

    [Fact]
    public void ChoosingARom_FillsNameAndArt()
    {
        using var f = new Fixture();
        f.Service.Art["NB7E"] = Task.FromResult(Art(f, "banjo"));
        f.Vm.SetRom(Banjo(f));
        Assert.Equal("Banjo-Tooie", f.Vm.GameName);
        Assert.True(f.Vm.Icon.HasImage);
        Assert.True(f.Vm.TvBoot.HasImage);
        Assert.False(f.Vm.DrcBoot.HasImage);
        Assert.Contains("UWUVCI-IMAGES", f.Vm.ArtStatus);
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
    public void AnotherRom_ReplacesWhatWasFilledIn()
    {
        using var f = new Fixture();
        f.Service.Art["NB7E"] = Task.FromResult(Art(f, "banjo"));
        f.Vm.SetRom(Banjo(f));
        f.Vm.SetRom(Other(f));
        Assert.Equal("My Homebrew", f.Vm.GameName);
        Assert.False(f.Vm.Icon.HasImage);
        Assert.False(f.Vm.TvBoot.HasImage);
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
