namespace UWUVCI.Core.N64;

/// <summary>Save hardware selector understood by the Wii U N64 Virtual Console emulator.</summary>
public enum BackupType
{
    /// <summary>Let the emulator decide.</summary>
    Auto = 0,
    /// <summary>Battery backed SRAM.</summary>
    Sram = 1,
    /// <summary>Flash RAM.</summary>
    Flash = 2,
    /// <summary>Serial EEPROM.</summary>
    Eeprom = 3,
}

/// <summary>Settings written to the per-game <c>[RomOption]</c> ini.</summary>
/// <param name="GameName">Free text written in the comment header.</param>
/// <param name="Region">Region label written in the comment header (EU, US, JP).</param>
public sealed record VcIniOptions(string GameName, string Region)
{
    /// <summary>Save hardware.</summary>
    public BackupType BackupType { get; init; } = BackupType.Auto;
    /// <summary>One of 512, 2048, 4K, 16K; null omits the key (SRAM and Flash do not use it).</summary>
    public string? BackupSize { get; init; } = "512";
    /// <summary>Byte the EEPROM starts with, written only for an EEPROM save. A new chip is 0xFF; the emulator's own default is 0.</summary>
    public int? EepromInitValue { get; init; }
    /// <summary>Sync frame pacing to vertical retrace.</summary>
    public bool RetraceByVsync { get; init; }
    /// <summary>Use the timer based pacing mode.</summary>
    public bool UseTimer { get; init; }
    /// <summary>Boot through the real IPL path.</summary>
    public bool TrueBoot { get; init; }
    /// <summary>
    /// The 4 MB Expansion Pak (8 MB total RDRAM): true and false are written as <c>RamSize</c>, null leaves the engine's default,
    /// which is on.
    /// </summary>
    public bool? ExpansionPak { get; init; }
    /// <summary>Plug a Rumble Pak.</summary>
    public bool Rumble { get; init; }
    /// <summary>Plug a Controller Pak, written as the engine's <c>MemPak</c> key (ignored when <see cref="Rumble"/> is set).</summary>
    public bool MemPack { get; init; }
    /// <summary>Raw ini sections appended verbatim, for example <c>[Input]\nStickModify = 2\n</c>.</summary>
    public string? ExtraSections { get; init; }
}

/// <summary>
/// Builds the per-game ini consumed by the Wii U N64 VC emulator (same layout as INICreator.exe).
/// </summary>
/// <remarks>
/// The engine parses the ini with its own state machine (VESSEL.rpx, 0x2003198). A number ends at the first character that is
/// not a digit; that character is consumed and the parser then skips to the end of the line. With LF line endings the character
/// that ends the value is the LF itself, so the whole next line is swallowed: every second key of a numeric run was lost
/// (measured: <c>BackupSize</c>, <c>RetraceByVsync</c> and <c>Rumble</c> of the Banjo-Tooie ini never reached the engine).
/// With CRLF the CR ends the value, the LF resets the parser, and every line is read. So the text this class returns, and
/// everything that edits it, uses CRLF, like the ini files the Windows tools write.
/// </remarks>
public static class VcIni
{
    private static readonly string[] ValidSizes = ["512", "2048", "4K", "16K"];

    /// <summary>Renders the ini text with CRLF line endings, the only ending the engine's parser reads completely.</summary>
    /// <exception cref="ArgumentException">Name or region contain line breaks, or the size is unknown.</exception>
    public static string Build(VcIniOptions o)
    {
        RejectLineBreaks(o.GameName, nameof(o.GameName));
        RejectLineBreaks(o.Region, nameof(o.Region));
        if (o.BackupSize is not null && Array.IndexOf(ValidSizes, o.BackupSize) < 0)
            throw new ArgumentException($"BackupSize must be one of {string.Join(", ", ValidSizes)}.", nameof(o));

        var sb = new System.Text.StringBuilder();
        sb.Append(';').Append(o.GameName).Append(' ').Append(o.Region).Append('\n');
        sb.Append("[RomOption]\n");
        sb.Append("BackupType = ").Append((int)o.BackupType).Append('\n');
        if (o.BackupSize is not null) sb.Append("BackupSize = ").Append(o.BackupSize).Append('\n');
        if (o.BackupType == BackupType.Eeprom && o.EepromInitValue is { } init) sb.Append("EEROMInitValue = ").Append(init).Append('\n');
        if (o.RetraceByVsync) sb.Append("RetraceByVsync = 1\n");
        if (o.UseTimer) sb.Append("UseTimer = 1\n");
        if (o.TrueBoot) sb.Append("TrueBoot = 1\n");
        if (o.ExpansionPak is { } pak) sb.Append(pak ? "RamSize = 0x800000\n" : "RamSize = 0x400000\n");
        if (o.Rumble) sb.Append("Rumble = 1\n");
        else if (o.MemPack) sb.Append("MemPak = 1\n");
        if (!string.IsNullOrEmpty(o.ExtraSections))
        {
            sb.Append('\n').Append(o.ExtraSections.Replace("\r\n", "\n"));
            if (!o.ExtraSections.EndsWith('\n')) sb.Append('\n');
        }
        return ToEngineText(sb.ToString());
    }

