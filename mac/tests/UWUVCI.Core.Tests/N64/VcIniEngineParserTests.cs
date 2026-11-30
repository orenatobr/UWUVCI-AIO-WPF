using System.Text;
using UWUVCI.Core.N64;

namespace UWUVCI.Core.Tests.N64;

/// <summary>
/// Pins the reason the ini is written with CRLF. <see cref="EngineIni"/> follows the parser of the Wii U N64 VC engine
/// (VESSEL.rpx, 0x2003198) for numeric values: a number ends at the first character that is not a digit, that character is
/// consumed, and the parser then skips to the end of the line. With LF endings the character that ends the number is the LF, so the
/// next line is skipped as well.
/// </summary>
public class VcIniEngineParserTests
{
    [Fact]
    public void WithCrlfTheEngineReadsEveryKeyOfTheBanjoTooieIni()
    {
        var ini = VcIni.Build(new VcIniOptions("Banjo-Tooie", "US")
        {
            BackupType = BackupType.Eeprom, BackupSize = "2048", EepromInitValue = 255, RetraceByVsync = true, TrueBoot = true, Rumble = true,
        });

        var keys = EngineIni.Read(ini);

        Assert.Equal(
            ["BackupType=3", "BackupSize=2048", "EEROMInitValue=255", "RetraceByVsync=1", "TrueBoot=1", "Rumble=1"],
            keys);
    }

    [Fact]
    public void WithLfTheEngineWouldLoseEverySecondKey()
    {
        var ini = VcIni.Build(new VcIniOptions("Banjo-Tooie", "US")
        {
            BackupType = BackupType.Eeprom, BackupSize = "2048", EepromInitValue = 255, RetraceByVsync = true, TrueBoot = true, Rumble = true,
        }).Replace("\r\n", "\n");

        Assert.Equal(["BackupType=3", "EEROMInitValue=255", "TrueBoot=1"], EngineIni.Read(ini));
    }

    [Fact]
    public void ExtraSectionsAndEditedKeysAreCrlfToo()
    {
        var ini = VcIni.Build(new VcIniOptions("G", "US") { BackupSize = "512", ExtraSections = "[Input]\nStickModify = 2\n" });
        ini = VcIni.WithKeys(ini, [("RomOption", "UseTimer", "1"), ("Render", "CanvasWidth", "864"), ("Render", "CanvasHeight", "648")]);

        Assert.DoesNotContain("\n", ini.Replace("\r\n", string.Empty));
        Assert.Contains("RomOption.UseTimer=1", EngineIni.Read(ini, withSection: true));
        Assert.Contains("Render.CanvasWidth=864", EngineIni.Read(ini, withSection: true));
        Assert.Contains("Render.CanvasHeight=648", EngineIni.Read(ini, withSection: true));
        Assert.Contains("Input.StickModify=2", EngineIni.Read(ini, withSection: true));
    }

    /// <summary>The keys with a decimal value that the engine's state machine ends up with, in file order.</summary>
    private static class EngineIni
    {
        public static List<string> Read(string text, bool withSection = false)
        {
            var bytes = Encoding.ASCII.GetBytes(text);
            var result = new List<string>();
            string section = string.Empty;
            var key = new StringBuilder();
            long value = 0;
            bool haveDigits = false;
            var state = State.LineStart;
            bool inSection = false;

            foreach (byte c in bytes)
            {
                switch (state)
                {
                    case State.LineStart:
                        if (c is (byte)';' or (byte)'=') state = State.SkipLine;
                        else if (c == '[') { state = State.SectionName; section = string.Empty; inSection = true; }
                        else if (c is 9 or 10 or 13 or 32) { }
                        else if (!inSection) state = State.SkipLine;
                        else { key.Clear().Append((char)c); state = State.KeyName; }
                        break;
                    case State.SkipLine:
                        if (c is 10 or 13) state = State.LineStart;
                        break;
                    case State.SectionName:
                        if (c == ']') state = State.SkipLine; else section += (char)c;
                        break;
                    case State.KeyName:
                        if (c is 9 or 32) state = State.AfterKey;
                        else if (c is 10 or 13 or (byte)';') state = State.SkipLine;
                        else if (c == '=') { state = State.Value; value = 0; haveDigits = false; }
                        else key.Append((char)c);
                        break;
                    case State.AfterKey:
                        if (c is 10 or 13 or (byte)';') state = State.SkipLine;
                        else if (c == '=') { state = State.Value; value = 0; haveDigits = false; }
                        break;
                    case State.Value:
                        if (!haveDigits && c is 9 or 32) { }
                        else if (c is >= (byte)'0' and <= (byte)'9') { value = value * 10 + (c - '0'); haveDigits = true; }
                        else
                        {
                            if (haveDigits) result.Add(Format(withSection, section, key, value));
                            state = State.SkipLine;   // the character that ended the number is consumed here
                        }
                        break;
                }
            }
            if (state == State.Value && haveDigits) result.Add(Format(withSection, section, key, value));
            return result;
        }

        private static string Format(bool withSection, string section, StringBuilder key, long value) =>
            withSection ? $"{section}.{key}={value}" : $"{key}={value}";

        private enum State { LineStart, SkipLine, SectionName, KeyName, AfterKey, Value }
    }
}
