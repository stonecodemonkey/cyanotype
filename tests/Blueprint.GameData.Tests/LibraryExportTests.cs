using Blueprint.GameData;

namespace Blueprint.GameData.Tests;

[TestClass]
public sealed class LibraryExportTests
{
    [TestMethod]
    public void TheScenarioWritesItsOwnFolderAndThisRunsToken()
    {
        string lua = LibraryExport.Scenario("ABC123");
        StringAssert.Contains(lua, "local TOKEN = \"ABC123\"");
        StringAssert.Contains(lua, "local OUT = \"blueprint-designer-export/\"");
        StringAssert.Contains(lua, "helpers.write_file(OUT .. \"done.txt\", TOKEN, false)");
        Assert.IsTrue(lua.IndexOf("library.txt", StringComparison.Ordinal) < lua.IndexOf("\"done.txt\"", StringComparison.Ordinal), "done.txt is written last");
        Assert.IsFalse(lua.Contains("{{"), "no template left");
    }

    [TestMethod]
    public void ItsFoldersAreTheDesignersOwn()
    {
        Assert.AreEqual(Path.Combine("U", "scenarios", "blueprint-designer-export"), LibraryExport.ScenarioFolder("U"));
        Assert.AreEqual(Path.Combine("U", "script-output", "blueprint-designer-export"), LibraryExport.OutputFolder("U"));
    }
}
