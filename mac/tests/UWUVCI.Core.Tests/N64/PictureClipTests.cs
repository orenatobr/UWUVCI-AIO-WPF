using UWUVCI.Core.N64;

namespace UWUVCI.Core.Tests.N64;

public class PictureClipTests
{
    [Fact]
    public void LetterboxPatches_AreTiedToTheExactRom()
    {
        Assert.Contains((0x80161ED4u, 0xA3200001u), PictureClip.LetterboxPatches(0x0A5D8F83, 0x98C5371A));
        Assert.Empty(PictureClip.LetterboxPatches(0x0A5D8F83, 0x00000000));
    }
}
