using UWUVCI.Core.Injection;

namespace UWUVCI.Core.N64;

/// <summary>
/// Chooses the VC ini for a ROM. Save hardware, rumble and controller pak come from the game
/// database. Title specific tuning mirrors the community inis published in UWUVCI-IMAGES
/// (Banjo-Tooie NB7E, Conker NCKE, Jet Force Gemini NJFE, GoldenEye NGEJ).
/// </summary>
public static class N64Profiles
{
    private const string BanjoInput = "[Input]\nStickModify = 2\n";

    // The PAL picture of the VC engine is drawn 5% short of the frame (a black bar on the right). The community uses
    // ClipRight = 55 for Banjo-Kazooie, but measured on Banjo-Tooie (EU) in Cemu that cuts about 3.7% of the real picture
    // and stretches the rest; the bar is 5.0% of the width, and ClipRight = 33 removes exactly the bar (the picture then
    // covers 100.1% of the frame and the whole scene is still there).
    private const string BanjoEuRender = "\n[Render]\nClipRight = 33\n";

    // The US picture has the same 5% bar on the right and another one at the bottom. The engine honors only the first key
    // of [Render] (measured in Cemu with the US ROM: ClipRight first drops ClipBottom, and the reverse), so the two bars
    // are cropped in the frame layout instead (FrameCrop). ClipBottom 24 of 480 was the smallest that closed the bar.
    private static readonly FrameCrop BanjoUsFrameCrop = new(33f / 640f, 24f / 480f);

    private const string GoldenEyeJp =
        "[BreakBlockInst]\nCount = 1\nAddress0 = 0x7f0d0eeC\nInst0 = 0x24420004\nJmpPC0= 0x7f0d0ee8\nType0 = 1\n\n" +
        "[Render]\nFogVertexAlpha = 0\n";

    /// <summary>Builds the ini options for a ROM.</summary>
    /// <param name="game">Database entry, or null for an unknown ROM.</param>
    /// <param name="header">Parsed ROM header.</param>
    /// <param name="pakOverride">Explicit Expansion Pak choice, null to follow the profile.</param>
    /// <param name="saveOverride">Explicit save hardware, null to follow the profile.</param>
    /// <param name="timerOverride">Banjo-Tooie only: true (the default) paces frames with the timer, false with the display's vertical retrace.</param>
    public static VcIniOptions For(N64Game? game, RomHeader header, bool? pakOverride, BackupType? saveOverride = null, bool? timerOverride = null)
    {
        string name = game?.Name ?? header.Title;
        var o = new VcIniOptions(CleanName(name), RegionLabel(name, header)) { BackupSize = "512" };

        if (game is not null)
        {
            o = game.Save switch
            {
                SaveKind.Eeprom4K => o with { BackupType = BackupType.Eeprom, BackupSize = "512" },
                SaveKind.Eeprom16K => o with { BackupType = BackupType.Eeprom, BackupSize = "2048" },
                SaveKind.Sram => o with { BackupType = BackupType.Sram, BackupSize = null },
                SaveKind.Flash => o with { BackupType = BackupType.Flash, BackupSize = null },
                _ => o,
            };
            // Games without cartridge saves keep progress on a Controller Pak, so it has to be plugged in.
            bool saveOnPak = game.Save == SaveKind.None && game.MemPak;
            o = o with { Rumble = game.Rumble && !saveOnPak, MemPack = saveOnPak };
        }

        o = Tune(name, o, timerOverride);
        if (saveOverride is { } save)
            o = o with { BackupType = save, BackupSize = save == BackupType.Eeprom ? o.BackupSize ?? (game?.Save == SaveKind.Eeprom16K ? "2048" : "512") : null };
        // No published ini sets RamSize, so the Expansion Pak stays off unless the user asks for it.
        return o with { ExpansionPak = pakOverride ?? false };
    }

    private static VcIniOptions Tune(string name, VcIniOptions o, bool? timerOverride)
    {
        if (IsBanjoTooie(name))
            // The 16 Kbit EEPROM answer is fixed in the engine (VcEnginePatches). The emulator starts the EEPROM at 0, which the game
            // reads as a damaged save and the first scene never advances; a new chip is 0xFF (verified in Cemu: with 255 the title shows at 50 s).
            // Pacing: UseTimer = 1 with RetraceByVsync = 0 is what the official Donkey Kong 64 ini and the community Banjo-Kazooie ini use.
            // Measured in Cemu with the ini written as the engine needs it (CRLF, see VcIni), the emulated N64 ran at 20.6 frames per second
            // with it against 17.2 with RetraceByVsync = 1 and no timer, and 19.5 with the LF ini that earlier releases wrote, which reached the
            // engine as neither. UseTimer = false gives the community recipe back.
            return o with
            {
                EepromInitValue = 255, UseTimer = timerOverride ?? true, RetraceByVsync = !(timerOverride ?? true), TrueBoot = true,
                ExtraSections = o.Region == "EU" ? BanjoInput + BanjoEuRender : BanjoInput,
            };
        if (name.StartsWith("Conker's Bad Fur Day", StringComparison.OrdinalIgnoreCase))
            return o with { RetraceByVsync = true, UseTimer = true };
        if (name.StartsWith("Jet Force Gemini", StringComparison.OrdinalIgnoreCase))
            return o with { UseTimer = true };
        if (name.StartsWith("GoldenEye 007", StringComparison.OrdinalIgnoreCase))
            return o with { UseTimer = true, ExtraSections = name.Contains("(J)") ? GoldenEyeJp : null };
        return o;
    }

