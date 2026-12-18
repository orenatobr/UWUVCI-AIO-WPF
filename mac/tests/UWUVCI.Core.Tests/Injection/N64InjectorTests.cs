using UWUVCI.Core.Injection;
using UWUVCI.Core.N64;

namespace UWUVCI.Core.Tests.Injection;

public class N64InjectorTests
{
    private static byte[] Z64(string title = "TEST", uint c1 = 0xC2E9AA9A, uint c2 = 0x475D70AA)
    {
        var rom = new byte[0x100];
        rom[0] = 0x80; rom[1] = 0x37; rom[2] = 0x12; rom[3] = 0x40;
        for (int i = 0; i < 4; i++) { rom[0x10 + i] = (byte)(c1 >> (24 - 8 * i)); rom[0x14 + i] = (byte)(c2 >> (24 - 8 * i)); }
        System.Text.Encoding.ASCII.GetBytes(title).CopyTo(rom, 0x20);
        System.Text.Encoding.ASCII.GetBytes("NB7E").CopyTo(rom, 0x3B);
        return rom;
    }

    // li r11,0x4000 / cmpwi r12,0x800 / stb r7,1(r26) / beq +8 / li r11,0 / ori r10,r11,0x8000: how the engine answers the EEPROM size query
    private static readonly uint[] EepromAnswer = [0x39604000, 0x2C0C0800, 0x98FA0001, 0x41820008, 0x39600000, 0x616A8000];

    // lwz r10,0(r26) / stw r10,0xc8(r26) and lwz r10,0(r26) / stfs f1,0xe8(r26) / stw r10,0xc8(r26): where the engine stores the
    // mask of textures a draw samples (the pixel shader reads it as uf_remappedPS[0].z)
    private static readonly uint[] TextureMaskA = [0x815A0000, 0x915A00C8];
    private static readonly uint[] TextureMaskB = [0x815A0000, 0xD03A00E8, 0x915A00C8];

    internal static string WriteEngine(TestBase b, bool withSequence = true, bool withTextureMask = true)
    {
        var code = SyntheticRpx.Code();
        if (withSequence)
            for (int i = 0; i < EepromAnswer.Length; i++)
                System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(code.AsSpan((300 + i) * 4), EepromAnswer[i]);
        if (withTextureMask)
        {
            for (int i = 0; i < TextureMaskA.Length; i++)
                System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(code.AsSpan((500 + i) * 4), TextureMaskA[i]);
            for (int i = 0; i < TextureMaskB.Length; i++)
                System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(code.AsSpan((600 + i) * 4), TextureMaskB[i]);
        }
        var path = Path.Combine(b.Root.FullName, "code", "VESSEL.rpx");
        File.WriteAllBytes(path, SyntheticRpx.Build(code));
        return path;
    }

    private static string RomFile(TestBase b, byte[] z64)
    {
        var f = Path.Combine(b.Root.FullName, "game.z64");
        File.WriteAllBytes(f, z64);
        return f;
    }

    [Fact]
    public void Inject_BanjoTooieUs_RendersAtTheEngineSizeByDefault()
    {
        using var b = new TestBase();
        WriteEngine(b);
        N64Injector.Inject(b.Root.FullName, RomFile(b, Z64()), new N64Options());
        Assert.DoesNotContain("Canvas", File.ReadAllText(Path.Combine(b.Content, "config", "NAAE.z64.ini")));
    }

    [Fact]
    public void Inject_BanjoTooieUs_CanAskForTheSharperSize()
    {
        using var b = new TestBase();
        WriteEngine(b);
        N64Injector.Inject(b.Root.FullName, RomFile(b, Z64()), new N64Options { Canvas = N64Profiles.SharpCanvas });
        var ini = File.ReadAllText(Path.Combine(b.Content, "config", "NAAE.z64.ini"));
        Assert.Contains("CanvasWidth = 864", ini);
        Assert.Contains("CanvasHeight = 648", ini);
    }

