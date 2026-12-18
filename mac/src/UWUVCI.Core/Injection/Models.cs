namespace UWUVCI.Core.Injection;

/// <summary>Consoles the injector knows about. Wii and GameCube are left to TeconMoon's injector on purpose.</summary>
public enum GameConsole
{
    /// <summary>Nintendo Entertainment System.</summary>
    Nes,
    /// <summary>Super Nintendo.</summary>
    Snes,
    /// <summary>Nintendo 64.</summary>
    N64,
    /// <summary>Game Boy Advance.</summary>
    Gba,
    /// <summary>Nintendo DS.</summary>
    Nds,
    /// <summary>TurboGrafx-16 / PC Engine.</summary>
    Tg16,
    /// <summary>MSX.</summary>
    Msx,
}

/// <summary>User choices for an N64 inject.</summary>
public sealed record N64Options
{
    /// <summary>Path to a hand written ini that replaces the automatic profile.</summary>
    public string? CustomIniPath { get; init; }
    /// <summary>
    /// The community's ini for this game (UWUVCI-IMAGES, n64/&lt;code&gt;/game.ini), which UWUVCI itself starts from and which the
    /// compatibility list calls the "config ini provided". It is the base of the ini for a verified dump; what it does not set is filled in
    /// from the game profile. Without it, or for any other ROM, the profile alone is written.
    /// </summary>
    public string? CommunityIni { get; init; }
    /// <summary>Force the Expansion Pak on (true), off (false) or follow the game profile (null).</summary>
    public bool? ExpansionPak { get; init; }
    /// <summary>Force the save hardware (the Cemu freeze of EEPROM titles can be avoided with SRAM or Flash), null follows the game profile.</summary>
    public UWUVCI.Core.N64.BackupType? SaveType { get; init; }
    /// <summary>Stretch the game picture to 16:9 in the frame layout.</summary>
    public bool WideScreen { get; init; }
    /// <summary>Remove the darkening overlay of the VC frame.</summary>
    public bool DarkFilter { get; init; }
    /// <summary>
    /// Banjo-Tooie (US): draw character shadows as translucent ellipses when the strip's texture arrives empty (see
    /// <see cref="VcEnginePatches.ShadowEllipses"/>); strips that arrive with data are drawn as the engine does. Null (the default)
    /// applies it to Banjo-Tooie US when the base engine takes it, true requires it (an engine that cannot is an error), false turns it off.
    /// </summary>
    public bool? ShadowEllipses { get; init; }

    /// <summary>Banjo-Tooie frame pacing (see <see cref="UWUVCI.Core.N64.FramePacing"/>); other games ignore it. Auto follows the profile.</summary>
    public UWUVCI.Core.N64.FramePacing Pacing { get; init; }

    /// <summary>Keeps the engine patch that samples both texture tiles (default true). False is for speed tests only: the texture mask glitch comes back.</summary>
    public bool SampleBothTextures { get; init; } = true;
    /// <summary>
    /// Internal render size of the engine ([Render] CanvasWidth and CanvasHeight). Null lets the game decide: 864 x 648, or the
    /// engine's own 640 x 480 for a game that reads the drawn picture back (see <see cref="UWUVCI.Core.N64.PictureClip.ReadsPictureBack"/>),
    /// because at any other size the console gets that read-back wrong. The largest the engine can allocate is 896 x 672 (MEM1,
    /// see VC_INI_KEYS.md).
    /// </summary>
    public (int Width, int Height)? Canvas { get; init; }
    /// <summary>Draw the shadow ellipse even when the strip texture has data (implies the patch). Opt in; shadows are missing at a canvas other than 640 x 480 without it.</summary>
    public bool ShadowAlways { get; init; }
    /// <summary>Never draw the shadow ellipse over a strip that has data, even with a canvas other than 640 x 480 (the engine keeps its own draw where it can).</summary>
    public bool NoShadowAlways { get; init; }
    /// <summary>Set false to write [Render] CopyColorBuffer = 0: no frame buffer read-back, which is faster but loses the shadow silhouette and the pause background.</summary>
    public bool? CopyColorBuffer { get; init; }
    /// <summary>Set false to write [Render] CopyDepthBuffer = 0 (skips copying the depth buffer back; null keeps the default).</summary>
    public bool? CopyDepthBuffer { get; init; }
    /// <summary>Extra ini keys applied last (<c>--ini Section.Key=Value</c>), for experiments such as <c>RomOption.UseTimer=1</c>; an existing key is replaced.</summary>
    public IReadOnlyList<(string Section, string Key, string Value)>? IniKeys { get; init; }
}

/// <summary>Progress notification from a running inject.</summary>
/// <param name="Percent">0 to 100.</param>
/// <param name="Message">Human readable step.</param>
public readonly record struct InjectProgress(int Percent, string Message);
