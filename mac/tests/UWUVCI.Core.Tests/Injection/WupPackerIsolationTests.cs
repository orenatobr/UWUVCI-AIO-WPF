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
}