    [Theory]
    [InlineData("NXXE", null, false, 16, 16, 16, 16)]
    [InlineData("NXXE", 864, false, 16, 16, 16, 16)]   // a share of the picture, so the canvas size does not matter
    [InlineData("NBKP", null, false, 0, 0, 0, 55)]
    [InlineData("NXXE", null, true, 16, 16, 16, 16)]   // a hand written ini does not bring the bars back
    public void Inject_CutsTheBlackBorderInTheFrameLayout(string code, int? width, bool customIni, int top, int bottom, int left, int right)
    {
        using var b = new TestBase();
        var layout = Path.Combine(b.Content, "FrameLayout.arc");
        File.WriteAllBytes(layout, FrameLayoutArc.Build(0x88));
        var rom = Z64("GAME", 1, 2);
        System.Text.Encoding.ASCII.GetBytes(code).CopyTo(rom, 0x3B);
        var ini = Path.Combine(b.Root.FullName, "mine.ini");
        File.WriteAllText(ini, "[RomOption]\r\n");
        N64Injector.Inject(b.Root.FullName, RomFile(b, rom),
            new N64Options { Canvas = width is { } w ? (w, w * 3 / 4) : null, CustomIniPath = customIni ? ini : null });
        var arc = File.ReadAllBytes(layout);
        float Uv(int i) => BitConverter.UInt32BitsToSingle(System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(arc.AsSpan(FrameLayoutArc.FrameUvOffset + i * 4)));
        Assert.Equal(left / 640f, Uv(0), 5);
        Assert.Equal(top / 480f, Uv(1), 5);
        Assert.Equal(1f - right / 640f, Uv(6), 5);
        Assert.Equal(1f - bottom / 480f, Uv(7), 5);
        Assert.DoesNotContain("Clip", File.ReadAllText(Directory.GetFiles(Path.Combine(b.Content, "config")).Single()));
    }

    [Theory]
    [InlineData("[Render]\r\nClipRight = 55\r\n", null)]
    [InlineData("[RomOption]\r\n", "ClipBottom")]
    public void Inject_AnIniThatClipsItselfIsNotCutTwice(string customIni, string? iniKey)
    {
        using var b = new TestBase();
        var layout = Path.Combine(b.Content, "FrameLayout.arc");
        var stock = File.ReadAllBytes(layout);
        var ini = Path.Combine(b.Root.FullName, "mine.ini");
        File.WriteAllText(ini, customIni);
        var options = iniKey is null
            ? new N64Options { CustomIniPath = ini }
            : new N64Options { IniKeys = [("Render", iniKey, "24")] };
        N64Injector.Inject(b.Root.FullName, RomFile(b, Z64("GAME", 1, 2)), options);
        Assert.Equal(stock, File.ReadAllBytes(layout));
    }

    [Theory]
    [InlineData(0x0A5D8F83u, 0x98C5371Au, true)]    // Majora's Mask, Europe 1.1
    [InlineData(0x0A5D8F83u, 0x98C5371Bu, false)]   // any other ROM: nothing is written into its memory
    public void Inject_MajorasMaskEurope_StopsTheGameFromDrawingItsLetterbox(uint crc1, uint crc2, bool patched)
    {
        using var b = new TestBase();
        N64Injector.Inject(b.Root.FullName, RomFile(b, Z64("ZELDA MAJORA'S MASK", crc1, crc2)), new N64Options());
        var ini = File.ReadAllText(Path.Combine(b.Content, "config", "NAAE.z64.ini"));
        foreach (var line in new[] { "[Cheat]", "Cheat0 = 2", "Cheat0_Addr = 0x80161ED4", "Cheat0_Value = 0xA3200001", "Cheat0_Bytes = 4" })
            Assert.Equal(patched, ini.Contains(line + "\r\n"));
    }

    private const string OfficialIniText =
        ";Official\r\n[RomOption]\r\nUseTimer = 1\r\n\r\n[Idle]\r\nCount = 1\r\n;comment\r\nAddress0 = 0x80317934\r\nInst0 = 0x01E4082A\r\nType0 = 1\r\n\r\n[Render]\r\nCalculateLOD = 1\r\n";

