using UWUVCI.Core.N64;

namespace UWUVCI.Core.Tests.N64;

public class N64ProfilesTests
{
    private static VcIniOptions ProfileFor(uint c1, uint c2, bool? pak = null)
    {
        var g = N64GameDatabase.Find(c1, c2) ?? throw new InvalidOperationException("not in db");
        return N64Profiles.For(g, new RomHeader(c1, c2, "T", "NXXE"), pak);
    }

    [Fact]
    public void SaveOverride_Sram_ReplacesTheProfileAndDropsTheSize()
    {
        var g = N64GameDatabase.Find(0x30C7AC50, 0x7704072D)!;   // Conker: EEPROM 16K by default
        var o = N64Profiles.For(g, new RomHeader(0x30C7AC50, 0x7704072D, "T", "NCKE"), null, BackupType.Sram);
        Assert.Equal(BackupType.Sram, o.BackupType);
        Assert.Null(o.BackupSize);
        Assert.True(o.RetraceByVsync);   // the rest of the profile is kept
    }

    [Fact]
    public void SaveOverride_Eeprom_OnAFlashGame_GetsASize()
    {
        var g = N64GameDatabase.Find(0x8A6009B6, 0x94ACE150)!;   // Jet Force Gemini: Flash by default
        var o = N64Profiles.For(g, new RomHeader(0x8A6009B6, 0x94ACE150, "T", "NJFE"), null, BackupType.Eeprom);
        Assert.Equal(BackupType.Eeprom, o.BackupType);
        Assert.Equal("512", o.BackupSize);
    }

    [Fact]
    public void BanjoTooie_UsesTheSixteenKilobitEeprom_StartedBlank()
    {
        var g = N64GameDatabase.Find(0xC2E9AA9A, 0x475D70AA)!;
        var o = N64Profiles.For(g, new RomHeader(0xC2E9AA9A, 0x475D70AA, "T", "NB7E"), null);
        Assert.Equal(BackupType.Eeprom, o.BackupType);
        Assert.Equal("2048", o.BackupSize);
        Assert.Equal(255, o.EepromInitValue);   // zeros read as a damaged save and the first scene never advances
    }

    [Fact]
    public void SaveOverride_Sram_OnBanjoTooie_DropsTheSize()
    {
        var g = N64GameDatabase.Find(0xC2E9AA9A, 0x475D70AA)!;
        var o = N64Profiles.For(g, new RomHeader(0xC2E9AA9A, 0x475D70AA, "T", "NB7E"), null, BackupType.Sram);
        Assert.Equal(BackupType.Sram, o.BackupType);
        Assert.Null(o.BackupSize);
    }

    [Fact]
    public void NoSaveOverride_FollowsTheProfile()
    {
        var g = N64GameDatabase.Find(0x30C7AC50, 0x7704072D)!;
        var o = N64Profiles.For(g, new RomHeader(0x30C7AC50, 0x7704072D, "T", "NCKE"), null, null);
        Assert.Equal(BackupType.Eeprom, o.BackupType);
    }

    private static readonly RomHeader BanjoUsHeader = new(0xC2E9AA9A, 0x475D70AA, "T", "NB7E");

    [Fact]
    public void Canvas_IsTheEngineSizeByDefaultEvenForBanjoTooieUs()
    {
        var g = N64GameDatabase.Find(0xC2E9AA9A, 0x475D70AA)!;
        Assert.Null(N64Profiles.Canvas(g, BanjoUsHeader, null));   // 864 x 648 loses the shadows and stretches the pause background
    }

    [Fact]
    public void Canvas_IsSharperByDefault() =>
        Assert.Equal((864, 648), N64Profiles.Canvas(null, new RomHeader(1, 2, "GAME", "NXXE"), null));

