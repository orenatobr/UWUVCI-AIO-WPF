using UWUVCI.Core.N64;

namespace UWUVCI.Mac.Tests;

public class CompatibilityTests
{
    private const string BaseKey = "0123456789abcdef0123456789abcdef";
    private static readonly N64Base MarioGolf = new("Mario Golf", "US", "0005000010000001", "B1775A785F09A6EBAF2DC33D6EAEB98974D9CDB8");
    private static readonly N64Base Paper = new("Paper Mario", "EU", "0005000010000002", "1C7313922EA106D22DBE3C9C3E4E880C1DE83501");

    private static Fixture NewFixture() => new(TestData.ValidKey, [MarioGolf, Paper]);

    // Unknown checksums, so the game is recognised by the file name.
    private static string Rom(Fixture f, string name) => f.Dir.File(name + ".z64", TestData.Rom(1, 2, "X", "NXXP"));

    [Fact]
    public void BrokenGame_IsBlockedWithAReason()
    {
        using var f = NewFixture();
        f.Vm.SetRom(Rom(f, "Conker's Bad Fur Day (Europe)"));
        Assert.True(f.Vm.HasRom);
        Assert.False(f.Vm.IsRomValid);
        Assert.False(f.Vm.CanInject);
        Assert.Contains("not supported yet", f.Vm.RomError);
    }

    [Fact]
    public void WorkingGame_GetsItsDocumentedBase()
    {
        using var f = NewFixture();
        var dir = f.Dir.Base(Path.Combine("bases", MarioGolf.FolderName));
        f.Vm.SetRom(Rom(f, "F-Zero X (USA)"));
        Assert.True(f.Vm.IsRomValid);
        Assert.Same(MarioGolf, f.Vm.SelectedBase);
        Assert.Equal(Path.GetFullPath(dir), f.Vm.BaseDir);
        Assert.Contains("Recommended base: Mario Golf (US)", f.Vm.CompatSummary);
    }

    [Fact]
    public void UnlistedGame_IsAllowedAndSaysSo()
    {
        using var f = NewFixture();
        f.Vm.SetRom(Rom(f, "My Homebrew"));
        Assert.True(f.Vm.IsRomValid);
        Assert.Null(f.Vm.SelectedBase);
        Assert.Contains("Not in the UWUVCI compatibility list", f.Vm.CompatSummary);
    }

    [Fact]
    public void DocumentedBaseWithoutAKey_IsChosenAndDownloadsWhenTheKeyIsTyped()
    {
        using var f = NewFixture();
        f.Service.OnDownload = dest => { foreach (var d in new[] { "code", "content", "meta" }) Directory.CreateDirectory(Path.Combine(dest, d)); };
        f.Vm.SetRom(Rom(f, "F-Zero X (USA)"));
        // Nothing on disk and no saved key: the base is still the one picked, and it asks for its key.
        Assert.Same(MarioGolf, f.Vm.SelectedBase);
        Assert.True(f.Vm.ShowKeyField);
        Assert.Contains("title key", f.Vm.CompatSummary);
        Assert.Equal(0, f.Service.DownloadCount);

        f.Vm.BaseKeyInput = BaseKey;
        Assert.Equal(1, f.Service.DownloadCount);
        Assert.True(f.Vm.IsBaseValid);
        Assert.Equal(BaseKey, f.Store.Current.TitleKeys[MarioGolf.TitleId]);   // kept: the next ROM needs nothing typed
    }

    [Fact]
    public void DocumentedBaseNotOffered_IsNamed()
    {
        using var f = new Fixture(TestData.ValidKey, [Paper]);
        f.Vm.SetRom(Rom(f, "F-Zero X (USA)"));
        Assert.Null(f.Vm.SelectedBase);
        Assert.Contains("Mario Golf (US)", f.Vm.CompatSummary);
        Assert.Contains("decrypted base folder", f.Vm.CompatSummary);
    }

    [Fact]
    public void AFolderTheUserChose_IsNotReplaced()
    {
        using var f = NewFixture();
        f.Dir.Base(Path.Combine("bases", MarioGolf.FolderName));
        var own = f.Dir.Base("own");
        f.Vm.SetBase(own);
        f.Vm.SetRom(Rom(f, "F-Zero X (USA)"));
        Assert.Equal(Path.GetFullPath(own), f.Vm.BaseDir);
    }

    [Fact]
    public void WorkingGame_WithASavedKey_DownloadsTheBase()
    {
        using var f = NewFixture();
        f.Settings.SaveTitleKey(MarioGolf.TitleId, BaseKey);
        f.Vm.SetRom(Rom(f, "F-Zero X (USA)"));
        Assert.Equal(MarioGolf.TitleId.ToUpperInvariant(), f.Service.Download!.Value.Id);
    }
}
