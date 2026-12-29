using System.Security.Cryptography;

namespace UWUVCI.Core.Nes;

/// <summary>A NES ROM image in the iNES format (.nes).</summary>
public static class NesRom
{
    private const int Header = 16;
    private const int PrgBank = 16 * 1024;

    /// <summary>SHA-256 of the ROM without its iNES header, which differs between dumps of one game, in lower case hex.</summary>
    /// <exception cref="InvalidDataException">No iNES header, or less than one bank of program behind it.</exception>
    public static string Hash(byte[] file)
    {
        if (file.Length < Header + PrgBank || !file.AsSpan(0, 4).SequenceEqual("NES\u001a"u8))
            throw new InvalidDataException("This is not a NES ROM.");
        return Convert.ToHexStringLower(SHA256.HashData(file.AsSpan(Header)));
    }
}
