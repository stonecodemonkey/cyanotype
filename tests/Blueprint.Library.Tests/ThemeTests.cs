using System.Xml.Linq;

namespace Blueprint.Library.Tests;

/// <summary>
/// The two themes' palettes (docs/theme.md §4): Cyanotype.xaml must define every key Palette.xaml (the MonolithTheme,
/// Dark) defines, and no other, so a palette swapped at run time leaves no control without its brush. The App isn't
/// referenced here; the files are found by walking up to the solution's folder.
/// </summary>
[TestClass]
public sealed class ThemeTests
{
    private static string ThemeFolder()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            string theme = Path.Combine(dir.FullName, "src", "Blueprint.App", "Theme");
            if (File.Exists(Path.Combine(dir.FullName, "src", "BlueprintDesigner.sln")) && Directory.Exists(theme)) return theme;
        }
        throw new AssertFailedException("The repo's src/Blueprint.App/Theme folder wasn't found above " + AppContext.BaseDirectory);
    }

    private static List<string> Keys(string file)
    {
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        return XDocument.Load(Path.Combine(ThemeFolder(), file)).Root!.Elements()
            .Select(e => (string?)e.Attribute(x + "Key")).OfType<string>().OrderBy(k => k, StringComparer.Ordinal).ToList();
    }

    [TestMethod]
    public void BothPalettesHaveTheSameKeys()
    {
        var dark = Keys("Palette.xaml");
        var cyanotype = Keys("Cyanotype.xaml");
        Assert.AreEqual(16, dark.Count, "the MonolithTheme's palette has 16 brushes");
        CollectionAssert.AreEqual(dark, cyanotype);
    }
}