    [Theory]
    [InlineData("UNSME0.005.ini", 0x635A2BFFu, 0x8B022326u, true)]    // verified Super Mario 64 (USA), version 0: its own idle loop
    [InlineData("unsme0.005.ini", 0x635A2BFFu, 0x8B022326u, true)]    // the name's case does not matter
    [InlineData("UNSME1.005.ini", 0x635A2BFFu, 0x8B022326u, false)]   // an ini of another ROM version
    [InlineData("UNSMJ0.005.ini", 0x635A2BFFu, 0x8B022326u, false)]   // another game code
    [InlineData("UNSME0.005.ini", 1u, 2u, false)]                    // not a verified dump (a hack with the same code): the addresses may be wrong
    public void Inject_TakesTheIdleLoopFromTheOfficialIniOfTheSameGame(string file, uint crc1, uint crc2, bool expected)
    {
        using var b = new TestBase();
        File.WriteAllText(Path.Combine(b.Content, "config", file), OfficialIniText);
        var rom = Z64("SUPER MARIO 64", crc1, crc2);
        System.Text.Encoding.ASCII.GetBytes("NSME").CopyTo(rom, 0x3B);
        N64Injector.Inject(b.Root.FullName, RomFile(b, rom), new N64Options());
        var ini = File.ReadAllText(Path.Combine(b.Content, "config", "NAAE.z64.ini"));
        foreach (var line in new[] { "[Idle]", "Count = 1", "Address0 = 0x80317934", "Inst0 = 0x01E4082A", "Type0 = 1" })
            Assert.Equal(expected, ini.Contains(line + "\r\n"));
        Assert.DoesNotContain("UseTimer", ini);      // only the idle loop is taken, not the rest of Nintendo's ini
        Assert.DoesNotContain("comment", ini);
    }

    private const string CommunityText =
        "\uFEFF;Community\r\n[RomOption]\r\nBackupType = 3\r\nUseTimer = 1\r\nRumble = 0\r\n\r\n[Render]\r\nNeedPreParse = 1\r\nClipBottom = 47\r\nClipRight = 55\r\n"
        + "\r\n[VertexHack]\r\nCount = 1\r\nValue0 = a18:00 02\r\n00 01 02 bc 00 67 ff f4\r\n";

    [Fact]
    public void Inject_StartsFromTheCommunityIni_AndFillsInWhatItDoesNotSet()
    {
        using var b = new TestBase();
        var rom = Z64("SUPER MARIO 64", 0x635A2BFFu, 0x8B022326u);      // verified dump: Eeprom 4 Kbit
        System.Text.Encoding.ASCII.GetBytes("NSME").CopyTo(rom, 0x3B);
        N64Injector.Inject(b.Root.FullName, RomFile(b, rom), new N64Options { CommunityIni = CommunityText });
        var ini = File.ReadAllText(Path.Combine(b.Content, "config", "NAAE.z64.ini"));
        foreach (var line in new[] { "UseTimer = 1", "Rumble = 0", "NeedPreParse = 1", "BackupType = 3", "BackupSize = 512", "Count = 1", "00 01 02 bc 00 67 ff f4" })
            Assert.Contains(line + "\r\n", ini);
        Assert.Equal(1, ini.Split("BackupType").Length - 1);                 // the community's value, not a second one
        Assert.DoesNotContain("ClipBottom", ini);                            // the cut is made in the layout
        Assert.False(ini.Contains('\uFEFF'));                              // an ordinal check: the culture ones ignore this character
        Assert.Contains("CanvasWidth = 864", ini);                           // what the app adds still goes in
        Assert.DoesNotContain("\n", ini.Replace("\r\n", ""));            // CRLF only
    }

    [Fact]
    public void Inject_IgnoresTheCommunityIni_ForARomThatIsNotAVerifiedDump()
    {
        using var b = new TestBase();
        var rom = Z64("SUPER MARIO 64 HACK", 1, 2);
        System.Text.Encoding.ASCII.GetBytes("NSME").CopyTo(rom, 0x3B);
        N64Injector.Inject(b.Root.FullName, RomFile(b, rom), new N64Options { CommunityIni = CommunityText });
        Assert.DoesNotContain("UseTimer", File.ReadAllText(Path.Combine(b.Content, "config", "NAAE.z64.ini")));
    }

