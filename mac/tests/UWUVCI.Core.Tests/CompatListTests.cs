using UWUVCI.Core.Compat;

namespace UWUVCI.Core.Tests;

public class CompatListTests
{
    private static string Row(string game, string region, string baseName, string baseRegion, int status) =>
        $$"""{"game_name":"{{game}}","game_region":"{{region}}","base_name":"{{baseName}}","base_region":"{{baseRegion}}","status":{{status}},"notes":"None"}""";

    private static CompatList List(params string[] rows) => CompatList.Parse($$"""{"compatibility":[{{string.Join(",", rows)}}]}""");

    private static readonly (string Name, string Region)[] Offered = [("Donkey Kong 64", "EU"), ("Donkey Kong 64", "US"), ("Mario Golf", "US")];

    private static (string, string)? Pick(CompatResult r, Func<(string Name, string Region), bool>? ready = null)
    {
        var offered = Offered.Select(o => Tuple.Create(o.Name, o.Region)).ToList();
        var t = CompatList.Pick(r.Bases, offered, o => o.Item1, o => o.Item2, o => ready?.Invoke((o.Item1, o.Item2)) ?? false);
        return t is null ? null : (t.Item1, t.Item2);
    }

    [Fact]
    public void OneWorkingReport_BeatsABrokenOneOnTheSameBase()
    {
        var r = List(Row("F-Zero X", "USA", "Mario Golf", "USA", 0), Row("F-Zero X", "USA", "Mario Golf", "USA", 2))
            .Find(["F-ZERO X (U) [!]"], "US");
        Assert.Equal(CompatStatus.Working, r.Status);
        Assert.Equal("Mario Golf (US)", Assert.Single(r.Bases).DisplayName);
    }

    [Fact]
    public void OnlyBrokenReports_Block_EvenForAnotherRegion()
    {
        var list = List(Row("Conker's Bad Fur Day", "USA", "Mario Golf", "USA", 0));
        Assert.True(list.Find(["Conkers Bad Fur Day (Europe)"], "EU").IsBlocked);
        Assert.True(list.Find(["Conker's Bad Fur Day (E) [!]"], null).IsBlocked);
    }

    [Fact]
    public void TheRomRegion_WinsOverOtherRegions()
    {
        var list = List(Row("Goldeneye 007", "USA", "Mario Golf", "USA", 0), Row("Goldeneye 007", "JAP", "Mario Golf", "USA", 1));
        Assert.Equal(CompatStatus.Issues, list.Find(["GoldenEye 007 (J) [!]"], "JP").Status);
        Assert.True(list.Find(["GoldenEye 007 (U) [!]"], "US").IsBlocked);
    }

    [Theory]
    [InlineData("Mario Party 2 (U) [!]")]
    [InlineData("Some Homebrew")]
    public void AGameWithNoReport_IsUnlisted(string rom)
    {
        var r = List(Row("Mario Party", "USA", "Mario Golf", "USA", 0)).Find([rom], "US");
        Assert.Equal(CompatStatus.Unlisted, r.Status);
        Assert.False(r.IsBlocked);
    }

    [Fact]
    public void AVariantReport_DoesNotBlockTheRetailGame()
    {
        var list = List(Row("40 Winks (Proto)", "EUR", "Mario Golf", "USA", 0));
        Assert.False(list.Find(["40 Winks (E)"], "EU").IsBlocked);
    }

    [Theory]
    [InlineData("The Legend of Zelda: Majora's Mask", "Legend of Zelda, The - Majora's Mask (E) (M4) [!]")]
    [InlineData("Superman 64", "Superman (U) [!]")]
    [InlineData("Ridge Racer 64", "RR64 - Ridge Racer 64 (U) [!]")]
    public void DocumentNames_MatchRomDatabaseNames(string doc, string rom) =>
        Assert.Equal(CompatStatus.Working, List(Row(doc, "USA", "Mario Golf", "USA", 2)).Find([rom], "US").Status);

    [Fact]
    public void Pick_PrefersWorkingThenOfferedThenReady()
    {
        var r = List(
            Row("G", "USA", "Mario Party 2", "USA", 2), Row("G", "USA", "Mario Party 2", "USA", 2),
            Row("G", "USA", "DK64", "EUR", 2), Row("G", "USA", "Donkey Kong 64 / Mario Golf", "USA", 2),
            Row("G", "USA", "Mario Golf", "USA", 1)).Find(["G"], "US");
        Assert.Equal("Mario Party 2 (US)", r.Bases[0].DisplayName);
        Assert.Equal(("Donkey Kong 64", "US"), Pick(r));
        Assert.Equal(("Donkey Kong 64", "EU"), Pick(r, o => o.Region == "EU"));
    }

    [Fact]
    public void BrokenUpstreamJson_StillReadsEveryGame()
    {
        // Upstream NESCompat.json has two objects run together like this.
        var list = CompatList.Parse("""
            {"compatibility":[{"game_name":"Jordan Vs. Bird","game_region":"USA","base_name":"A","base_name":"B",
            "base_region":"USA","status":1,"notes":"Freezes \"early\"" "game_name":"Kid Icarus","game_region":"USA",
            "base_name":"A","base_region":"USA","status":0,"notes":"None"}]}
            """);
        Assert.Equal(2, list.Count);
        Assert.Equal("Freezes \"early\"", list.Find(["Jordan vs Bird"], "US").Bases[0].Note);
        Assert.True(list.Find(["Kid Icarus"], "US").IsBlocked);
    }

    [Theory]
    [InlineData("Game (Europe) (En,Fr)", "EU")]
    [InlineData("Game (USA)", "US")]
    [InlineData("Game (U) [!]", "US")]
    [InlineData("Game (J)", "JP")]
    [InlineData("Game (Japan, USA)", "JP")]
    [InlineData("game", null)]
    public void RegionFromName_ReadsTheFileNameTag(string name, string? region) => Assert.Equal(region, CompatList.RegionFromName(name));

    [Theory]
    [InlineData("<html>rate limited</html>")]
    [InlineData("")]
    public void Newer_KeepsTheShippedListWhenTheDownloadIsNotAList(string fetched)
    {
        var shipped = List(Row("G", "USA", "A", "USA", 2), Row("H", "USA", "A", "USA", 2));
        Assert.Same(shipped, CompatList.Newer(shipped, fetched));
    }

    [Theory]
    [InlineData("Legend of Zelda, The - Majora's Mask (E) (M4) [!]", "EU", CompatStatus.Working, "Mario Golf (US)")]
    [InlineData("F-ZERO X (U) [!]", "US", CompatStatus.Working, "Mario Golf (US)")]
    [InlineData("Conker's Bad Fur Day (E) [!]", "EU", CompatStatus.Broken, null)]
    public void TheShippedN64List_GivesTheDocumentedAnswer(string rom, string region, CompatStatus status, string? best)
    {
        var r = CompatList.For("N64").Find([rom], region);
        Assert.Equal(status, r.Status);
        Assert.Equal(best, r.Bases.FirstOrDefault()?.DisplayName);
    }
}