    [Theory]
    [InlineData("CZLE")]   // Ocarina of Time: the pause background is the drawn picture
    [InlineData("NZSP")]   // Majora's Mask, the same
    [InlineData("NPFE")]   // Pokemon Snap reads its photos back
    [InlineData("NDOE")]   // Donkey Kong 64
    [InlineData("NYSE")]   // Yoshi's Story: Nintendo's own ini lowers the canvas
    public void Canvas_StaysAtTheEngineSizeForGamesThatReadThePictureBack(string code) =>
        Assert.Null(N64Profiles.Canvas(null, new RomHeader(1, 2, "GAME", code), null));

    [Fact]
    public void Canvas_AnExplicitSizeIsKept()
    {
        var g = N64GameDatabase.Find(0xC2E9AA9A, 0x475D70AA)!;
        Assert.Equal((864, 648), N64Profiles.Canvas(g, BanjoUsHeader, N64Profiles.SharpCanvas));
        Assert.Null(N64Profiles.Canvas(g, BanjoUsHeader, N64Profiles.StandardCanvas));
    }

    [Fact]
    public void ShadowAlways_IsOptInEvenWithTheSharperCanvas()
    {
        Assert.False(N64Profiles.DrawsShadowAlways(false, false));   // the default: the code path has run only in Cemu
        Assert.True(N64Profiles.DrawsShadowAlways(true, false));
        Assert.False(N64Profiles.DrawsShadowAlways(false, true));
    }

    [Fact]
    public void ShadowAlways_AskingAndForbiddingTogetherIsAnError() =>
        Assert.Throws<ArgumentException>(() => N64Profiles.DrawsShadowAlways(true, true));

    [Fact]
    public void BanjoTooie_RunsWithNeitherTimerNorRetraceByDefault()
    {
        var g = N64GameDatabase.Find(0xC2E9AA9A, 0x475D70AA)!;
        var o = N64Profiles.For(g, new RomHeader(0xC2E9AA9A, 0x475D70AA, "T", "NB7E"), null);
        Assert.False(o.UseTimer);
        Assert.False(o.RetraceByVsync);   // the pacing the 1.5.11 console builds really ran with
        Assert.True(o.TrueBoot);
    }

    [Theory]
    [InlineData(FramePacing.None, false, false)]
    [InlineData(FramePacing.Timer, true, false)]
    [InlineData(FramePacing.Vsync, false, true)]
    public void BanjoTooie_FollowsAnExplicitPacing(FramePacing pacing, bool timer, bool vsync)
    {
        var g = N64GameDatabase.Find(0xC2E9AA9A, 0x475D70AA)!;
        var o = N64Profiles.For(g, new RomHeader(0xC2E9AA9A, 0x475D70AA, "T", "NB7E"), null, null, pacing);
        Assert.Equal(timer, o.UseTimer);
        Assert.Equal(vsync, o.RetraceByVsync);
    }

    [Fact]
    public void PacingOverride_LeavesOtherGamesAlone()
    {
        var g = N64GameDatabase.Find(0x30C7AC50, 0x7704072D)!;   // Conker
        var plain = N64Profiles.For(g, new RomHeader(0x30C7AC50, 0x7704072D, "T", "NCKE"), null);
        var forced = N64Profiles.For(g, new RomHeader(0x30C7AC50, 0x7704072D, "T", "NCKE"), null, null, FramePacing.Timer);
        Assert.Equal(plain, forced);
    }

    [Fact]
    public void BanjoTooieEu_ClipsTheRightEdgeSoThePictureFillsTheFrame()
    {
        var header = new RomHeader(1, 2, "Banjo-Tooie (E)", "NB7P");
        Assert.Equal(new PictureClip(0, 0, 0, 33), PictureClip.ForCode(header.GameCode));   // the right 5% of the EU picture is black; 55 also cut real content
        Assert.Contains("StickModify = 2", N64Profiles.For(null, header, null).ExtraSections);
        Assert.Equal(33f / 640f, PictureClip.ForCode(header.GameCode).ToCrop()!.Value.Right, 5);
    }