    [Fact]
    public void Inject_AddsTheLetterboxCheatsAfterTheOnesTheCommunityIniHas()
    {
        using var b = new TestBase();
        var rom = Z64("THE LEGEND OF ZELDA", 0x693BA2AEu, 0xB7F14E9Fu);     // Ocarina of Time (USA) 1.2: two letterbox patches
        System.Text.Encoding.ASCII.GetBytes("CZLE").CopyTo(rom, 0x3B);
        const string community = "[Cheat]\r\nCheat0 = 2\r\nCheat0_Addr = 0x801DAE8B\r\nCheat0_Value = 0x02\r\nCheat0_Bytes = 1\r\nCheat1 = 1\r\nCheat1_Addr = 0x8011ACAE\r\nCheat1_Value = 0x0001\r\nCheat1_Bytes = 2\r\n";
        N64Injector.Inject(b.Root.FullName, RomFile(b, rom), new N64Options { CommunityIni = community });
        var ini = File.ReadAllText(Path.Combine(b.Content, "config", "NAAE.z64.ini"));
        foreach (var line in new[] { "Cheat0_Addr = 0x801DAE8B", "Cheat1_Addr = 0x8011ACAE", "Cheat2_Addr = 0x80092190", "Cheat3_Addr = 0x8007F7E0" })
            Assert.Contains(line + "\r\n", ini);
    }

    [Fact]
    public void IdleKeys_AreTakenOnlyForGamesThatNeedThem()
    {
        using var b = new TestBase();
        File.WriteAllText(Path.Combine(b.Content, "config", "UNDOE0.556.ini"), OfficialIniText);
        // Donkey Kong 64 (USA) is a verified dump with an official ini that has an [Idle] section, yet its idle loop slows it down.
        var header = new RomHeader(0xEC58EABFu, 0xAD7C7169u, "DONKEY KONG 64", "NDOE");
        Assert.Empty(OfficialIni.IdleKeys(Path.Combine(b.Content, "config"), header, N64GameDatabase.Find(header.Crc1, header.Crc2)));
    }

    [Fact]
    public void Inject_MajorasMaskUsa_StopsTheGameFromDrawingItsLetterbox()
    {
        using var b = new TestBase();
        N64Injector.Inject(b.Root.FullName, RomFile(b, Z64("ZELDA MAJORA'S MASK", 0x5354631Cu, 0x03A2DEF0u)), new N64Options());
        var ini = File.ReadAllText(Path.Combine(b.Content, "config", "NAAE.z64.ini"));
        foreach (var line in new[] { "Cheat0 = 2", "Cheat0_Addr = 0x80160D64", "Cheat0_Value = 0xA3200001", "Cheat0_Bytes = 4" })
            Assert.Contains(line + "\r\n", ini);
    }

