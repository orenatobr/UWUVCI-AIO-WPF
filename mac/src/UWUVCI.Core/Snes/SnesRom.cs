using System.Security.Cryptography;

namespace UWUVCI.Core.Snes;

/// <summary>A SNES ROM image (.sfc or .smc).</summary>
public static class SnesRom
{
    private const int Bank = 0x8000;
    private const int CopierHeader = 512;

    /// <summary>SHA-256 of the ROM without a copier header, in lower case hex.</summary>
    /// <exception cref="InvalidDataException">Not a whole number of 32 KiB banks, with or without a 512 byte header.</exception>
    public static string Hash(byte[] file)
    {
        var header = file.Length % Bank == CopierHeader ? CopierHeader : 0;
        if (file.Length - header < Bank || (file.Length - header) % Bank != 0)
            throw new InvalidDataException("This is not a SNES ROM.");
        return Convert.ToHexStringLower(SHA256.HashData(file.AsSpan(header)));
    }
}
