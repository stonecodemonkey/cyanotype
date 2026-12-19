namespace Blueprint.GameData.Tests;

/// <summary>Reading the user's Factorio as the game itself does: where its files are, its version, its mods, and stale game data.</summary>
[TestClass]
public sealed class GameCheckTests
{
    private string _root = "";

    [TestInitialize]
    public void Make()
    {
        _root = Path.Combine(Path.GetTempPath(), "bpd-gamecheck-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(_root, "Factorio", "data", "base"));
        Directory.CreateDirectory(Path.Combine(_root, "AppData"));
    }

    [TestCleanup]
    public void Remove() => Directory.Delete(_root, recursive: true);

    private string Install => Path.Combine(_root, "Factorio");
    private string AppData => Path.Combine(_root, "AppData");

    [TestMethod]
    public void AnInstallerInstallKeepsItsFilesInAppData()
    {
        File.WriteAllText(Path.Combine(Install, "config-path.cfg"),
            "config-path=__PATH__system-write-data__/config\nuse-system-read-write-data-directories=true\n");
        Assert.AreEqual(Path.Combine(AppData, "Factorio"), GameCheck.UserDataOf(Install, AppData));
    }

    [TestMethod]
    public void AZipInstallKeepsItsFilesBesideItself()
    {
        File.WriteAllText(Path.Combine(Install, "config-path.cfg"),
            "config-path=__PATH__system-write-data__/config\nuse-system-read-write-data-directories=false\n");
        Assert.AreEqual(Install, GameCheck.UserDataOf(Install, AppData));
    }

    [TestMethod]
    public void ConfigIniCanMoveTheFiles()
    {
        File.WriteAllText(Path.Combine(Install, "config-path.cfg"), "config-path=__PATH__system-write-data__/config\n");
        string config = Path.Combine(AppData, "Factorio", "config");
        Directory.CreateDirectory(config);
        File.WriteAllText(Path.Combine(config, "config.ini"),
            "; version=13\n[path]\nread-data=__PATH__system-read-data__\nwrite-data=" + Path.Combine(_root, "Elsewhere").Replace('\\', '/') + "\n[general]\nlocale=auto\n");
        Assert.AreEqual(Path.Combine(_root, "Elsewhere"), GameCheck.UserDataOf(Install, AppData));
    }

    [TestMethod]
    public void VersionAndModsAreRead()
    {
        File.WriteAllText(Path.Combine(Install, "data", "base", "info.json"), """{"name":"base","version":"2.1.25"}""");
        Assert.AreEqual("2.1.25", GameCheck.Version(Install));
        string mods = Path.Combine(AppData, "Factorio", "mods");
        Directory.CreateDirectory(mods);
        File.WriteAllText(Path.Combine(mods, "mod-list.json"),
            """{"mods":[{"name":"base","enabled":true},{"name":"off","enabled":false},{"name":"space-age","enabled":true}]}""");
        CollectionAssert.AreEqual(new[] { "base", "space-age" }, GameCheck.EnabledMods(Path.Combine(AppData, "Factorio")).ToList());
    }

    [TestMethod]
    public void GameDataOlderThanTheModsIsStale()
    {
        string user = Path.Combine(AppData, "Factorio");
        Directory.CreateDirectory(Path.Combine(user, "script-output"));
        Directory.CreateDirectory(Path.Combine(user, "mods"));
        Assert.IsNull(GameCheck.Dump(Install, user).Path, "no game data yet");
        string dump = GameCheck.DumpPathOf(user);
        File.WriteAllText(dump, "{}");
        File.SetLastWriteTime(dump, DateTime.Now.AddHours(-2));
        string list = Path.Combine(user, "mods", "mod-list.json");
        File.WriteAllText(list, """{"mods":[{"name":"base","enabled":true},{"name":"my-mod","enabled":true}]}""");
        // The game rewrites the list every time it closes: its date alone means nothing.
        Assert.IsNull(GameCheck.Dump(Install, user).StaleBecause);
        // A mod in a folder whose prototypes changed after the dump.
        string mod = Path.Combine(user, "mods", "my-mod");
        Directory.CreateDirectory(mod);
        File.WriteAllText(Path.Combine(mod, "control.lua"), "-- runtime only");
        Assert.IsNull(GameCheck.Dump(Install, user).StaleBecause, "control.lua makes no prototypes");
        File.WriteAllText(Path.Combine(mod, "data.lua"), "-- prototypes");
        StringAssert.Contains(GameCheck.Dump(Install, user).StaleBecause, "my-mod");
        File.SetLastWriteTime(Path.Combine(mod, "data.lua"), DateTime.Now.AddHours(-3));
        // A mod turned off since the dump was last read.
        var recorded = (File.GetLastWriteTime(dump), GameCheck.ModsFingerprint(user));
        Assert.IsNull(GameCheck.Dump(Install, user, recorded).StaleBecause);
        File.WriteAllText(list, """{"mods":[{"name":"base","enabled":true},{"name":"my-mod","enabled":false}]}""");
        StringAssert.Contains(GameCheck.Dump(Install, user, recorded).StaleBecause, "turned on or off");
    }

    [TestMethod]
    public void ThisMachinesGameIsFound()
    {
        var install = FactorioInstall.Find();
        if (install is null)
        {
            Assert.Inconclusive("No Factorio here.");
            return;
        }
        Assert.IsNotNull(GameCheck.Version(install.InstallPath));
        Assert.IsTrue(Directory.Exists(install.UserDataPath), install.UserDataPath);
    }
}
