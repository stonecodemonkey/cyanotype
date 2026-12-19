using System.Text.Json;
using Blueprint.GameData;

namespace Blueprint.GameData.Tests;

/// <summary>These run against the real install and prototype dump on the developer's machine.</summary>
[TestClass]
public sealed class GameDataTests
{
    private static Prototypes? _prototypes;
    private static FactorioInstall? _install;

    [ClassInitialize]
    public static void Load(TestContext _)
    {
        _install = FactorioInstall.Find();
        if (Prototypes.DefaultDumpPath is { } dump)
            _prototypes = Prototypes.Load(dump);
    }

    private static Prototypes Protos => _prototypes ?? throw new AssertInconclusiveException("No prototype dump at " + string.Join(" or ", Prototypes.DumpCandidates));
    private static FactorioInstall Install => _install ?? throw new AssertInconclusiveException("Factorio not found in the Steam libraries.");

    [TestMethod]
    public void FindsTheSteamInstall()
    {
        Assert.IsTrue(FactorioInstall.IsInstall(Install.InstallPath));
        Assert.IsTrue(Install.HasSpaceAge);
    }

    [TestMethod]
    public void ParsesLibraryFolders()
    {
        string vdf = """
            "libraryfolders"
            {
                "0" { "path"  "C:\\Program Files (x86)\\Steam"  "label" "" }
                "1" { "path"  "D:\\Games\\SteamLibrary" }
            }
            """;
        CollectionAssert.AreEqual(
            new[] { @"C:\Program Files (x86)\Steam", @"D:\Games\SteamLibrary" },
            FactorioInstall.ParseLibraryFolders(vdf).ToArray());
    }

    [TestMethod]
    public void EveryPlaceableEntityHasABoxAndAnIcon()
    {
        Assert.IsGreaterThan(130, Protos.Placeable.Count);
        foreach (var e in Protos.Placeable)
            Assert.IsNotEmpty(e.Icon, $"{e.Name} has no icon");
    }

    [TestMethod]
    public void KnowsCommonEntities()
    {
        var pipe = Protos.Find("pipe")!;
        Assert.AreEqual("pipe", pipe.Type);
        Assert.AreEqual(0.58, pipe.CollisionBox.Width, 1e-9);
        Assert.AreEqual("__base__/graphics/icons/pipe.png", pipe.Icon[0].Path);
        Assert.AreEqual(64, pipe.Icon[0].Size);

        var assembler = Protos.Find("assembling-machine-1")!;
        Assert.AreEqual("assembling-machine", assembler.Type);
        Assert.AreEqual(2.4, assembler.CollisionBox.Width, 1e-9);
        Assert.IsTrue(assembler.Placeable);

        Assert.IsTrue(Protos.Find("straight-rail")!.Placeable, "rails come from the rail planner");
        Assert.IsTrue(Protos.Find("biochamber")!.Placeable);
        Assert.IsNull(Protos.Find("no-such-entity"));
    }

    [TestMethod]
    public void TechnologiesAndRecipesAreNotEntities()
    {
        // "radar" is an entity, an item, a recipe and a technology: the entity must win.
        Assert.AreEqual("radar", Protos.Find("radar")!.Type);
        Assert.AreEqual("inserter", Protos.Find("inserter")!.Type);
    }

    [TestMethod]
    public void IconPathsResolveToFiles()
    {
        int missing = 0;
        foreach (var e in Protos.Placeable)
        {
            using var s = Install.Open(e.Icon[0].Path);
            if (s is null) { missing++; Console.WriteLine("missing " + e.Icon[0].Path); }
        }
        Assert.AreEqual(0, missing);
        Assert.IsNotNull(Install.ResolveFile("__space-age__/graphics/icons/biochamber.png"));
    }

    [TestMethod]
    public void BadGamePathsResolveToNothing()
    {
        Assert.IsNull(Install.Open("base/graphics/icons/pipe.png"));
        Assert.IsNull(Install.Open("__base__/../../secret.txt"));
        Assert.IsNull(Install.Open("__not-a-mod-xyz__/a.png"));
        Assert.IsNull(Install.Open("__base__/graphics/icons/does-not-exist.png"));
    }

    [TestMethod]
    public void ReadsEveryBoxShape()
    {
        foreach (string json in new[]
                 {
                     "[[-1.2,-0.5],[1.2,0.5]]",
                     """[{"x":-1.2,"y":-0.5},{"x":1.2,"y":0.5}]""",
                     """{"left_top":{"x":-1.2,"y":-0.5},"right_bottom":[1.2,0.5]}""",
                 })
        {
            Assert.IsTrue(Prototypes.TryReadBox(JsonDocument.Parse(json).RootElement, out var box), json);
            Assert.AreEqual(new Box(-1.2, -0.5, 1.2, 0.5), box, json);
        }
    }
}