    private static readonly System.Text.RegularExpressions.Regex ClipKey = new(
        @"^[ \t]*Clip(Top|Bottom|Left|Right)[ \t]*=.*\r?\n?", System.Text.RegularExpressions.RegexOptions.Multiline | System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    /// <summary>
    /// The community's ini for a game as the base, and what it does not set filled in from the profile <paramref name="generated"/>.
    /// Where both set a key of <c>[RomOption]</c>, the community's wins: it was tried on a console. The community's Clip keys are
    /// dropped, since the picture is cut in the frame layout, where it works on every engine build (see PictureClip).
    /// </summary>
    /// <param name="generated">Ini from <see cref="Build"/>.</param>
    /// <param name="community">Text of the community ini, in any line ending.</param>
    public static string WithCommunity(string generated, string community)
    {
        var text = ClipKey.Replace(community.TrimStart('\uFEFF').Replace("\r\n", "\n"), "").TrimEnd('\n') + "\n";
        var have = SectionKeys(text, "RomOption");
        var missing = SectionKeys(generated.Replace("\r\n", "\n"), "RomOption")
            .Where(k => !have.Any(h => h.Key.Equals(k.Key, StringComparison.OrdinalIgnoreCase))).Select(k => ("RomOption", k.Key, k.Value)).ToList();
        // Added in reverse because a new key goes right after the section header.
        missing.Reverse();
        return ToEngineText(WithKeys(text, missing));
    }

    /// <summary>The first <c>CheatN</c> number that the ini does not use yet, so that added cheats never replace its own.</summary>
    public static int NextCheatIndex(string ini)
    {
        int next = 0;
        foreach (var (key, _) in SectionKeys(ini.Replace("\r\n", "\n"), "Cheat"))
        {
            var m = System.Text.RegularExpressions.Regex.Match(key, @"^Cheat(\d+)(_|$)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (m.Success) next = Math.Max(next, int.Parse(m.Groups[1].Value) + 1);
        }
        return next;
    }

    private static List<(string Key, string Value)> SectionKeys(string ini, string section)
    {
        var keys = new List<(string, string)>();
        bool inside = false;
        foreach (var raw in ini.Split('\n'))
        {
            var line = raw.Trim();
            if (line.StartsWith('[')) { inside = line.Equals($"[{section}]", StringComparison.OrdinalIgnoreCase); continue; }
            int eq = line.IndexOf('=');
            if (inside && eq > 0 && !line.StartsWith(';')) keys.Add((line[..eq].Trim(), line[(eq + 1)..].Trim()));
        }
        return keys;
    }

    /// <summary>Converts any ini text to the CRLF line endings the engine's parser needs (see <see cref="VcIni"/>).</summary>
    public static string ToEngineText(string ini) => ini.Replace("\r\n", "\n").Replace("\n", "\r\n");

    /// <summary>Adds keys to the <c>[Render]</c> section (created when missing); an existing key gets the new value.</summary>
    public static string WithRenderKeys(string ini, IReadOnlyList<(string Key, string Value)> keys) =>
        WithKeys(ini, keys.Select(k => ("Render", k.Key, k.Value)).ToList());

    /// <summary>True when the ini already cuts the picture with a Clip key above zero, so the layout must not cut it again.</summary>
    public static bool SetsClip(string ini) =>
        System.Text.RegularExpressions.Regex.IsMatch(ini, @"^[ \t]*Clip(Top|Bottom|Left|Right)[ \t]*=[ \t]*[1-9]",
            System.Text.RegularExpressions.RegexOptions.Multiline | System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    /// <summary>
    /// Sets keys in any section, for experiments with engine options that have no dedicated switch. A key that already exists in
    /// its section gets the new value (a duplicate would be ignored or win unpredictably), a missing key goes right after the
    /// section header, and a missing section is added at the end. The line ending of the input is kept.
    /// </summary>
    /// <exception cref="ArgumentException">A name or value is empty, has a line break, or could open a section or another key.</exception>
    public static string WithKeys(string ini, IReadOnlyList<(string Section, string Key, string Value)> keys)
    {
        foreach (var (section, key, value) in keys)
        {
            if (section.Length == 0 || key.Length == 0 || value.Length == 0 || section.AsSpan().IndexOfAny("[]\r\n") >= 0
                || key.AsSpan().IndexOfAny("[]=\r\n") >= 0 || value.AsSpan().IndexOfAny('\r', '\n') >= 0)
                throw new ArgumentException($"Invalid ini key {section}.{key}={value}.", nameof(keys));
        }
        if (keys.Count == 0) return ini;
        bool crlf = ini.Contains("\r\n");
        string text = ini.Replace("\r\n", "\n");
        foreach (var (section, key, value) in keys) text = SetKey(text, section, key, value);
        return crlf ? text.Replace("\n", "\r\n") : text;
    }

    private static string SetKey(string ini, string section, string key, string value)
    {
        var lines = ini.Split('\n').ToList();
        int head = lines.FindIndex(l => l.Trim().Equals($"[{section}]", StringComparison.OrdinalIgnoreCase));
        if (head < 0) return ini.TrimEnd('\n') + $"\n\n[{section}]\n{key} = {value}\n";
        int end = lines.FindIndex(head + 1, l => l.TrimStart().StartsWith('['));
        if (end < 0) end = lines.Count;
        for (int i = head + 1; i < end; i++)
        {
            int eq = lines[i].IndexOf('=');
            if (eq > 0 && lines[i][..eq].Trim().Equals(key, StringComparison.OrdinalIgnoreCase))
            {
                lines[i] = $"{key} = {value}";
                return string.Join('\n', lines);
            }
        }
        lines.Insert(head + 1, $"{key} = {value}");
        return string.Join('\n', lines);
    }

    private static void RejectLineBreaks(string value, string name)
    {
        if (value.AsSpan().IndexOfAny('\r', '\n') >= 0)
            throw new ArgumentException("Line breaks are not allowed.", name);
    }
}
