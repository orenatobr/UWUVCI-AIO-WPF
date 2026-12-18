namespace UWUVCI.Core.N64;

/// <summary>
/// What Nintendo's own ini for a game says about the idle loop. Every official N64 base carries the inis of the games released
/// with that engine, named U + game code + ROM version + "." + a number (Unsme0.005.ini is Super Mario 64, USA, version 0).
/// Without its [Idle] section the engine never gets past boot for some games: Super Mario 64 (USA) stays at 0 FPS in Cemu
/// with the generated ini, and runs at 30 FPS with only that section added. It is read from the user's own base, never shipped.
/// </summary>
public static class OfficialIni
{
    /// <summary>
    /// Game codes whose idle loop was tried and is needed. It is not harmless for every game: with Donkey Kong 64's own idle loop
    /// the same inject falls from 30 to 6 FPS in Cemu (its ini also sets UseTimer and RetraceByVsync, which are not taken), so a game
    /// is added here only after it has been run with and without.
    /// </summary>
    private static readonly HashSet<string> Needed = new(StringComparer.Ordinal) { "NSME" };

    /// <summary>
    /// The [Idle] keys of the official ini of this exact game, or an empty list. Only a game listed as needed and a verified dump ("[!]" in the database)
    /// of the same version qualifies, since the addresses belong to that dump; a hack or another revision gets nothing.
    /// </summary>
    /// <param name="configDir">The base's content/config folder.</param>
    /// <param name="header">Header of the ROM.</param>
    /// <param name="game">Database entry of the ROM, or null.</param>
    public static IReadOnlyList<(string Section, string Key, string Value)> IdleKeys(string configDir, RomHeader header, N64Game? game)
    {
        if (!Needed.Contains(header.GameCode) || game is null || !game.Name.Contains("[!]", StringComparison.Ordinal) || header.GameCode.Length != 4 || header.Version > 9 || !Directory.Exists(configDir))
            return [];
        var prefix = $"U{header.GameCode}{header.Version}.";
        var file = Directory.GetFiles(configDir, "*.ini")
            .Where(f => Path.GetFileName(f).StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            .Order(StringComparer.Ordinal).FirstOrDefault();
        if (file is null) return [];

        var keys = new List<(string, string, string)>();
        bool inIdle = false;
        foreach (var raw in File.ReadLines(file))
        {
            var line = raw.Trim();
            if (line.StartsWith('[')) { inIdle = line.Equals("[Idle]", StringComparison.OrdinalIgnoreCase); continue; }
            int eq = line.IndexOf('=');
            if (!inIdle || line.StartsWith(';') || eq <= 0) continue;
            var key = line[..eq].Trim();
            var value = line[(eq + 1)..].Trim();
            if (key.Length > 0 && value.Length > 0 && keys.Count < 64) keys.Add(("Idle", key, value));
        }
        return keys;
    }
}
