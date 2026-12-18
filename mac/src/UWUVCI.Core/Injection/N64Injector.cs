using UWUVCI.Core.N64;

namespace UWUVCI.Core.Injection;

/// <summary>Puts an N64 ROM and its ini into an unpacked Wii U N64 VC base.</summary>
public static class N64Injector
{
    /// <summary>Injects the ROM into <paramref name="baseDir"/> (the folder holding code, content, meta).</summary>
    /// <exception cref="InvalidDataException">ROM is not a valid N64 image, or the base has no ROM slot.</exception>
    public static void Inject(string baseDir, string romPath, N64Options options)
    {
        // Validate and convert first so a bad ROM never leaves a half edited base behind.
        var raw = File.ReadAllBytes(romPath);
        var z64 = N64Rom.ToZ64(raw);
        var header = N64Rom.ReadHeader(z64);

        var game = N64GameDatabase.Find(header.Crc1, header.Crc2);

        // Prepare the engine patch in memory too, so an engine that cannot take it fails before anything is written.
        string? enginePath = null; byte[]? engine = null;
        bool eeprom16K = N64Profiles.NeedsEeprom16KAnswer(game, header);
        // The console's frame buffer read-back is wrong at any size but 640 x 480, so the shadows are missing at a larger canvas unless
        // the ellipse is drawn regardless (--shadow-always, opt in: that path has run only in Cemu).
        var canvas = N64Profiles.Canvas(game, header, options.Canvas);
        bool shadowAlways = N64Profiles.DrawsShadowAlways(options.ShadowAlways, options.NoShadowAlways);
        bool shadows = options.ShadowEllipses ?? (shadowAlways || N64Profiles.WantsShadowEllipses(game, header));
        if (eeprom16K || shadows)
        {
            enginePath = Directory.Exists(Path.Combine(baseDir, "code")) ? Directory.GetFiles(Path.Combine(baseDir, "code"), "*.rpx").Order(StringComparer.Ordinal).FirstOrDefault() : null;
            if (enginePath is null) throw new InvalidDataException("The base has no VC engine (.rpx) in code.");
            engine = File.ReadAllBytes(enginePath);
            if (eeprom16K)
            {
                engine = VcEnginePatches.AnswerEeprom16K(engine);
                if (options.SampleBothTextures) engine = VcEnginePatches.SampleBothTextures(engine);
            }
            if (shadows)
            {
                // Chosen by the game (null): an engine that cannot take it keeps the stock draw. Asked for (true): it is an error.
                try { engine = VcEnginePatches.ShadowEllipses(engine, shadowAlways); }
                catch (InvalidDataException) when (options.ShadowEllipses is null) { }
            }
        }

        var romDir = Path.Combine(baseDir, "content", "rom");
        var slots = Directory.Exists(romDir) ? Directory.GetFiles(romDir) : [];
        if (slots.Length == 0)
            throw new InvalidDataException("The base has no ROM in content/rom.");
        var slot = slots[0];

        File.WriteAllBytes(slot, z64);

        var configDir = Path.Combine(baseDir, "content", "config");
        Directory.CreateDirectory(configDir);
        var iniPath = Path.Combine(configDir, Path.GetFileName(slot) + ".ini");
        string text;
        if (options.CustomIniPath is { } custom)
        {
            // A hand written ini often has LF endings, which the engine's parser reads only half of (see VcIni).
            text = VcIni.ToEngineText(File.ReadAllText(custom));
        }
        else
        {
            var ini = VcIni.Build(N64Profiles.For(game, header, options.ExpansionPak, options.SaveType, options.Pacing));
            if (options.CommunityIni is { } community && game is { IsVerifiedDump: true }) ini = VcIni.WithCommunity(ini, community);
            var render = new List<(string, string)>();
            if (canvas is { } c) { render.Add(("CanvasWidth", c.Width.ToString())); render.Add(("CanvasHeight", c.Height.ToString())); }
            if (options.CopyDepthBuffer == false) render.Add(("CopyDepthBuffer", "0"));
            if (options.CopyColorBuffer == false) render.Add(("CopyColorBuffer", "0"));
            ini = VcIni.WithRenderKeys(ini, render);
            // Nintendo's idle loop for this exact game, when the base has its ini: some games do not boot without it.
            ini = VcIni.WithKeys(ini, OfficialIni.IdleKeys(configDir, header, game));
            // Type 2 is compared and rewritten every frame; type 1 is written once, before the game has loaded its code.
            var cheats = new List<(string, string, string)>();
            int firstCheat = VcIni.NextCheatIndex(ini);
            foreach (var (patch, n) in PictureClip.LetterboxPatches(header.Crc1, header.Crc2).Select((p, n) => (p, firstCheat + n)))
                cheats.AddRange([("Cheat", $"Cheat{n}_Bytes", "4"), ("Cheat", $"Cheat{n}_Value", $"0x{patch.Instruction:X8}"),
                    ("Cheat", $"Cheat{n}_Addr", $"0x{patch.Address:X8}"), ("Cheat", $"Cheat{n}", "2")]);
            if (cheats.Count > 0) ini = VcIni.WithKeys(ini, cheats);
            text = VcIni.WithKeys(ini, options.IniKeys ?? []);
        }
        File.WriteAllText(iniPath, text);

        if (engine is not null) File.WriteAllBytes(enginePath!, engine);

        // An ini that clips the picture itself frames it its own way; cutting the layout too would cut twice.
        var crop = VcIni.SetsClip(text) ? null : PictureClip.ForCode(header.GameCode).ToCrop();
        var layout = Path.Combine(baseDir, "content", "FrameLayout.arc");
        if (options.WideScreen || options.DarkFilter || (crop is not null && File.Exists(layout)))
        {
            var arc = File.ReadAllBytes(layout);
            try { N64FrameLayoutPatcher.Apply(arc, options.WideScreen, options.DarkFilter, crop); }
            // The cut comes from the profile, not from the user: a layout that cannot take it keeps its bars instead of failing
            // the inject. Apply checks everything before it writes, so the retry starts from the untouched bytes.
            catch (InvalidDataException) when (crop is not null) { N64FrameLayoutPatcher.Apply(arc, options.WideScreen, options.DarkFilter); }
            File.WriteAllBytes(layout, arc);
        }
    }
}
