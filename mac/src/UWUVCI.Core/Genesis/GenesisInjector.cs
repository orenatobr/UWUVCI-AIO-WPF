using UWUVCI.Core.Emulator;

namespace UWUVCI.Core.Genesis;

/// <summary>Builds a title around Genesis Plus GX, with the ROM and its name in its <c>content</c>.</summary>
/// <remarks>
/// There are no per game settings: the emulator reads the region and the 3 or 6 button pad from the ROM header, and the fixed ones
/// (4:3, sharp pixels, Pro Controller first) are part of the patched build.
/// </remarks>
public static class GenesisInjector
{
    private const int MaxRomBytes = 8 * 1024 * 1024;

    /// <summary>Writes the title (code, content and meta without images) into <paramref name="titleDir"/>.</summary>
    /// <exception cref="InvalidDataException">The file is not a Mega Drive ROM.</exception>
    public static void Inject(string titleDir, string romPath, string gameName)
    {
        if (new FileInfo(romPath).Length > MaxRomBytes) throw new InvalidDataException(NotARom);
        var data = File.ReadAllBytes(romPath);
        Check(data); // validates before anything is written
        var romName = EmulatorTitle.SafeName(Path.GetFileName(romPath));
        var name = gameName.Trim().Length > 0 ? gameName : Path.GetFileNameWithoutExtension(romName);

        // What the patched emulator looks for in /vol/content: the ROM and its name.
        var content = EmulatorTitle.Create(titleDir, "genplusgx-wiiu.rpx", "Genesis Plus GX", name, data);
        File.WriteAllBytes(Path.Combine(content, romName), data);
        File.WriteAllText(Path.Combine(content, "genplusgx.ini"), romName + "\n");
    }

    /// <summary>Throws unless the header of a Mega Drive cartridge is there. 32X games are not supported.</summary>
    /// <exception cref="InvalidDataException">The file is not a Mega Drive ROM.</exception>
    public static void Check(ReadOnlySpan<byte> rom)
    {
        if (rom.Length < 0x200 || rom.Length > MaxRomBytes) throw new InvalidDataException(NotARom);
        var system = rom.Slice(0x100, 16);
        if (system.IndexOf("SEGA"u8) < 0 || system.IndexOf("32X"u8) >= 0) throw new InvalidDataException(NotARom);
    }

    private const string NotARom = "This is not a Genesis / Mega Drive ROM. Interleaved (.smd) dumps and 32X games are not supported.";
}
