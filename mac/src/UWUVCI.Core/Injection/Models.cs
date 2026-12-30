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
    /// <summary>Sega Genesis / Mega Drive.</summary>
    Genesis,
    /// <summary>Game Boy Advance.</summary>
    Gba,
    /// <summary>Nintendo DS.</summary>
    Nds,
    /// <summary>TurboGrafx-16 / PC Engine.</summary>
    Tg16,
    /// <summary>MSX.</summary>
    Msx,
}

/// <summary>Progress notification from a running inject.</summary>
/// <param name="Percent">0 to 100.</param>
/// <param name="Message">Human readable step.</param>
public readonly record struct InjectProgress(int Percent, string Message);
