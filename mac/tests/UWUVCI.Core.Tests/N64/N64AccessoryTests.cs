using UWUVCI.Core.N64;

namespace UWUVCI.Core.Tests.N64;

/// <summary>Accessory and Expansion Pak chosen from the game, with no switch to set.</summary>
public class N64AccessoryTests
{
    private static string Ini(uint crc1, uint crc2, string code = "NXXE", bool? pak = null)
    {
        var game = N64GameDatabase.Find(crc1, crc2) ?? throw new InvalidOperationException("not in db");
        return VcIni.Build(N64Profiles.For(game, new RomHeader(crc1, crc2, "T", code), pak));
    }

    // The engine plugs one accessory per controller, Rumble first and also when the ini asks for neither.
    [Theory]
    [InlineData(0x3E5055B6u, 0x2E92DA52u, "MemPak = 1")] // Mario Kart 64: cartridge save, Controller Pak only (ghosts)
    [InlineData(0x492F4B61u, 0x04E5146Au, "MemPak = 1")] // Wave Race 64: the same
    [InlineData(0x7F43E701u, 0x536328D1u, "Rumble = 1")] // Top Gear Rally (E): both, progress on the cartridge
    [InlineData(0x62269B3Du, 0xFE11B1E8u, "MemPak = 1")] // Top Gear Rally (U): no cartridge save
    [InlineData(0xEC58EABFu, 0xAD7C7169u, "Rumble = 1")] // Donkey Kong 64: Rumble only
    [InlineData(0x49088A11u, 0x6494957Eu, "MemPak = 1")] // Turok 2: both, but saves only on the pak
    public void Accessory_FollowsWhatTheGameSupports(uint crc1, uint crc2, string expected)
    {
        var ini = Ini(crc1, crc2);
        Assert.Contains(expected, ini);
        Assert.DoesNotContain(expected.StartsWith("Mem", StringComparison.Ordinal) ? "Rumble" : "MemPak", ini);
    }

    [Theory]
    [InlineData(0xB30ED978u, 0x3003C9F9u, "CFZE")] // F-Zero X, US
    [InlineData(0xB30ED978u, 0x3003C9F9u, "CFZP")] // another region of a listed game
    public void GamesThePublishedInisRunWithFourMegabytes_HaveTheExpansionPakOff(uint crc1, uint crc2, string code) =>
        Assert.Contains("RamSize = 0x400000", Ini(crc1, crc2, code));

    [Theory]
    [InlineData(0xEC58EABFu, 0xAD7C7169u, "NDOE")] // Donkey Kong 64 needs the pak
    [InlineData(0x3E5055B6u, 0x2E92DA52u, "NKTE")]
    public void EveryOtherGame_KeepsTheEngineDefaultOfEightMegabytes(uint crc1, uint crc2, string code) =>
        Assert.DoesNotContain("RamSize", Ini(crc1, crc2, code));

    [Fact]
    public void AnUnknownRom_WithAListedCode_KeepsTheDefault() =>
        Assert.Null(N64Profiles.For(null, new RomHeader(1, 2, "HACK", "CFZE"), null).ExpansionPak);

    [Fact]
    public void TurningThePakOff_IsWrittenToTheIni() =>
        Assert.Contains("RamSize = 0x400000", Ini(0xEC58EABFu, 0xAD7C7169u, "NDOE", pak: false));
}
