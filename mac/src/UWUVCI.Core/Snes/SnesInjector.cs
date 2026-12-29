using UWUVCI.Core.Emulator;

namespace UWUVCI.Core.Snes;

/// <summary>Builds a title around Snes9x GX, with the ROM and that game's settings in its <c>content</c>.</summary>
public static class SnesInjector
{
    private const long MaxRomBytes = 16 * 1024 * 1024;

    /// <summary>Writes the title (code, content and meta without images) into <paramref name="titleDir"/>.</summary>
    /// <exception cref="InvalidDataException">The file is not a SNES ROM.</exception>
    public static void Inject(string titleDir, string romPath, string gameName)
    {
        if (new FileInfo(romPath).Length > MaxRomBytes) throw new InvalidDataException("This is not a SNES ROM.");
        var data = File.ReadAllBytes(romPath);
        var game = SnesGames.Find(SnesRom.Hash(data)) ?? SnesGames.Default; // validates before anything is written
        var romName = EmulatorTitle.SafeName(Path.GetFileName(romPath));
        var name = gameName.Trim().Length > 0 ? gameName : Path.GetFileNameWithoutExtension(romName);

        // What Snes9x GX looks for in /vol/content (its bundle.h): the ROM, its name and the settings for this game.
        var content = EmulatorTitle.Create(titleDir, "snes9xgx-wiiu.rpx", "Snes9x GX", name, data);
        File.WriteAllBytes(Path.Combine(content, romName), data);
        File.WriteAllText(Path.Combine(content, "autoboot.ini"), $"title = {EmulatorTitle.SafeName(name.Replace("|", " - "))}\nrom = {romName}\n");
        File.WriteAllText(Path.Combine(content, "settings.xml"), Snes9xSettings.Build(game));
    }
}