    /// <summary>The part of the frame texture to drop in the layout, or null when the game needs none.</summary>
    public static FrameCrop? FrameCrop(N64Game? game, RomHeader header)
    {
        var name = game?.Name ?? header.Title;
        if (!IsBanjoTooie(name))
            return null;
        return RegionLabel(name, header) == "EU" ? null : BanjoUsFrameCrop;
    }

    /// <summary>The engine's own internal size, 640 x 480.</summary>
    public static readonly (int Width, int Height) StandardCanvas = (640, 480);

    /// <summary>
    /// The largest internal size the engine can allocate is about 896 x 672: the color and depth targets come out of the 32 MB MEM1 together
    /// with the 8 MB N64 RDRAM, and from 912 x 684 the allocation fails (see VC_INI_KEYS.md). 864 x 648 is the size checked on a Wii U.
    /// </summary>
    public static readonly (int Width, int Height) SharpCanvas = (864, 648);

    /// <summary>Largest internal size the engine can allocate (see <see cref="SharpCanvas"/>).</summary>
    public static readonly (int Width, int Height) MaxCanvas = (896, 672);

    /// <summary>
    /// The internal size to write to the ini, or null for the engine's 640 x 480. <paramref name="requested"/> null follows the profile
    /// (<see cref="SharpCanvas"/> for Banjo-Tooie US, whose picture was blurry at 640 x 480), an explicit 640 x 480 turns it off.
    /// </summary>
    public static (int Width, int Height)? Canvas(N64Game? game, RomHeader header, (int Width, int Height)? requested)
    {
        var size = requested ?? (WantsShadowEllipses(game, header) ? SharpCanvas : StandardCanvas);
        return size == StandardCanvas ? null : size;
    }

    /// <summary>
    /// Whether the shadow ellipse is drawn over a strip that already has data. Banjo-Tooie (US) does it by itself with a canvas other than
    /// 640 x 480, because the console's frame buffer read-back is wrong there; <paramref name="forbid"/> keeps the engine's own draw.
    /// </summary>
    /// <exception cref="ArgumentException">Both <paramref name="requested"/> and <paramref name="forbid"/> are set.</exception>
    public static bool DrawsShadowAlways(N64Game? game, RomHeader header, (int Width, int Height)? canvas, bool requested, bool forbid)
    {
        if (requested && forbid) throw new ArgumentException("--shadow-always and --no-shadow-always cannot be used together.");
        return !forbid && (requested || (canvas is not null && WantsShadowEllipses(game, header)));
    }

    /// <summary>True for Banjo-Tooie (US), whose shadows are read back from the frame buffer (see <c>VcEnginePatches.ShadowEllipses</c>).</summary>
    public static bool WantsShadowEllipses(N64Game? game, RomHeader header)
    {
        var name = game?.Name ?? header.Title;
        return IsBanjoTooie(name) && RegionLabel(name, header) == "US";
    }

    /// <summary>True for Banjo-Tooie, which needs the engine to answer a 16 Kbit EEPROM (see <c>VcEnginePatches</c>).</summary>
    public static bool NeedsEeprom16KAnswer(N64Game? game, RomHeader header) => IsBanjoTooie(game?.Name ?? header.Title);

    private static bool IsBanjoTooie(string name) => name.StartsWith("Banjo-Tooie", StringComparison.OrdinalIgnoreCase);

    private static string CleanName(string name) =>
        name.Replace('\r', ' ').Replace('\n', ' ').Trim();

    private static string RegionLabel(string name, RomHeader h)
    {
        if (name.Contains("(U)") || name.Contains("(USA)")) return "US";
        if (name.Contains("(J)")) return "JP";
        if (name.Contains("(E)") || name.Contains("(G)") || name.Contains("(F)")) return "EU";
        return h.RegionCode switch { 'E' => "US", 'J' => "JP", _ => "EU" };
    }
}
