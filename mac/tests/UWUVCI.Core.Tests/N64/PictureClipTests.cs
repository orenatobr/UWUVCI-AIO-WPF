using UWUVCI.Core.N64;

namespace UWUVCI.Core.Tests.N64;

public class PictureClipTests
{
    private static RomHeader Header(string code, string title = "GAME") => new(1, 2, title, code);

    [Fact]
    public void Clip_AGameWithoutDataLosesTheUsualOverscanOnEverySide() =>
        Assert.Equal(new PictureClip(16, 16, 16, 16), N64Profiles.Clip(null, Header("NXXE")));

    [Theory]
    [InlineData("NBKP", 0, 0, 0, 55)]     // published ini, matches the bar measured in Cemu
    [InlineData("NBKE", 0, 47, 0, 55)]
    [InlineData("NBME", 11, 13, 15, 17)]  // measured on the official release
    [InlineData("CFZE", 15, 17, 23, 23)]
    [InlineData("NKTE", 0, 0, 0, 2)]      // Nintendo's own ini
    [InlineData("NYWE", 0, 0, 0, 0)]      // fills the frame: nothing to cut
    public void Clip_AKnownGameCutsOnlyItsOwnBorder(string code, int top, int bottom, int left, int right) =>
        Assert.Equal(new PictureClip(top, bottom, left, right), N64Profiles.Clip(null, Header(code)));

    [Fact]
    public void Clip_MajorasMaskKeepsItsCinematicBars() =>
        // The 64 line bars of the cutscenes are the game's own letterbox: cutting them would cut the gameplay picture.
        Assert.Equal(new PictureClip(0, 0, 5, 0), N64Profiles.Clip(null, Header("NZSP")));

    [Fact]
    public void Clip_BanjoTooieKeepsItsOwnTreatment()
    {
        Assert.Equal(default, N64Profiles.Clip(null, Header("NB7E", "Banjo-Tooie (U)")));   // cropped in the frame layout
        Assert.Equal(new PictureClip(0, 0, 0, 33), N64Profiles.Clip(null, Header("NB7P", "Banjo-Tooie (E)")));
    }

    [Fact]
    public void ScaledTo_FollowsTheCanvasBecauseTheEngineClipsInCanvasPixels()
    {
        var clip = new PictureClip(16, 16, 16, 55);
        Assert.Equal(clip, clip.ScaledTo(N64Profiles.StandardCanvas));
        Assert.Equal(new PictureClip(22, 22, 22, 74), clip.ScaledTo((864, 648)));
    }
}
