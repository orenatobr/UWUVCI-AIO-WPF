using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Xml.Linq;
using UWUVCI.Core.Injection;

namespace UWUVCI.Core.Emulator;

/// <summary>
/// The part of a title every bundled emulator shares: the emulator itself and the files the Wii U needs to install and start it. Nothing
/// comes from a Nintendo title: the boot movie is a second of black made for this app, and the boot sound is silence.
/// </summary>
internal static class EmulatorTitle
{
    private const int SoundSamples = 48_000; // one second at 48 kHz

    /// <summary>
    /// A ROM file name fit for the title and for the text files that name it: control characters (a line break would add a line of its own)
    /// and the characters the console's file systems reserve become <c>_</c>. A usual name is kept as it is, so its saves are still found.
    /// </summary>
    public static string SafeName(string name) =>
        string.Concat(name.Select(c => char.IsControl(c) || "\\/:*?\"<>|".Contains(c) ? '_' : c));

    /// <summary>Writes <c>code</c> and <c>meta</c> (without images) and an empty <c>content</c> under <paramref name="titleDir"/>.</summary>
    /// <param name="titleDir">Folder of the title, created.</param>
    /// <param name="rpx">File name of the emulator, also the embedded resource it is read from.</param>
    /// <param name="publisher">Publisher shown by the Wii U.</param>
    /// <param name="gameName">Name; <c>|</c> splits the two lines.</param>
    /// <param name="rom">The ROM, which decides the title id: a rebuild replaces the installed title and keeps its saves.</param>
    /// <returns>The <c>content</c> folder.</returns>
    public static string Create(string titleDir, string rpx, string publisher, string gameName, byte[] rom)
    {
        var code = Directory.CreateDirectory(Path.Combine(titleDir, "code")).FullName;
        var meta = Directory.CreateDirectory(Path.Combine(titleDir, "meta")).FullName;
        var content = Directory.CreateDirectory(Path.Combine(titleDir, "content")).FullName;

        File.WriteAllBytes(Path.Combine(code, rpx), Resource(rpx));
        File.WriteAllBytes(Path.Combine(code, "app.xml"), Resource("app.xml"));
        File.WriteAllText(Path.Combine(code, "cos.xml"), System.Text.Encoding.UTF8.GetString(Resource("cos.xml")).Replace("@RPX@", rpx));

        var metaXml = Path.Combine(meta, "meta.xml");
        File.WriteAllBytes(metaXml, Resource("meta.xml"));
        // Salted with the emulator's name, so it never takes the title id of an older Virtual Console inject of the same ROM.
        var salt = System.Text.Encoding.ASCII.GetBytes(rpx.Split('-', '.')[0] + "|");
        var seed = SHA256.HashData([.. salt, .. SHA256.HashData(rom)]);
        MetaXml.Apply(metaXml, Path.Combine(code, "app.xml"), gameName, new Random(BitConverter.ToInt32(seed)));
        var doc = XDocument.Load(metaXml);
        foreach (var e in doc.Root!.Elements().Where(e => e.Name.LocalName.StartsWith("publisher_", StringComparison.Ordinal)))
            e.Value = publisher;
        doc.Save(metaXml);

        // Without the movie the console refuses the title with error 157-1101.
        File.WriteAllBytes(Path.Combine(meta, "bootMovie.h264"), Resource("bootMovie.h264"));
        File.WriteAllBytes(Path.Combine(meta, "bootSound.btsnd"), SilentBootSound());
        return content;
    }

    // btsnd: target (2, TV and GamePad) and loop point, both big endian, then 16 bit stereo samples.
    private static byte[] SilentBootSound()
    {
        var sound = new byte[8 + SoundSamples * 4];
        BinaryPrimitives.WriteInt32BigEndian(sound, 2);
        return sound;
    }

    private static byte[] Resource(string name)
    {
        using var stream = typeof(EmulatorTitle).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"Embedded {name} is missing.");
        var bytes = new byte[stream.Length];
        stream.ReadExactly(bytes);
        return bytes;
    }
}
