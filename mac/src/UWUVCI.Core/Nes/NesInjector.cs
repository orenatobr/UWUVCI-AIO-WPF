using UWUVCI.Core.Emulator;

namespace UWUVCI.Core.Nes;

/// <summary>Builds a title around FCE Ultra GX, with the ROM and that game's settings in its <c>content</c>.</summary>
public static class NesInjector
{
    private const long MaxRomBytes = 8 * 1024 * 1024;

    /// <summary>Writes the title (code, content and meta without images) into <paramref name="titleDir"/>.</summary>
    /// <exception cref="InvalidDataException">The file is not a NES ROM.</exception>
    public static void Inject(string titleDir, string romPath, string gameName)
    {
        if (new FileInfo(romPath).Length > MaxRomBytes) throw new InvalidDataException("This is not a NES ROM.");
        var data = File.ReadAllBytes(romPath);
        var game = NesGames.Find(NesRom.Hash(data)) ?? NesGames.Default; // validates before anything is written
        var romName = EmulatorTitle.SafeName(Path.GetFileName(romPath));
        var name = gameName.Trim().Length > 0 ? gameName : Path.GetFileNameWithoutExtension(romName);

        // What FCE Ultra GX looks for in /vol/content (its bundle.h): the ROM, its name and the settings for this game.
        var content = EmulatorTitle.Create(titleDir, "fceugx-wiiu.rpx", "FCE Ultra GX", name, data);
        File.WriteAllBytes(Path.Combine(content, romName), data);
        File.WriteAllText(Path.Combine(content, "autoboot.ini"), $"title = {EmulatorTitle.SafeName(name.Replace("|", " - "))}\nrom = {romName}\n");
        File.WriteAllText(Path.Combine(content, "settings.xml"), FceuxSettings.Build(game));
    }
}