    [Fact]
    public void BanjoTooieUs_CropsTheFrameInTheLayoutNotInTheIni()
    {
        var header = new RomHeader(1, 2, "Banjo-Tooie (U)", "NB7E");
        // The engine honors only the first key of [Render] (measured in Cemu: ClipRight first drops ClipBottom and the reverse),
        // so the two 5% bars of the US picture are cropped in the layout instead.
        Assert.DoesNotContain("[Render]", N64Profiles.For(null, header, null).ExtraSections);
        var crop = PictureClip.ForCode(header.GameCode).ToCrop();
        Assert.NotNull(crop);
        Assert.Equal(33f / 640f, crop!.Value.Right, 5);
        Assert.Equal(24f / 480f, crop.Value.Bottom, 5);
    }

    [Fact]
    public void BanjoTooieEu_CropsOnlyTheRightBarInTheLayout()
    {
        var header = new RomHeader(1, 2, "Banjo-Tooie (E)", "NB7P");
        var crop = PictureClip.ForCode(header.GameCode).ToCrop()!.Value;
        Assert.Equal((33f / 640f, 0f, 0f, 0f), (crop.Right, crop.Bottom, crop.Left, crop.Top));   // the EU picture is cut at the bottom, not short of it
        Assert.DoesNotContain("[Render]", N64Profiles.For(null, header, null).ExtraSections);
    }

    [Fact]
    public void Conker_UsesEepromTimerVsync_PakOffByDefault()
    {
        var o = ProfileFor(0x30C7AC50, 0x7704072D);
        Assert.Equal(BackupType.Eeprom, o.BackupType);
        Assert.Equal("2048", o.BackupSize);
        Assert.True(o.RetraceByVsync);
        Assert.True(o.UseTimer);
        Assert.False(o.ExpansionPak);
        Assert.Equal("US", o.Region);
    }

    [Fact]
    public void JetForceGemini_UsesFlashWithoutBackupSize()
    {
        var o = ProfileFor(0x8A6009B6, 0x94ACE150);
        Assert.Equal(BackupType.Flash, o.BackupType);
        Assert.Null(o.BackupSize);
        Assert.True(o.UseTimer);
        Assert.False(o.ExpansionPak);
    }

    [Fact]
    public void GoldenEyeUs_Eeprom4K_NoJpHack_NoPak()
    {
        var o = ProfileFor(0xDCBC50D1, 0x09FD1AA3);
        Assert.Equal("512", o.BackupSize);
        Assert.True(o.UseTimer);
        Assert.Null(o.ExtraSections);
        Assert.False(o.ExpansionPak);
    }

    [Fact]
    public void GoldenEyeJp_GetsVersionSpecificHack()
    {
        var o = ProfileFor(0xA24F4CF1, 0xA82327BA);
        Assert.Contains("0x7f0d0eeC", o.ExtraSections);
        Assert.Equal("JP", o.Region);
    }

    [Fact]
    public void Turok2_SavesOnControllerPak_NotRumble()
    {
        var o = ProfileFor(0x49088A11, 0x6494957E);
        Assert.True(o.MemPack);
        Assert.False(o.Rumble);
        Assert.False(o.ExpansionPak);
    }

    [Fact]
    public void TurokDinosaurHunter_NoPak_ControllerPak()
    {
        var o = ProfileFor(0x2F70F10D, 0x5C4187FF);
        Assert.True(o.MemPack);
        Assert.False(o.ExpansionPak);
    }

    [Fact]
    public void PakOverride_Wins_BothWays()
    {
        Assert.False(ProfileFor(0x30C7AC50, 0x7704072D, pak: false).ExpansionPak);
        Assert.True(ProfileFor(0x30C7AC50, 0x7704072D, pak: true).ExpansionPak);
    }

    [Fact]
    public void UnknownRom_FallsBackToHeaderAndSafeDefaults()
    {
        var o = N64Profiles.For(null, new RomHeader(1, 2, "MY HOMEBREW", "NHBE"), null);
        Assert.Equal("MY HOMEBREW", o.GameName);
        Assert.Equal("US", o.Region);
        Assert.Equal(BackupType.Auto, o.BackupType);
        Assert.False(o.ExpansionPak);
    }
}
