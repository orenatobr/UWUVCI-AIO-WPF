using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace UWUVCI_AIO_WPF.Classes
{
    /// <summary>
    /// Fills the 4:3 frame of an N64 inject: cuts the game's black border in the frame layout and, with the default ini,
    /// renders at 864 x 648. The per game data is the same file the macOS app embeds.
    /// </summary>
    internal static class N64Picture
    {
        private static readonly Lazy<Tuple<Dictionary<string, PictureClip>, HashSet<string>>> Table =
            new Lazy<Tuple<Dictionary<string, PictureClip>, HashSet<string>>>(Load);

        /// <summary>Applies layout and ini changes to a base that already holds the ROM and its ini.</summary>
        /// <param name="baseDir">Folder of the base, with content inside.</param>
        /// <param name="customIni">True when the user chose the ini; it is then left as it is.</param>
        /// <param name="widescreen">Stretch the picture to 16:9.</param>
        /// <param name="removeDarkFilter">Hide the darkening overlay.</param>
        public static void Apply(string baseDir, bool customIni, bool widescreen, bool removeDarkFilter)
        {
            string rom = Directory.GetFiles(Path.Combine(baseDir, "content", "rom"))[0];
            var code = new byte[4];
            using (var stream = File.OpenRead(rom))
            {
                stream.Seek(0x3B, SeekOrigin.Begin);
                stream.Read(code, 0, code.Length);
            }
            string gameCode = Encoding.ASCII.GetString(code);

            string iniPath = Path.Combine(baseDir, "content", "config", Path.GetFileName(rom) + ".ini");
            string ini = File.Exists(iniPath) ? File.ReadAllText(iniPath) : "";
            if (!customIni && !Table.Value.Item2.Contains(gameCode.Substring(0, 3)))
            {
                File.WriteAllText(iniPath, WithCanvas(ini));
            }

            // An ini that clips the picture itself frames it its own way; cutting the layout too would cut twice.
            bool clipsItself = Regex.IsMatch(ini, @"^[ \t]*Clip(Top|Bottom|Left|Right)[ \t]*=[ \t]*[1-9]",
                RegexOptions.Multiline | RegexOptions.IgnoreCase);
            PictureClip clip = default;
            if (!clipsItself && !Table.Value.Item1.TryGetValue(gameCode, out clip))
                clip = Table.Value.Item1["*"];

            string layout = Path.Combine(baseDir, "content", "FrameLayout.arc");
            if (!widescreen && !removeDarkFilter && (clip.IsEmpty || !File.Exists(layout)))
                return;
            byte[] archive = File.ReadAllBytes(layout);
            try
            {
                N64FrameLayoutPatcher.Apply(archive, widescreen, removeDarkFilter, clip);
            }
            catch (InvalidDataException) when (!clip.IsEmpty)
            {
                // A layout that cannot take the cut keeps its bars; what the user asked for is still applied.
                N64FrameLayoutPatcher.Apply(archive, widescreen, removeDarkFilter);
            }
            File.WriteAllBytes(layout, archive);
        }

        /// <summary>The ini with the 864 x 648 canvas in its Render section, replacing keys that are already there.</summary>
        /// <param name="ini">Ini text with any line ending.</param>
        /// <returns>The new text with CRLF endings; the engine reads only half of an LF file.</returns>
        public static string WithCanvas(string ini)
        {
            var lines = ini.Replace("\r\n", "\n").TrimEnd('\n').Split('\n').ToList();
            lines.RemoveAll(l => Regex.IsMatch(l, @"^\s*Canvas(Width|Height)\s*=", RegexOptions.IgnoreCase));
            int section = lines.FindIndex(l => l.Trim().Equals("[Render]", StringComparison.OrdinalIgnoreCase));
            if (section < 0)
            {
                lines.Add("");
                lines.Add("[Render]");
                section = lines.Count - 1;
            }
            lines.InsertRange(section + 1, new[] { "CanvasWidth = 864", "CanvasHeight = 648" });
            return string.Join("\r\n", lines).TrimStart('\r', '\n') + "\r\n";
        }

        private static Tuple<Dictionary<string, PictureClip>, HashSet<string>> Load()
        {
            var clips = new Dictionary<string, PictureClip>(StringComparer.Ordinal);
            var readBack = new HashSet<string>(StringComparer.Ordinal);
            using (var stream = typeof(N64Picture).Assembly.GetManifestResourceStream("n64-picture-clips.txt"))
            using (var reader = new StreamReader(stream ?? throw new InvalidOperationException("n64-picture-clips.txt is missing.")))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    var f = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (f.Length == 0 || f[0].StartsWith("#"))
                        continue;
                    if (f[0] == "640")
                    {
                        readBack.UnionWith(f.Skip(1));
                        continue;
                    }
                    int[] n = f.Skip(1).Select(v => int.Parse(v, CultureInfo.InvariantCulture)).ToArray();
                    clips.Add(f[0], new PictureClip(n[0], n[1], n[2], n[3]));
                }
            }
            return Tuple.Create(clips, readBack);
        }
    }
}
