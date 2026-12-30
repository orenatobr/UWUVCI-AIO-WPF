using System.Reflection;
using System.Text.RegularExpressions;
using UWUVCI.Core.Compat;
using UWUVCI.Core.Injection;

namespace UWUVCI.Mac.Services;

/// <summary>Which libretro-thumbnails entry shows a game, from the list of file names shipped with the app.</summary>
public static partial class LibretroArt
{
    private static readonly Lazy<ILookup<string, (string Name, string Kinds)>> N64 = new(() => Load("libretro-n64.tsv"));
    private static readonly Lazy<ILookup<string, (string Name, string Kinds)>> Genesis = new(() => Load("libretro-genesis.tsv"));
    private static readonly Lazy<ILookup<string, (string Name, string Kinds)>> Nes = new(() => Load("libretro-nes.tsv"));
    private static readonly Lazy<ILookup<string, (string Name, string Kinds)>> Snes = new(() => Load("libretro-snes.tsv"));

    /// <summary>Retail games the ROM database writes differently from libretro (database, libretro).</summary>
    internal static readonly (string Database, string Libretro)[] Aliases =
    [
        ("Bakuretsu Muteki Bangai-O", "Bakuretsu Muteki Bangaioh"),
        ("Bass Hunter 64", "In-Fisherman - Bass Hunter 64"),
        ("Blast Dozer", "Blastdozer"),
        ("Bomberman Hero - Mirian Oujo wo Sukue!", "Bomberman Hero - Mirian Oujo o Sukue!"),
        ("Choro Q 64 II - Hacha Mecha Grand Prix Race", "Choro Q 64 2 - Hacha Mecha Grand Prix Race"),
        ("Chou Kuukan Night Pro Yakyuu King", "Chou Kuukan Nighter Pro Yakyuu King"),
        ("Chou Kuukan Night Pro Yakyuu King 2", "Chou Kuukan Nighter Pro Yakyuu King 2"),
        ("Chou Snobow Kids", "Chou Snobo Kids"),
        ("City-Tour GP - Zennihon GT Senshuken", "City-Tour GP - Zen-Nihon GT Senshuken"),
        ("Disney's Donald Duck - Goin' Quackers", "Donald Duck - Goin' Quackers"),
        ("Disney's Tarzan", "Tarzan"),
        ("Duke Nukem - ZER0 H0UR", "Duke Nukem - Zero Hour"),
        ("Elmo's Letter Adventure", "Sesame Street - Elmo's Letter Adventure"),
        ("Elmo's Number Journey", "Sesame Street - Elmo's Number Journey"),
        ("F-1 Pole Position 64", "F1 Pole Position 64"),
        ("FIFA - Road to World Cup 98 - World Cup heno Michi", "FIFA - Road to World Cup 98 - World Cup e no Michi"),
        ("Ganbare Goemon - Derodero Douchuu Obake Tenkomori", "Ganbare Goemon - Dero Dero Douchuu Obake Tenkomori"),
        ("Ganbare Goemon - Mononoke Sugoroku", "Goemon - Mononoke Sugoroku"),
        ("Getter Love!!", "Getter Love!! - Cho Renai Party Game Tanjou"),
        ("Ide Yousuke no Mahjong Juku", "Ide Yosuke no Mahjong Juku"),
        ("Jangou Simulation Mahjong Do 64", "Jangou Simulation Mahjong Dou 64"),
        ("Kira to Kaiketsu! 64 Tanteidan", "Kiratto Kaiketsu! 64 Tanteidan"),
        ("Kobe Bryant's NBA Courtside", "Kobe Bryant in NBA Courtside"),
        ("Let's Smash Tennis", "Let's Smash"),
        ("Looney Tunes - Duck Dodgers", "Duck Dodgers Starring Daffy Duck"),
        ("Nushi Tsuri 64", "Nushi Zuri 64"),
        ("Nushi Tsuri 64 - Shiokaze ni Notte", "Nushi Zuri 64 - Shiokaze ni Notte"),
        ("Olympic Hockey Nagano '98", "Olympic Hockey 98"),
        ("Pikachu Genki Dechu", "Pikachuu Genki de Chuu"),
        ("Pocket Monsters Snap", "Pokemon Snap"),
        ("Pocket Monsters Stadium", "Pokemon Stadium"),
        ("Pocket Monsters Stadium 2", "Pokemon Stadium 2"),
        ("Pocket Monsters Stadium Kin Gin", "Pokemon Stadium Kin Gin"),
        ("Puyo Puyo 4 - Puyo Puyo Party", "Puyo Puyoon Party"),
        ("Quake 64", "Quake"),
        ("Rakuga Kids", "Rakugakids"),
        ("Roadsters Trophy", "Roadsters"),
        ("Robot Ponkottsu 64 - 7tsu no Umi no Caramel", "Robot Poncots 64 - 7tsu no Umi no Caramel"),
        ("Rockman Dash", "Rockman Dash - Hagane no Boukenshin"),
        ("Sim City 2000", "SimCity 2000"),
        ("Snobow Kids", "Snobo Kids"),
        ("Space Station Silicon Valley", "SpaceStation Silicon Valley"),
        ("Super Mario 64 - Shindou Edition", "Super Mario 64"),
        ("Susume! Taisen Puzzle Dama Toukon! Marumata Chou", "Susume! Taisen Puzzle Dama - Toukon! Marutama Chou"),
        ("Tokisora Senshi Turok", "Jikuu Senshi Turok"),
        ("Transformers - Beast Wars Transmetal", "Transformers - Beast Wars Transmetals"),
        ("Uchhannanchan no Hono no Challenger - Denryu IraIra Bou", "Utchan Nanchan no Hono no Challenger - Denryuu Ira Ira Bou"),
        ("Vigilante 8 - 2nd Offence", "Vigilante 8 - 2nd Offense"),
        ("Wave Race 64", "Wave Race 64 - Kawasaki Jet Ski"),
        ("Wave Race 64 - Shindou Edition", "Wave Race 64 - Kawasaki Jet Ski"),
        ("Yakouchuu II - Satsujin Kouru", "Yakouchuu II - Satsujin Kouro"),
        ("Zool - Majou Tsukai Densetsu", "Zool - Majuu Tsukai Densetsu"),
    ];

