using System.Globalization;

namespace Blueprint.Library.Tests;

/// <summary>Captures' names (docs/capture.md §2).</summary>
[TestClass]
public sealed class CaptureFileTests
{
    private static readonly DateTime Time = new(2027, 1, 2, 6, 15, 30);

    [TestMethod]
    [DataRow("Sulfur Miner", "Sulfur Miner 2027-01-02 06.15.30")]
    [DataRow("Iron: 1/2 <fast>", "Iron 1 2 fast 2027-01-02 06.15.30")]
    [DataRow("", "Blueprint 2027-01-02 06.15.30")]
    [DataRow(null, "Blueprint 2027-01-02 06.15.30")]
    public void TheNameAndTheTime(string? blueprint, string expected) => Assert.AreEqual(expected, CaptureFile.Name(blueprint, Time));

    [TestMethod]
    public void TheYearIsTheSameInEveryCalendar()
    {
        var before = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("th-TH"); // its own calendar says 2570
            Assert.AreEqual("A 2027-01-02 06.15.30", CaptureFile.Name("A", Time));
        }
        finally { CultureInfo.CurrentCulture = before; }
    }

    [TestMethod]
    public void TakenTwiceInASecond()
    {
        string folder = Directory.CreateTempSubdirectory("capture").FullName;
        try
        {
            string name = CaptureFile.Name("A", Time), first = Library.UniquePath(folder, name, ".png");
            File.WriteAllText(first, "");
            Assert.AreEqual(Path.Combine(folder, name + " (2).png"), Library.UniquePath(folder, name, ".png"));
        }
        finally { Directory.Delete(folder, recursive: true); }
    }
}
