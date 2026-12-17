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

    private const string GoldenEyeJp =
        "[BreakBlockInst]\nCount = 1\nAddress0 = 0x7f0d0eeC\nInst0 = 0x24420004\nJmpPC0= 0x7f0d0ee8\nType0 = 1\n\n" +
        "[Render]\nFogVertexAlpha = 0\n";

    /// <summary>Builds the ini options for a ROM.</summary>
    /// <param name="game">Database entry, or null for an unknown ROM.</param>
    /// <param name="header">Parsed ROM header.</param>
    /// <param name="pakOverride">Explicit Expansion Pak choice, null to follow the profile.</param>
    /// <param name="saveOverride">Explicit save hardware, null to follow the profile.</param>
    /// <param name="pacing">Banjo-Tooie only: how frames are paced; <see cref="FramePacing.Auto"/> follows the profile.</param>
    public static VcIniOptions For(N64Game? game, RomHeader header, bool? pakOverride, BackupType? saveOverride = null, FramePacing pacing = FramePacing.Auto)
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
            // The engine plugs one accessory per controller, as the hardware does: Rumble before Controller Pak, and Rumble when the
            // ini asks for neither. So the Controller Pak has to be asked for, and it wins only when the game has no Rumble Pak
            // support or keeps its progress on the pak (no cartridge save).
            bool controllerPak = game.MemPak && (!game.Rumble || game.Save == SaveKind.None);
            o = o with { Rumble = game.Rumble && !controllerPak, MemPack = controllerPak };
        }

        o = Tune(name, o, pacing);
        if (saveOverride is { } save)
            o = o with { BackupType = save, BackupSize = save == BackupType.Eeprom ? o.BackupSize ?? (game?.Save == SaveKind.Eeprom16K ? "2048" : "512") : null };
        // The engine gives every game 8 MB, the Expansion Pak, unless the ini says otherwise (RamSize defaults to 0x800000).
        bool fourMegabytes = game is not null && header.GameCode.Length == 4 && FourMegabyteGames.Contains(header.GameCode[..3]);
        return o with { ExpansionPak = pakOverride ?? (fourMegabytes ? false : null) };
    }

    // Game codes, without the region letter, whose published inis (Nintendo's and UWUVCI-IMAGES') set RamSize = 0x400000.
    // F-Zero X is CFZ, Castlevania Legacy of Darkness ND4 and Doom 64 NDM.
    private static readonly HashSet<string> FourMegabyteGames = ["CFZ", "N3H", "NAM", "NCZ", "ND4", "NDM", "NJP", "NKR"];

    private static VcIniOptions Tune(string name, VcIniOptions o, FramePacing pacing)
    {
        if (IsBanjoTooie(name))
        {
            // The 16 Kbit EEPROM answer is fixed in the engine (VcEnginePatches). The emulator starts the EEPROM at 0, which the game
            // reads as a damaged save and the first scene never advances; a new chip is 0xFF (verified in Cemu: with 255 the title shows at 50 s).
            // Pacing. A Wii U ran 1.5.11 with neither key (the LF ini lost them, see VcIni), so FramePacing.None is the one with console evidence
            // and is the default. The community ini (RetraceByVsync = 1) was very slow on the console and measured the slowest in Cemu. The timer
            // (UseTimer = 1, as the official Donkey Kong 64 ini) measured the fastest in Cemu (20.6 emulated frames per second against 19.5 and 17.2,
            // COMPATIBILITY.md) but its first console build crashed, so it stays opt in until the bisection says why.
            var effective = pacing == FramePacing.Auto ? FramePacing.None : pacing;
            return o with
            {
                EepromInitValue = 255, UseTimer = effective == FramePacing.Timer, RetraceByVsync = effective == FramePacing.Vsync, TrueBoot = true,
                ExtraSections = BanjoInput,
            };
        }
        if (name.StartsWith("Conker's Bad Fur Day", StringComparison.OrdinalIgnoreCase))
            return o with { RetraceByVsync = true, UseTimer = true };
        if (name.StartsWith("Jet Force Gemini", StringComparison.OrdinalIgnoreCase))
            return o with { UseTimer = true };
        if (name.StartsWith("GoldenEye 007", StringComparison.OrdinalIgnoreCase))
            return o with { UseTimer = true, ExtraSections = name.Contains("(J)") ? GoldenEyeJp : null };
        return o;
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
    /// The internal size to write to the ini, or null for the engine's 640 x 480. By default a game renders at 864 x 648, the
    /// largest size that has run on a Wii U, unless it reads the drawn picture back (<see cref="PictureClip.ReadsPictureBack"/>):
    /// there the console is only right at 640 x 480 (Banjo-Tooie lost its shadows and stretched its pause background).
    /// </summary>
    public static (int Width, int Height)? Canvas(N64Game? game, RomHeader header, (int Width, int Height)? requested)
    {
        var size = requested ?? (PictureClip.ReadsPictureBack(header.GameCode) ? StandardCanvas : SharpCanvas);
        return size == StandardCanvas ? null : size;
    }

    /// <summary>
    /// Whether the shadow ellipse is drawn over a strip that already has data. Banjo-Tooie (US) with a canvas other than 640 x 480 loses its
    /// shadows (the console's frame buffer read-back is wrong there), and drawing the ellipse regardless brings them back, but that code path
    /// has only run in Cemu and a build that used it by default crashed a Wii U, so it is opt in.
    /// </summary>
    /// <exception cref="ArgumentException">Both <paramref name="requested"/> and <paramref name="forbid"/> are set.</exception>
    public static bool DrawsShadowAlways(bool requested, bool forbid)
    {
        if (requested && forbid) throw new ArgumentException("--shadow-always and --no-shadow-always cannot be used together.");
        return requested;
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