    private static readonly Lazy<Dictionary<string, string>> AliasKeys =
        new(() => Aliases.ToDictionary(a => TitleKey(a.Database), a => TitleKey(a.Libretro)));

    /// <summary>
    /// The entry that has the wanted kind of picture: <c>b</c>ox art, <c>t</c>itle screen, <c>s</c>napshot
    /// or <c>l</c>ogo. The names are tried in order and the ROM's region is preferred.
    /// </summary>
    /// <param name="names">File, database and header names of the ROM, with or without dump tags.</param>
    /// <param name="region">"USA", "Europe" or "Japan".</param>
    /// <param name="kind">One of <c>b</c>, <c>t</c>, <c>s</c>, <c>l</c>.</param>
    /// <param name="console">NES, SNES, N64 or Genesis.</param>
    public static string? Find(IReadOnlyList<string> names, string region, char kind, GameConsole console = GameConsole.N64) =>
        names.Select(n => Matching(console switch { GameConsole.Genesis => Genesis.Value, GameConsole.Nes => Nes.Value, GameConsole.Snes => Snes.Value, _ => N64.Value }, TitleKey(n))
                .Where(e => e.Kinds.Contains(kind))
                .OrderBy(e => Unfinished().IsMatch(e.Name))
                // A file named after the dump wins over its revisions and other editions.
                .ThenBy(e => e.Name != n)
                .ThenBy(e => e.Name.Contains(region, StringComparison.Ordinal) ? 0
                    : e.Name.Contains("USA", StringComparison.Ordinal) ? 1
                    : e.Name.Contains("Europe", StringComparison.Ordinal) ? 2 : 3)
                .ThenBy(e => e.Name.Length).ThenBy(e => e.Name, StringComparer.Ordinal)
                .Select(e => e.Name)
                .FirstOrDefault())
            .FirstOrDefault(found => found is not null);

    private static IEnumerable<(string Name, string Kinds)> Matching(ILookup<string, (string Name, string Kinds)> index, string key) =>
        AliasKeys.Value.TryGetValue(key, out var other) ? index[key].Concat(index[other]) : index[key];

    // libretro writes "&" and other characters a file name cannot hold as "_".
    private static string TitleKey(string name) => CompatList.Key(Tags().Replace(name, " ").Replace(" _ ", " & "));

    private static ILookup<string, (string, string)> Load(string resource)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"Embedded {resource} is missing.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.TrimEnd('\r').Split('\t'))
            .Where(f => f.Length == 2)
            .ToLookup(f => TitleKey(f[0]), f => (f[0], f[1]));
    }

    [GeneratedRegex(@"\([^)]*\)|\[[^\]]*\]")]
    private static partial Regex Tags();

    [GeneratedRegex(@"\((Beta|Proto|Demo|Sample|Kiosk|Hack|Pirate|Aftermarket|Unl)\b")]
    private static partial Regex Unfinished();
}
