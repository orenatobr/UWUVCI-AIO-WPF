namespace UWUVCI.Core.N64;

/// <summary>How the engine paces emulated frames (<c>[RomOption] UseTimer</c> and <c>RetraceByVsync</c>). Only Banjo-Tooie reads it.</summary>
public enum FramePacing
{
    /// <summary>Follow the game profile (none for Banjo-Tooie, the pacing the 1.5.11 console builds really ran with).</summary>
    Auto,
    /// <summary>Neither key: the engine's own default.</summary>
    None,
    /// <summary>Timer: <c>UseTimer = 1</c>, as the official Donkey Kong 64 ini. Faster in Cemu; a build that used it blue-screened a Wii U together with the forced shadow ellipse.</summary>
    Timer,
    /// <summary>The display's vertical retrace: <c>RetraceByVsync = 1</c>, the community ini. Measured very slow on a Wii U.</summary>
    Vsync,
}
