using System.Text;
using UWUVCI.Core.Emulator;

namespace UWUVCI.Core.N64;

/// <summary>
/// Builds an N64 title around the bundled Our64 (patched to run one game, see mac/emulators): the ROM, and under <c>content/seed</c> the
/// settings Our64 copies to the SD card the first time the title runs. No Virtual Console base is involved.
/// </summary>
public static class Our64Injector
{
    private const string Rpx = "our64.rpx";

    /// <summary>Writes the unpacked title (without images) to <paramref name="titleDir"/>.</summary>
    /// <param name="titleDir">Folder of the title, created.</param>
    /// <param name="romPath">The ROM (.z64, .v64 or .n64).</param>
    /// <param name="gameName">Name in the Wii U menu; <c>|</c> splits two lines. Blank uses the file name.</param>
    /// <param name="releaseDir">The files of the Our64 release, see <see cref="Our64Release"/>.</param>
    /// <exception cref="InvalidDataException">Not an N64 ROM.</exception>
    /// <exception cref="FileNotFoundException">The release files are missing.</exception>
    public static void Inject(string titleDir, string romPath, string gameName, string releaseDir)
    {
        var z64 = N64Rom.ToZ64(File.ReadAllBytes(romPath)); // validates before anything is written
        var header = N64Rom.ReadHeader(z64);
        var releaseIni = Path.Combine(releaseDir, "GLideN64.custom.ini");
        if (!File.Exists(releaseIni)) throw new FileNotFoundException("The Our64 release files are missing.", releaseIni);

        var romName = EmulatorTitle.SafeName(Path.GetFileNameWithoutExtension(romPath)) + ".z64";
        var name = gameName.Trim().Length > 0 ? gameName : Path.GetFileNameWithoutExtension(romPath);
        var content = EmulatorTitle.Create(titleDir, Rpx, "Our64", name, z64);
        string Dir(params string[] parts) => Directory.CreateDirectory(Path.Combine([content, .. parts])).FullName;

        File.WriteAllBytes(Path.Combine(Dir("rom"), romName), z64);
        // Our64 keeps this game's saves in sd:/wiiu/our64-wup/<this line>/.
        File.WriteAllText(Path.Combine(content, "our64-game.txt"), $"{EmulatorTitle.SafeName(header.GameCode)}-{header.Crc1:X8}\n{romName}\n");

        var game = Our64Game.Find(header.GameCode) ?? Our64Game.Default;
        var config = Dir("seed", "config");
        File.WriteAllText(Path.Combine(config, "settings.cfg"),
            "Screen mode = TV + GamePad\nPicture = 4:3\nShader = Sharp\n" +
            $"Auto-resume = {(game.AutoResume ? "on" : "off")}\nUpdate check = off\nResolution = {game.Resolution}\n");

        // A letterbox the game draws itself (Zelda) is turned off by an Our64 cheat that starts on.
        var patches = PictureClip.LetterboxPatches(header.Crc1, header.Crc2);
        if (patches.Count > 0)
        {
            // Each 32 bit instruction is two GameShark 16 bit writes (81, then the low 24 bits of the address).
            var codes = patches.SelectMany(p => new[]
            {
                $"81{p.Address & 0xFFFFFF:X6} {p.Instruction >> 16:X4}",
                $"81{(p.Address + 2) & 0xFFFFFF:X6} {p.Instruction & 0xFFFF:X4}",
            });
            File.WriteAllText(Path.Combine(Dir("seed", "cheats"), romName + ".txt"), "No letterbox\n" + string.Join('\n', codes) + "\n");
            File.WriteAllText(Path.Combine(config, "cheats.txt"), $"{romName}\tNo letterbox\n");
        }

        // GLideN64 names a game by the header's internal name, and merges repeated sections, so the crop is appended.
        var internalName = new string(Encoding.Latin1.GetString(z64, 0x20, 20).TrimEnd(' ', '\0').Select(c => char.IsControl(c) ? '_' : c).ToArray());
        var ini = File.ReadAllText(releaseIni);
        if (game is not { Left: 0, Right: 0, Top: 0, Bottom: 0 })
        {
            var section = internalName.ToUpperInvariant().Replace(" ", "%20").Replace("'", "%27").Replace("&", "%26");
            ini += $"\n[{section}]\n" +
                $"frameBufferEmulation\\OverscanNtscLeft={game.Left}\nframeBufferEmulation\\OverscanNtscRight={game.Right}\n" +
                $"frameBufferEmulation\\OverscanNtscTop={game.Top}\nframeBufferEmulation\\OverscanNtscBottom={game.Bottom}\n";
        }
        File.WriteAllText(Path.Combine(Dir("seed"), "GLideN64.custom.ini"), ini);

        // Counter factor 1 gives a game twice the emulated CPU work per frame (Our64's default is 2). Each of these drew more
        // frames with it in Cemu: Banjo-Kazooie (the engine of Banjo-Tooie, which Our64 itself runs at 1), Jet Force Gemini and
        // Turok (Project64 lists both at 1). The file is Our64's own per game switch.
        if (header.GameCode is "NBKE" or "NJFE" or "NTUE") File.WriteAllText(Path.Combine(Dir("seed"), "count-per-op"), "1\n");

        // The release's precompiled shaders for this game, named as Our64 names the file. A game without them compiles its own.
        var shaderName = new string(internalName.Select(c => char.IsAsciiLetterOrDigit(c) ? c : '_').ToArray()).TrimEnd('_');
        foreach (var ext in new[] { ".keys", ".pack" })
        {
            var shader = Path.Combine(releaseDir, "games", shaderName + ext);
            if (File.Exists(shader)) File.Copy(shader, Path.Combine(Dir("seed", "shaders", "games"), shaderName + ext));
        }
    }
}
