namespace Blueprint.GameData.Tests;

/// <summary>The shortcut bar's buttons and names from the game data (docs/toolbar-design.md §1, §2).</summary>
[TestClass]
public sealed class ShortcutTests
{
    private static Prototypes? _prototypes;

    private static Prototypes Load()
    {
        var dump = Prototypes.DefaultDumpPath;
        if (dump is null) Assert.Inconclusive("No prototype dump.");
        return _prototypes ??= Prototypes.Load(dump);
    }

    [TestMethod]
    public void TheBarsOrderIsTheGames()
    {
        string[] wanted = ["toggle-alt-mode", "undo", "redo", "copy", "cut", "paste", "give-deconstruction-planner",
            "give-upgrade-planner", "give-copper-wire", "give-green-wire", "give-red-wire"];
        var order = Load().Shortcuts.Select(s => s.Name).Where(wanted.Contains).ToList();
        CollectionAssert.AreEqual(wanted, order, "by order, copper before green where they tie");
        var decon = Load().Shortcuts.First(s => s.Name == "give-deconstruction-planner");
        Assert.AreEqual("red", decon.Style);
        Assert.AreEqual("shortcut.make-deconstruction-planner", decon.LocaleKey);
        Assert.AreEqual(56, decon.Icon!.Size);
    }

    [TestMethod]
    public void LocaleReadsSectionsAndTheKeybindFormat()
    {
        var locale = new GameLocale();
        locale.Read(["[shortcut]", "inline-keybind-format=__1__ (__2__)", "undo=Undo", "; a comment", "[controls]", "undo=Not this"]);
        Assert.AreEqual("Undo", locale.Get("shortcut.undo"));
        Assert.AreEqual("Not this", locale.Get("controls", "undo"));
        Assert.AreEqual("Undo (Ctrl+Z)", locale.WithKey("Undo", "Ctrl+Z"));
        Assert.AreEqual("Undo", locale.WithKey("Undo", null));
    }
}
