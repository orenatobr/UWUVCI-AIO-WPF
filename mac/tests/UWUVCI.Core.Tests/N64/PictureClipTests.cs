using UWUVCI.Core.Injection;
using UWUVCI.Core.N64;

namespace UWUVCI.Core.Tests.N64;

public class PictureClipTests
{
    [Fact]
    public void Clip_AGameWithoutDataLosesTheUsualOverscanOnEverySide() =>
        Assert.Equal(new PictureClip(16, 16, 16, 16), PictureClip.ForCode("NXXE"));

    [Theory]
    [InlineData("NBKP", 0, 0, 0, 55)]     // published ini, matches the bar measured in Cemu
    [InlineData("NBKE", 0, 47, 0, 55)]
    [InlineData("NBME", 11, 13, 15, 17)]  // measured on the official release
    [InlineData("CFZE", 31, 31, 23, 25)]  // the widest border any scene draws; the HUD stays inside it
    [InlineData("NKTE", 0, 0, 0, 2)]      // Nintendo's own ini
    [InlineData("NYWE", 0, 0, 0, 0)]      // fills the frame: nothing to cut
    [InlineData("NPFE", 0, 0, 0, 0)]
    [InlineData("NDOE", 22, 22, 19, 22)]  // measured in Cemu on the Mario Golf base
    [InlineData("NTME", 36, 51, 24, 29)]  // Mischief Makers draws a wide black frame of its own; 6 pixels of margin
    [InlineData("NK4E", 19, 19, 19, 19)]
    [InlineData("ND4E", 14, 16, 24, 22)]  // Castlevania: Legacy of Darkness has side borders wider than the usual cut
    [InlineData("NMXE", 0, 0, 0, 0)]
    public void Clip_AKnownGameCutsOnlyItsOwnBorder(string code, int top, int bottom, int left, int right) =>
        Assert.Equal(new PictureClip(top, bottom, left, right), PictureClip.ForCode(code));

    [Fact]
    public void Clip_MajorasMaskKeepsItsCinematicBars() =>
        // The 64 line bars of the cutscenes are the game's own letterbox: cutting them would cut the gameplay picture.
        Assert.Equal(new PictureClip(0, 0, 5, 0), PictureClip.ForCode("NZSP"));

    [Fact]
    public void Clip_BanjoTooieKeepsItsOwnBorders()
    {
        Assert.Equal(new PictureClip(0, 24, 0, 33), PictureClip.ForCode("NB7E"));
        Assert.Equal(new PictureClip(0, 0, 0, 33), PictureClip.ForCode("NB7P"));
    }

    [Fact]
    public void ToCrop_GivesTheShareOfEachSideAndNullWhenNothingIsCut()
    {
        Assert.Equal(new FrameCrop(Right: 64f / 640f, Bottom: 24f / 480f, Left: 32f / 640f, Top: 48f / 480f),
            new PictureClip(48, 24, 32, 64).ToCrop());
        Assert.Null(default(PictureClip).ToCrop());
    }
}
