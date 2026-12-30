using System.Text.Json;

namespace Blueprint.GameData.Tests;

/// <summary>
/// Every building with a fluid connection, facing each way, mirrored and not, as it is and flipped with H and V, without a
/// recipe and with each fluid recipe it makes: the designer's connections against the game's own (docs/pipe-network.md §3).
/// Skipped unless <c>BPD_PIPE_CHECK</c> names the results of <c>tools/pipe-network-probe</c>, which stay outside the repo.
/// </summary>
[TestClass]
public sealed class FluidPortGameCheck
{
    /// <summary>The flips the probe's lone building refuses for its place, not its kind: an offshore pump with no shore behind it.</summary>
    private static bool Refused(string name) => name == "offshore-pump";

    private static JsonElement[] States()
    {
        string? file = Environment.GetEnvironmentVariable("BPD_PIPE_CHECK");
        if (file is null) Assert.Inconclusive("BPD_PIPE_CHECK names no results.");
        // The probe's own made-up machine is in no dump: AltModeTests has its answers.
        return [.. JsonDocument.Parse(File.ReadAllText(file)).RootElement.GetProperty("flips").EnumerateArray()
            .Where(s => !Text(s, "name")!.StartsWith("bpd-", StringComparison.Ordinal))];
    }

    private static Prototypes Load()
    {
        if (Prototypes.DefaultDumpPath is not { } dump) { Assert.Inconclusive("No prototype dump."); return null!; }
        return Prototypes.Load(dump);
    }

    private static string? Text(JsonElement e, string key) => e.TryGetProperty(key, out var v) ? v.GetString() : null;

    private static string Case(JsonElement s) =>
        $"{Text(s, "name")} / {Text(s, "recipe") ?? "no recipe"} from {s.GetProperty("from")}{(s.GetProperty("from_mirror").GetBoolean() ? " mirrored" : "")} {Text(s, "how")}";

    private static void Report(List<string> wrong, int checkedCount)
    {
        Console.WriteLine($"{checkedCount} checked, {wrong.Count} differ");
        foreach (string w in wrong.Take(60)) Console.WriteLine(w);
        Assert.IsTrue(checkedCount > 0);
        Assert.AreEqual(0, wrong.Count, string.Join("\n", wrong.Take(12)));
    }

    [TestMethod]
    public void HAndVTurnAndMirrorEachBuildingAsTheGameDoes()
    {
        var states = States();
        var prototypes = Load();
        var wrong = new List<string>();
        int n = 0;
        foreach (var s in states.Where(s => Text(s, "how") != "" && !Refused(Text(s, "name")!)))
        {
            var info = prototypes.Find(Text(s, "name")!)!;
            var got = Flipping.Flip(info, s.GetProperty("asked").GetInt32(), s.GetProperty("asked_mirror").GetBoolean(), Text(s, "recipe") is not null, Text(s, "how") == "h");
            var game = (s.GetProperty("direction").GetInt32(), s.GetProperty("mirror").GetBoolean());
            n++;
            if (got != game) wrong.Add($"{Case(s)}: designer {got}, game {game}");
        }
        Report(wrong, n);
    }

    [TestMethod]
    public void EachConnectionIsWhereTheGameHasIt() => Compare(fluids: false);

    [TestMethod]
    public void EachConnectionCarriesTheFluidTheGameGivesIt() => Compare(fluids: true);

    private static void Compare(bool fluids)
    {
        var states = States();
        var prototypes = Load();
        var wrong = new List<string>();
        int n = 0;
        foreach (var s in states)
        {
            var info = prototypes.Find(Text(s, "name")!)!;
            string? made = Text(s, "recipe");
            if (fluids && made is null) continue;
            var recipe = prototypes.FluidsOf(made);
            var designer = (info.Ports ?? []).Where(p => !p.JoinsBy.Contains(FluidPort.Heat) && p.Opens(info.PortsNeedFluidRecipe, recipe)).Select(p =>
            {
                var (x, y, way) = p.Place(s.GetProperty("direction").GetInt32(), s.GetProperty("mirror").GetBoolean());
                return Line(x, y, way, fluids ? recipe?.FluidFor(p.Flow, p.Rank, p.Boxes) : null);
            }).Order(StringComparer.Ordinal);
            var game = (s.GetProperty("ports") is { ValueKind: JsonValueKind.Array } ports ? ports.EnumerateArray().ToArray() : [])
                .Where(p => Text(p, "type") == "normal").Select(p =>
            {
                double dx = p.GetProperty("dx").GetDouble(), dy = p.GetProperty("dy").GetDouble();
                int way = dy < 0 ? 0 : dx > 0 ? 1 : dy > 0 ? 2 : 3;
                return Line(p.GetProperty("x").GetDouble(), p.GetProperty("y").GetDouble(), way, fluids ? Text(p, "fluid") : null);
            }).Order(StringComparer.Ordinal);
            string a = string.Join("  ", designer), b = string.Join("  ", game);
            n++;
            if (a != b) wrong.Add($"{Case(s)}:\n   designer {a}\n   game     {b}");
        }
        Report(wrong, n);
    }

    private static string Line(double x, double y, int way, string? fluid) =>
        FormattableString.Invariant($"{x + 0.0:0.##},{y + 0.0:0.##}:{"NESW"[way]}{(fluid is null ? "" : " " + fluid)}").Replace("-0,", "0,");
}
