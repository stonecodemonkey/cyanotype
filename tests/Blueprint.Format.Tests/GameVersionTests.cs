namespace Blueprint.Format.Tests;

/// <summary>The version new things are stamped with (docs/small-functions.md §1): packing, info.json, the game's log.</summary>
[TestClass]
public sealed class GameVersionTests
{
    [TestMethod]
    public void PacksAsTheGameDoes()
    {
        // Every export of 2.1.28 on this machine carries 562954250223620 (docs/small-functions.md §3, results).
        var v = new GameVersion(2, 1, 28, 4);
        Assert.AreEqual(562954250223620L, v.Packed);
        Assert.AreEqual(v, GameVersion.Unpack(562954250223620L));
        Assert.AreEqual(Blueprint.DefaultVersion, new GameVersion(2, 0, 0, 0).Packed);
        Assert.AreEqual("2.1.28.4", v.ToString());
    }

    [TestMethod]
    public void TheReleaseComesFromInfoJson()
    {
        Assert.AreEqual(new GameVersion(2, 1, 28, 0), GameVersion.ParseRelease("2.1.28"));
        Assert.IsNull(GameVersion.ParseRelease("2.1"));
        Assert.IsNull(GameVersion.ParseRelease("2.1.x"));
        Assert.IsNull(GameVersion.ParseRelease(null));
    }

    [TestMethod]
    public void TheBuildComesFromTheLogsLastMapLineOfTheSameRelease()
    {
        var release = new GameVersion(2, 1, 28, 0);
        string log = """
              0.000 2026-12-26 12:00:00; Factorio 2.1.28 (build 84000, win64, steam, space-age)
              5.120 Loading map C:\Users\x\AppData\Roaming\Factorio\saves\a.zip: 1234 bytes.
              5.130 Info Scenario.cpp:204: Map version 2.1.27-2
             60.000 Info Scenario.cpp:204: Map version 2.1.28-4
            """;
        Assert.AreEqual(4, GameVersion.BuildFromLog(log, release));
        Assert.IsNull(GameVersion.BuildFromLog("  0.000 Factorio 2.1.28 (build 84000)", release));
        Assert.IsNull(GameVersion.BuildFromLog("Map version 2.1.27-2", release));
    }
}