    [Fact]
    public void Inject_OcarinaOfTimeUsa12_PatchesBothCallsThatReadTheLetterbox()
    {
        using var b = new TestBase();
        N64Injector.Inject(b.Root.FullName, RomFile(b, Z64("THE LEGEND OF ZELDA", 0x693BA2AEu, 0xB7F14E9Fu)), new N64Options());
        var ini = File.ReadAllText(Path.Combine(b.Content, "config", "NAAE.z64.ini"));
        foreach (var line in new[]
        {
            "Cheat0 = 2", "Cheat0_Addr = 0x80092190", "Cheat0_Value = 0x24020000", "Cheat0_Bytes = 4",
            "Cheat1 = 2", "Cheat1_Addr = 0x8007F7E0", "Cheat1_Value = 0x24020000", "Cheat1_Bytes = 4",
        })
            Assert.Contains(line + "\r\n", ini);
        Assert.DoesNotContain("Cheat2", ini);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Inject_ALayoutThatCannotBeCroppedStillInjects(bool widescreen)
    {
        using var b = new TestBase();
        var layout = Path.Combine(b.Content, "FrameLayout.arc");
        File.WriteAllBytes(layout, FrameLayoutArc.Build());   // a frame pane without texture coordinates
        var stock = File.ReadAllBytes(layout);
        N64Injector.Inject(b.Root.FullName, RomFile(b, Z64("GAME", 1, 2)), new N64Options { WideScreen = widescreen });
        var patched = File.ReadAllBytes(layout);
        Assert.Equal(widescreen, !stock.SequenceEqual(patched));   // what the user asked for is still applied
    }

    [Fact]
    public void Inject_OtherGames_RenderAt864ByDefault()
    {
        using var b = new TestBase();
        WriteEngine(b);
        var rom = Z64("SOME OTHER GAME", 0x11111111, 0x22222222);
        System.Text.Encoding.ASCII.GetBytes("NXXE").CopyTo(rom, 0x3B);
        N64Injector.Inject(b.Root.FullName, RomFile(b, rom), new N64Options());
        var ini = File.ReadAllText(Path.Combine(b.Content, "config", "NAAE.z64.ini"));
        Assert.Contains("CanvasWidth = 864\r\n", ini);
        Assert.Contains("CanvasHeight = 648\r\n", ini);
    }

    [Fact]
    public void Inject_BanjoTooie_MakesTheEngineAnswerA16KbitEeprom()
    {
        using var b = new TestBase();
        var rpx = WriteEngine(b);
        N64Injector.Inject(b.Root.FullName, RomFile(b, Z64()), new N64Options());
        var code = SyntheticRpx.Read(File.ReadAllBytes(rpx)).Code;
        Assert.Equal(0x60000000u, System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(code.AsSpan((300 + 4) * 4)));   // li r11,0 became a nop
    }

    [Fact]
    public void Inject_BanjoTooieUs_ShadowPatchIsOnByDefaultAndKeepsTheStockEngineWhenItCannotTakeIt()
    {
        using var b = new TestBase();
        var rpx = WriteEngine(b);
        N64Injector.Inject(b.Root.FullName, RomFile(b, Z64()), new N64Options());       // the synthetic engine is not the F-Zero X engine: no error
        Assert.True(File.Exists(rpx));
    }

    [Fact]
    public void Inject_BanjoTooie_AskingForTheShadowPatchOnAnotherEngineFails()
    {
        using var b = new TestBase();
        WriteEngine(b);
        var ex = Assert.Throws<InvalidDataException>(() =>
            N64Injector.Inject(b.Root.FullName, RomFile(b, Z64()), new N64Options { ShadowEllipses = true }));
        Assert.Contains("F-Zero X", ex.Message);
    }

    [Fact]
    public void Inject_BanjoTooie_PatchesAlsoWhenEepromIsChosen()
    {
        using var b = new TestBase();
        var rpx = WriteEngine(b);
        N64Injector.Inject(b.Root.FullName, RomFile(b, Z64()), new N64Options { SaveType = BackupType.Eeprom });
        var code = SyntheticRpx.Read(File.ReadAllBytes(rpx)).Code;
        Assert.Equal(0x60000000u, System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(code.AsSpan((300 + 4) * 4)));
    }

    [Fact]
    public void Inject_BanjoTooieUs_CropsTheFrameEvenWithoutWidescreen()
    {
        using var b = new TestBase();
        WriteEngine(b);
        var layout = Path.Combine(b.Content, "FrameLayout.arc");
        File.WriteAllBytes(layout, FrameLayoutArc.Build(0x88));
        N64Injector.Inject(b.Root.FullName, RomFile(b, Z64()), new N64Options());
        var arc = File.ReadAllBytes(layout);
        var brs = BitConverter.UInt32BitsToSingle(System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(arc.AsSpan(FrameLayoutArc.FrameUvOffset + 24)));
        Assert.Equal(1f - 33f / 640f, brs, 5);
    }

    [Fact]
    public void Inject_BanjoTooie_MakesTheEngineSampleBothTexturesOfEveryDraw()
    {
        using var b = new TestBase();
        var rpx = WriteEngine(b);
        N64Injector.Inject(b.Root.FullName, RomFile(b, Z64()), new N64Options());
        var code = SyntheticRpx.Read(File.ReadAllBytes(rpx)).Code;
        uint Word(int i) => System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(code.AsSpan(i * 4));
        Assert.Equal(0x39400003u, Word(500));     // li r10,3: both textures
        Assert.Equal(0x915A00C8u, Word(501));     // the store of the mask is kept
        Assert.Equal(0x39400003u, Word(600));
        Assert.Equal(0xD03A00E8u, Word(601));
    }

    [Fact]
    public void Inject_BanjoTooie_WithSampleBothTexturesOff_KeepsTheStockTextureMask()
    {
        using var b = new TestBase();
        var rpx = WriteEngine(b);
        N64Injector.Inject(b.Root.FullName, RomFile(b, Z64()), new N64Options { SampleBothTextures = false });
        var code = SyntheticRpx.Read(File.ReadAllBytes(rpx)).Code;
        uint Word(int i) => System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(code.AsSpan(i * 4));
        Assert.NotEqual(0x39400003u, Word(500));
        Assert.NotEqual(0x39400003u, Word(600));
    }

    [Fact]
    public void Inject_BanjoTooie_OnAnEngineWithoutTheTextureMaskSequence_FailsBeforeTouchingTheBase()
    {
        using var b = new TestBase();
        var rpx = WriteEngine(b, withTextureMask: false);
        var before = File.ReadAllBytes(rpx);
        var ex = Assert.Throws<InvalidDataException>(() => N64Injector.Inject(b.Root.FullName, RomFile(b, Z64()), new N64Options()));
        Assert.Contains("texture", ex.Message);
        Assert.Equal(before, File.ReadAllBytes(rpx));
    }

    [Fact]
    public void Inject_OtherGames_LeaveTheEngineAlone()
    {
        using var b = new TestBase();
        var rpx = WriteEngine(b);
        var before = File.ReadAllBytes(rpx);
        N64Injector.Inject(b.Root.FullName, RomFile(b, Z64("SOME OTHER GAME", 0x11111111, 0x22222222)), new N64Options());
        Assert.Equal(before, File.ReadAllBytes(rpx));
    }

    [Fact]
    public void Inject_BanjoTooie_OnAnEngineWithoutTheSequence_FailsBeforeTouchingTheBase()
    {
        using var b = new TestBase();
        WriteEngine(b, withSequence: false);
        var romBefore = File.ReadAllBytes(Path.Combine(b.Content, "rom", "NAAE.z64"));
        var ex = Assert.Throws<InvalidDataException>(() => N64Injector.Inject(b.Root.FullName, RomFile(b, Z64()), new N64Options()));
        Assert.Contains("engine", ex.Message);
        Assert.Equal(romBefore, File.ReadAllBytes(Path.Combine(b.Content, "rom", "NAAE.z64")));
    }

    [Fact]
    public void Inject_ReplacesRomAndWritesIniNamedAfterBaseRom()
    {
        using var b = new TestBase();
        WriteEngine(b);
        var romFile = Path.Combine(b.Root.FullName, "game.v64");
        var z = Z64();
        var v = (byte[])z.Clone();
        for (int i = 0; i < v.Length; i += 2) (v[i], v[i + 1]) = (v[i + 1], v[i]);
        File.WriteAllBytes(romFile, v);

        N64Injector.Inject(b.Root.FullName, romFile, new N64Options());

        Assert.Equal(z, File.ReadAllBytes(Path.Combine(b.Content, "rom", "NAAE.z64")));
        var ini = File.ReadAllText(Path.Combine(b.Content, "config", "NAAE.z64.ini"));
        Assert.StartsWith(";", ini);
        Assert.Contains("[RomOption]", ini);
        Assert.Contains("BackupType = 3", ini);   // Banjo-Tooie: EEPROM, as on a Wii U
        Assert.Contains("BackupSize = 2048", ini);
        Assert.Contains("EEROMInitValue = 255", ini);   // a blank EEPROM is 0xFF; zeros keep the first scene from advancing
        Assert.Contains("TrueBoot = 1", ini);      // community ini for NB7E
        Assert.Contains("StickModify = 2", ini);
        Assert.DoesNotContain("RamSize", ini);     // works with the default RAM, do not experiment
        Assert.Contains("Rumble = 1", ini);
    }

    [Fact]
    public void Inject_CustomIniOverridesAutomaticProfile()
    {
        using var b = new TestBase();
        WriteEngine(b);                     // the test ROM is Banjo-Tooie, whose engine patch applies with a custom ini too
        var romFile = Path.Combine(b.Root.FullName, "game.z64");
        File.WriteAllBytes(romFile, Z64());
        var custom = Path.Combine(b.Root.FullName, "mine.ini");
        File.WriteAllText(custom, "[RomOption]\nBackupType = 1\n");

        N64Injector.Inject(b.Root.FullName, romFile, new N64Options { CustomIniPath = custom });

        // The text is the user's, but with the CRLF endings the engine's parser needs (an LF file loses every second key).
        Assert.Equal("[RomOption]\r\nBackupType = 1\r\n",
            File.ReadAllText(Path.Combine(b.Content, "config", "NAAE.z64.ini")));
    }

    [Fact]
    public void Inject_UnknownRom_StillWritesSafeDefaultIni()
    {
        using var b = new TestBase();
        var romFile = Path.Combine(b.Root.FullName, "x.z64");
        File.WriteAllBytes(romFile, Z64("HOMEBREW", 1, 2));

        N64Injector.Inject(b.Root.FullName, romFile, new N64Options());

        var ini = File.ReadAllText(Path.Combine(b.Content, "config", "NAAE.z64.ini"));
        Assert.Contains("BackupType = 0", ini);
        Assert.DoesNotContain("RamSize", ini);
    }

    [Fact]
    public void Inject_ForceExpansionPakOverride()
    {
        using var b = new TestBase();
        var romFile = Path.Combine(b.Root.FullName, "x.z64");
        File.WriteAllBytes(romFile, Z64("HOMEBREW", 1, 2));

        N64Injector.Inject(b.Root.FullName, romFile, new N64Options { ExpansionPak = true });

        Assert.Contains("RamSize = 0x800000",
            File.ReadAllText(Path.Combine(b.Content, "config", "NAAE.z64.ini")));
    }

    [Fact]
    public void Inject_BaseWithoutRom_Throws()
    {
        using var b = new TestBase();
        File.Delete(Path.Combine(b.Content, "rom", "NAAE.z64"));
        var romFile = Path.Combine(b.Root.FullName, "x.z64");
        File.WriteAllBytes(romFile, Z64());
        Assert.Throws<InvalidDataException>(() => N64Injector.Inject(b.Root.FullName, romFile, new N64Options()));
    }

    [Fact]
    public void Inject_InvalidRom_ThrowsAndLeavesBaseRomIntact()
    {
        using var b = new TestBase();
        var romFile = Path.Combine(b.Root.FullName, "bad.z64");
        File.WriteAllBytes(romFile, new byte[64]);
        Assert.Throws<InvalidDataException>(() => N64Injector.Inject(b.Root.FullName, romFile, new N64Options()));
        Assert.Equal(new byte[] { 1, 2, 3, 4 }, File.ReadAllBytes(Path.Combine(b.Content, "rom", "NAAE.z64")));
    }
}

public class N64InjectorTargetGameTests
{
    private static byte[] Rom(uint c1, uint c2)
    {
        var rom = new byte[0x100];
        rom[0] = 0x80; rom[1] = 0x37; rom[2] = 0x12; rom[3] = 0x40;
        for (int i = 0; i < 4; i++) { rom[0x10 + i] = (byte)(c1 >> (24 - 8 * i)); rom[0x14 + i] = (byte)(c2 >> (24 - 8 * i)); }
        System.Text.Encoding.ASCII.GetBytes("TEST").CopyTo(rom, 0x20);
        return rom;
    }

