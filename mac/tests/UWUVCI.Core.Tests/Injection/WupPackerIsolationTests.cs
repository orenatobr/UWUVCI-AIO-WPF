using System.Buffers.Binary;
using System.Security.Cryptography;
using UWUVCI.Core.Injection;

namespace UWUVCI.Core.Tests.Injection;

/// <summary>Tests that move the process working directory run alone.</summary>
[CollectionDefinition(nameof(WorkingDirectory), DisableParallelization = true)]
public class WorkingDirectory;

[Collection(nameof(WorkingDirectory))]
public class WupPackerIsolationTests
{
    // An app opened from Finder runs in "/", where a relative "tmp" is the system's /tmp.
    [Fact]
    public void Pack_LeavesTheCallersTmpFolderAlone_AndPrintsNoKey()
    {
        const string key = "0123456789abcdef0123456789abcdef";
        using var b = new TestBase();
        var caller = Directory.CreateTempSubdirectory();
        var previous = Directory.GetCurrentDirectory();
        var console = Console.Out;
        using var printed = new StringWriter();
        try
        {
            var tmp = Directory.CreateDirectory(Path.Combine(caller.FullName, "tmp"));
            var keep = Path.Combine(tmp.FullName, "keep.txt");
            File.WriteAllText(keep, "someone else's file");
            Directory.SetCurrentDirectory(caller.FullName);
            Console.SetOut(printed);

            WupPacker.Pack(b.Root.FullName, "out", key);

            Assert.True(File.Exists(keep), "the packer deleted a file in the caller's tmp folder");
            Assert.True(File.Exists(Path.Combine(caller.FullName, "out", "title.tmd")));
            Assert.DoesNotContain(key, printed.ToString(), StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            Console.SetOut(console);
            Directory.SetCurrentDirectory(previous);
            caller.Delete(true);
        }
    }

    // Installed over the same title, the console keeps the old file table (seen on a console with WUP Installer GX2), so every
    // package needs a higher title version and content ids of its own.
    [Fact]
    public void Pack_GivesEveryPackageAHigherVersionAndItsOwnContentIds()
    {
        using var b = new TestBase();
        var output = Directory.CreateTempSubdirectory();
        try
        {
            var key = new string('0', 32);
            var first = Path.Combine(output.FullName, "first");
            var later = Path.Combine(output.FullName, "later");

            WupPacker.Pack(b.Root.FullName, first, key, new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc));
            var one = ReadTmd(first);
            WupPacker.Pack(b.Root.FullName, later, key, new DateTime(2030, 6, 1, 0, 0, 0, DateTimeKind.Utc)); // past a signed 16 bits
            var two = ReadTmd(later);

            Assert.Equal(24, one.Version);
            Assert.Equal(38_688, two.Version);
            Assert.Empty(one.Ids.Intersect(two.Ids));
            var app = File.ReadAllText(Path.Combine(b.Root.FullName, "code", "app.xml"));
            var meta = File.ReadAllText(Path.Combine(b.Root.FullName, "meta", "meta.xml"));
            Assert.Contains(">9720</title_version>", app);
            Assert.Contains(">38688</title_version>", meta);
        }
        finally
        {
            output.Delete(true);
        }
    }

    // Reads the version and content ids, checking what the console checks: the files are there and both hashes of the TMD hold.
    private static (int Version, uint[] Ids) ReadTmd(string package)
    {
        var tmd = File.ReadAllBytes(Path.Combine(package, "title.tmd"));
        var count = BinaryPrimitives.ReadUInt16BigEndian(tmd.AsSpan(0x1DE));
        var ids = Enumerable.Range(0, count).Select(i => BinaryPrimitives.ReadUInt32BigEndian(tmd.AsSpan(0xB04 + 0x30 * i))).ToArray();

        for (var i = 0; i < count; i++)
        {
            Assert.Equal(i, (int)(ids[i] & 0xFF));
            Assert.True(File.Exists(Path.Combine(package, $"{ids[i]:x8}.app")), $"content {i} has no file");
        }
        var hashed = Directory.GetFiles(package, "*.h3").Select(f => Path.GetFileNameWithoutExtension(f)).ToArray();
        Assert.NotEmpty(hashed);
        Assert.All(hashed, name => Assert.Contains(Convert.ToUInt32(name, 16), ids));

        Assert.Equal(SHA256.HashData(tmd.AsSpan(0xB04, 0x30 * count)), tmd.AsSpan(0x208, 32).ToArray());
        Assert.Equal(SHA256.HashData(tmd.AsSpan(0x204, 64 * 0x24)), tmd.AsSpan(0x1E4, 32).ToArray());
        return (BinaryPrimitives.ReadUInt16BigEndian(tmd.AsSpan(0x1DC)), ids);
    }
}
