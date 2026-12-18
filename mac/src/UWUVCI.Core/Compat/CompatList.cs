// Shared with the WPF app (C# 8), so no file scoped namespace, records or implicit usings.
#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace UWUVCI.Core.Compat
{
    /// <summary>What the UWUVCI compatibility list says about a game. 0 to 2 are the list's own values.</summary>
    public enum CompatStatus
    {
        /// <summary>No report for this game.</summary>
        Unlisted = -1,
        /// <summary>Every report says it does not work.</summary>
        Broken = 0,
        /// <summary>Runs with problems.</summary>
        Issues = 1,
        /// <summary>Works.</summary>
        Working = 2,
    }

    /// <summary>A base title that the list reports the game running on.</summary>
    public sealed class CompatBase
    {
        internal CompatBase(string name, string region, CompatStatus status, int reports, string note)
        {
            Name = name;
            Region = region;
            Status = status;
            Reports = reports;
            Note = note;
        }

        /// <summary>Base game name as the list writes it.</summary>
        public string Name { get; }

        /// <summary>US, EU, JP, or empty when the list does not say.</summary>
        public string Region { get; }

        /// <summary>Best reported result on this base.</summary>
        public CompatStatus Status { get; }

        /// <summary>Number of reports that it runs.</summary>
        public int Reports { get; }

        /// <summary>Note of the best report, or empty.</summary>
        public string Note { get; }

        /// <summary>Text for the user, such as "Mario Golf (US)".</summary>
        public string DisplayName => Region.Length == 0 ? Name : $"{Name} ({Region})";
    }

    /// <summary>The answer for one ROM.</summary>
    public sealed class CompatResult
    {
        internal CompatResult(CompatStatus status, IReadOnlyList<CompatBase> bases, bool unplayable = false)
        {
            Status = status;
            Bases = bases;
            Unplayable = unplayable;
        }

        /// <summary>Best reported result.</summary>
        public CompatStatus Status { get; }

        /// <summary>Bases it runs on, best first.</summary>
        public IReadOnlyList<CompatBase> Bases { get; }

        /// <summary>
        /// True when the best reports run it "with issues" but every one of them says it is unplayable or does not work
        /// (Diddy Kong Racing: "somewhat playable but unplayable"), which is as good as broken.
        /// </summary>
        public bool Unplayable { get; }

        /// <summary>True when the game must not be injected.</summary>
        public bool IsBlocked => Status == CompatStatus.Broken || Unplayable;
    }

    /// <summary>One console's list from github.com/UWUVCI-PRIME/UWUVCI-Compatibility.</summary>
    public sealed class CompatList
    {
        private const string Source = "https://raw.githubusercontent.com/UWUVCI-PRIME/UWUVCI-Compatibility/main/";

        private static readonly ConcurrentDictionary<string, CompatList> Lists = new ConcurrentDictionary<string, CompatList>();

        private static readonly Regex Field = new Regex(
            "\"(game_region|base_name|base_region|status|notes)\"\\s*:\\s*(?:\"((?:\\\\.|[^\"\\\\])*)\"|(\\d+))",
            RegexOptions.Compiled);

        private static readonly Regex DeclaresUnplayable = new Regex(
            @"\bun-?playable\b|\bnot playable\b|\bisn.?t playable\b|\b(does not|doesn.?t) work\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex Title = new Regex("^\\s*:\\s*\"((?:\\\\.|[^\"\\\\])*)\"", RegexOptions.Compiled);

        // Retail games the list writes differently from the ROM databases.
        private static readonly Dictionary<string, string> Aliases = new[]
        {
            ("Air Boarder 64", "Airboarder 64"), ("Armorines Project Swarm", "Armorines - Project S.W.A.R.M."),
            ("Bakuretsu Muteki Bangaioh", "Bakuretsu Muteki Bangai-O"), ("Beetle Adventures Racing", "Beetle Adventure Racing!"),
            ("Bomberman: The Second attack", "Bomberman 64 - The Second Attack!"), ("Clayfighter 63 1/3", "Clay Fighter 63 1-3"),
            ("Clayfighter 63 1/3 - Sculptor's Cut", "Clay Fighter - Sculptor's Cut"), ("Duke Nuken 64", "Duke Nukem 64"),
            ("Duke Nuken Zero Hour", "Duke Nukem - ZER0 H0UR"), ("Extreme G 2", "Extreme-G XG2"),
            ("Fighter's Destiny 2", "Fighter Destiny 2"), ("GT64 - Championship Edition", "GT 64 - Championship Edition"),
            ("Ganbare Goemon 1 - Neo Momoyama Bakufu no Odori", "Ganbare Goemon - Neo Momoyama Bakufu no Odori"),
            ("Ganbare Goemon 2 - Derodero Douchuu Obake Tenkomori", "Ganbare Goemon - Derodero Douchuu Obake Tenkomori"),
            ("Ganbare Goemon 3 - Mononoke Sugoroku", "Ganbare Goemon - Mononoke Sugoroku"), ("Megaman 64", "Mega Man 64"),
            ("Pocket Monsters Stadium Kin Gin (Pokémon Stadium 2)", "Pocket Monsters Stadium Kin Gin"),
            ("Puyo Puyo 4: Puyo Puyo~n Party", "Puyo Puyo 4 - Puyo Puyo Party"), ("Rayman 2", "Rayman 2 - The Great Escape"),
            ("Ridge Racer 64", "RR64 - Ridge Racer 64"), ("Rush 2 - Extreme Racing", "Rush 2 - Extreme Racing USA"),
            ("Shadowman", "Shadow Man"), ("Spider-Man 2000", "Spider-Man"), ("Superman 64", "Superman"),
            ("Tarzan", "Disney's Tarzan"), ("Tony Hawk Pro Skater", "Tony Hawk's Pro Skater"),
            ("Tony Hawk Pro Skater 2", "Tony Hawk's Pro Skater 2"),
            ("Transformers - Beast Wars Transmetals", "Transformers - Beast Wars Transmetal"),
            ("Vigilante 8 Second Offense", "Vigilante 8 - 2nd Offense"),
            ("Virtual Pro Wrestling 2: Ōdō Keishō", "Virtual Pro Wrestling 2 - Oudou Keishou"),
        }.ToDictionary(a => Key(a.Item1), a => Key(a.Item2));

        private sealed class Row
        {
            public string Game = "", GameRegion = "", BaseName = "", BaseRegion = "", Note = "";
            public CompatStatus Status;
        }

        private readonly ILookup<string, Row> _rows;

        private CompatList(List<Row> rows)
        {
            Count = rows.Count;
            _rows = rows.ToLookup(r => r.Game);
        }

        /// <summary>Number of reports.</summary>
        public int Count { get; }

        /// <summary>The list for a console ("N64", "GBA", ...): the copy shipped with the app, or a newer download.</summary>
        public static CompatList For(string console) =>
            Lists.GetOrAdd(console.ToUpperInvariant(), c =>
            {
                using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(c + "Compat.json");
                if (stream is null) return new CompatList(new List<Row>());
                using var reader = new StreamReader(stream, Encoding.UTF8);
                return Parse(reader.ReadToEnd());
            });

        /// <summary>Replaces the console's list with the current one online. Keeps what it has when that fails.</summary>
        public static async Task RefreshAsync(string console)
        {
            var c = console.ToUpperInvariant();
            try
            {
                using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10), MaxResponseContentBufferSize = 4 << 20 };
                var json = await http.GetStringAsync(Source + c + "Compat.json").ConfigureAwait(false);
                Lists[c] = Newer(For(c), json);
            }
            catch (Exception e) when (e is HttpRequestException || e is TaskCanceledException)
            {
                // Offline: the shipped copy is good enough.
            }
        }

        /// <summary>The downloaded list, unless it lost more than half of the reports (an error page, a truncated file).</summary>
        public static CompatList Newer(CompatList current, string fetched)
        {
            var next = Parse(fetched);
            return next.Count > 0 && next.Count >= current.Count / 2 ? next : current;
        }

        /// <summary>
        /// Reads the list. Lenient on purpose: it looks for the fields rather than parsing JSON, because upstream
        /// files are edited by hand and one of them does not parse.
        /// </summary>
        public static CompatList Parse(string json)
        {
            var rows = new List<Row>();
            foreach (var chunk in json.Split(new[] { "\"game_name\"" }, StringSplitOptions.None).Skip(1))
            {
                var title = Title.Match(chunk);
                if (!title.Success) continue;
                var f = new Dictionary<string, string>();
                foreach (Match m in Field.Matches(chunk))
                {
                    var name = m.Groups[1].Value;
                    if (!f.ContainsKey(name)) f[name] = m.Groups[2].Success ? Unescape(m.Groups[2].Value) : m.Groups[3].Value;
                }
                if (!f.TryGetValue("status", out var s) || !int.TryParse(s, out var status) || status < 0 || status > 2) continue;
                string Get(string k) => f.TryGetValue(k, out var v) ? v.Trim() : "";
                var key = Key(Unescape(title.Groups[1].Value));
                rows.Add(new Row
                {
                    Game = Aliases.TryGetValue(key, out var alias) ? alias : key,
                    GameRegion = Get("game_region"),
                    BaseName = Regex.Replace(Get("base_name"), " (US|USA|EU|EUR|JP|JPN)$", ""),
                    BaseRegion = Region(Get("base_region")),
                    Note = Get("notes") == "None" ? "" : Get("notes"),
                    Status = (CompatStatus)status,
                });
            }
            return new CompatList(rows);
        }

        /// <summary>
        /// Looks a ROM up by the first of its names that has reports, preferring reports for its region.
        /// Names are ROM database names, file names or header titles; their (tags) and [tags] are ignored.
        /// </summary>
        public CompatResult Find(IEnumerable<string> names, string? region)
        {
            foreach (var name in names)
            {
                var key = Key(Regex.Replace(name, @"\([^)]*\)|\[[^\]]*\]", " "));
                var all = _rows[key].ToList();
                if (key.Length == 0 || all.Count == 0) continue;
                var here = all.Where(r => r.GameRegion.Split('/').Any(g => Region(g) == region)).ToList();
                if (here.Count > 0) all = here;
                var bases = all.Where(r => r.Status > CompatStatus.Broken && r.BaseName.Length > 0)
                    .GroupBy(r => (Key(r.BaseName), r.BaseRegion))
                    .Select(g =>
                    {
                        var best = g.OrderByDescending(r => r.Status).First();
                        return new CompatBase(best.BaseName, best.BaseRegion, best.Status, g.Count(), best.Note);
                    })
                    .OrderByDescending(b => b.Status).ThenByDescending(b => b.Reports)
                    .ThenByDescending(b => b.Region == region).ThenBy(b => b.Name, StringComparer.Ordinal)
                    .ToList();
                var best = all.Max(r => r.Status);
                bool unplayable = best == CompatStatus.Issues && all.Where(r => r.Status == best).All(r => DeclaresUnplayable.IsMatch(r.Note));
                return new CompatResult(best, bases, unplayable);
            }
            return new CompatResult(CompatStatus.Unlisted, new List<CompatBase>());
        }

        /// <summary>
        /// The base to preselect among those the app offers: the best result first, then one that is already
        /// usable without typing a key, then the list's own order. Null when the app offers none of them.
        /// </summary>
        public static T? Pick<T>(IReadOnlyList<CompatBase> bases, IEnumerable<T> offered,
            Func<T, string> name, Func<T, string> region, Func<T, bool> ready) where T : class
        {
            var all = offered.ToList();
            return bases
                .SelectMany((b, rank) => all
                    .Where(o => Matches(b, name(o), region(o)))
                    .Select(o => (Base: b, Rank: rank, Offered: o)))
                .OrderByDescending(x => x.Base.Status).ThenByDescending(x => ready(x.Offered)).ThenBy(x => x.Rank)
                .Select(x => x.Offered)
                .FirstOrDefault();
        }

        /// <summary>Region tag of a ROM file name such as "Game (Europe)" or "Game (U) [!]", or null.</summary>
        public static string? RegionFromName(string name)
        {
            var m = Regex.Match(name, @"\((USA|U|JU|Europe|E|Japan|J)\b");
            return !m.Success ? null : m.Groups[1].Value[0] switch { 'E' => "EU", 'U' => "US", _ => m.Groups[1].Value == "JU" ? "US" : "JP" };
        }

        // The list writes "DK64" and "Donkey Kong 64 / Mario Golf" as base names.
        private static bool Matches(CompatBase b, string name, string region) =>
            (b.Region.Length == 0 || b.Region == region)
            && b.Name.Split('/').Select(n => Key(n.Trim()))
                .Any(k => (k == "dk64" || k == "donkey kong" ? Key("Donkey Kong 64") : k) == Key(name));

        private static string Region(string s) => s.Trim().ToUpperInvariant() switch
        {
            "USA" => "US",
            "US" => "US",
            "EUR" => "EU",
            "EU" => "EU",
            "JPN" => "JP",
            "JAP" => "JP",
            "JP" => "JP",
            _ => "",
        };

        /// <summary>Words of a name, sorted, so "Legend of Zelda, The - X" equals "The Legend of Zelda: X".</summary>
        /// <summary>A title reduced to its words, so differently punctuated spellings of one game compare equal.</summary>
        public static string Key(string name)
        {
            var sb = new StringBuilder();
            foreach (var c in name.Normalize(NormalizationForm.FormKD))
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark && c != '\'' && c != '’')
                    sb.Append(c == '&' ? " and " : char.ToLowerInvariant(c).ToString());
            var words = Regex.Matches(sb.ToString(), "[a-z0-9]+").Cast<Match>().Select(m => m.Value)
                .Where(w => w != "the").OrderBy(w => w, StringComparer.Ordinal);
            return string.Join(" ", words);
        }

        private static string Unescape(string s)
        {
            try { return Regex.Unescape(s); }
            catch (ArgumentException) { return s; }
        }
    }
}