    private static string InjectAndReadIni(uint c1, uint c2)
    {
        using var b = new TestBase();
        N64InjectorTests.WriteEngine(b);     // Banjo-Tooie also gets its engine patched
        var romFile = Path.Combine(b.Root.FullName, "g.z64");
        File.WriteAllBytes(romFile, Rom(c1, c2));
        N64Injector.Inject(b.Root.FullName, romFile, new N64Options());
        return File.ReadAllText(Path.Combine(b.Content, "config", "NAAE.z64.ini"));
    }

    [Theory]
    [InlineData(0x30C7AC50u, 0x7704072Du, "Conker", "BackupType = 3")]
    [InlineData(0x8A6009B6u, 0x94ACE150u, "Jet Force Gemini", "BackupType = 2")]
    [InlineData(0xC2E9AA9Au, 0x475D70AAu, "Banjo-Tooie", "BackupType = 3")]
    [InlineData(0xDCBC50D1u, 0x09FD1AA3u, "GoldenEye", "BackupSize = 512")]
    [InlineData(0x2F70F10Du, 0x5C4187FFu, "Turok - Dinosaur Hunter", "MemPak = 1")]
    [InlineData(0x49088A11u, 0x6494957Eu, "Turok 2", "MemPak = 1")]
    [InlineData(0x89A579F1u, 0x667E97EFu, "Turok 3", "MemPak = 1")]
    [InlineData(0xADB9498Bu, 0xDAF28F55u, "Turok - Rage Wars", "MemPak = 1")]
    public void TargetGames_GetAnIniWithTheirSaveSetup(uint c1, uint c2, string game, string expected)
    {
        var ini = InjectAndReadIni(c1, c2);
        Assert.Contains(game, ini);
        Assert.Contains(expected, ini);
        Assert.DoesNotContain("RamSize", ini); // Expansion Pak stays off unless the user asks
    }
}
