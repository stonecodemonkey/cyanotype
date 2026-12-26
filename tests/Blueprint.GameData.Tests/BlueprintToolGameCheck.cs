using System.Text;
using System.Text.Json.Nodes;
using Blueprint.Format;

namespace Blueprint.GameData.Tests;

/// <summary>
/// The designer's side of the blueprint tool check (docs/blueprint-tool.md §8 step 5). Runs only when
/// BPD_BLUEPRINT_TOOL_CHECK names the results.txt of tools/blueprint-tool-check: it takes the game's SOURCE (the
/// session's full area, everything in), makes the designer's new blueprint from it with each run's filters, as Create
/// does (<see cref="BlueprintTool.Apply"/>, <see cref="BlueprintFilters.Take"/>, the default icons, <c>Encode</c>), and
/// writes pairs.txt beside it: "DESIGNER name string" and "GAME name string" for compare.py. The API has no Vehicles
/// flag (cars and spidertrons always go in), so its runs take Vehicles on; the window's own exports from the session
/// (tools/blueprint-tool-session, remembered.txt and leave-out.txt) add Vehicles off and the leave-outs by hand.
/// </summary>
[TestClass]
public sealed class BlueprintToolGameCheck
{
    private static readonly BlueprintFilterSet Api = BlueprintFilterSet.Defaults with { Vehicles = true };

    [TestMethod]
    public void MakeTheCheck()
    {
        string? file = Environment.GetEnvironmentVariable("BPD_BLUEPRINT_TOOL_CHECK");
        if (file is null) Assert.Inconclusive("Only for tools/blueprint-tool-check.");
        if (Prototypes.DefaultDumpPath is not { } dump) { Assert.Inconclusive("No prototype dump."); return; }
        var protos = Prototypes.Load(dump);
        var lines = File.ReadAllLines(file);
        string sourceText = lines.Single(l => l.StartsWith("SOURCE ", StringComparison.Ordinal))["SOURCE ".Length..];
        var holder = (JsonObject)BlueprintString.Decode(sourceText);

        var runs = new (string Name, BlueprintFilterSet Filters)[]
        {
            ("defaults", Api),
            ("no-modules", Api with { Modules = false, Trains = true }),
            ("no-fuel", Api with { Fuel = false, Trains = true }),
            ("no-names", Api with { StationNames = false, Trains = true }),
            ("tiles", Api with { Tiles = true }),
            ("trains", Api with { Trains = true }),
            ("no-entities", Api with { Entities = false }),
            ("no-entities-tiles", Api with { Entities = false, Tiles = true }),
        };
        var output = new StringBuilder();
        foreach (var (name, filters) in runs)
        {
            string game = lines.Single(l => l.StartsWith($"RUN {name} ", StringComparison.Ordinal))[$"RUN {name} ".Length..];
            output.AppendLine($"GAME {name} {game}");
            output.AppendLine($"DESIGNER {name} {Make(holder, filters, null, protos)}");
        }

        // The window's own exports from the session, over the same area built the same way.
        string session = Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(file)!)!, "bpd-blueprint-tool");
        string? Cursor(string caseFile, int n) =>
            File.Exists(Path.Combine(session, caseFile))
                ? File.ReadAllLines(Path.Combine(session, caseFile)).FirstOrDefault(l => l.StartsWith($"CURSOR {n} ", StringComparison.Ordinal))?[$"CURSOR {n} ".Length..]
                : null;
        void Window(string name, string? json, BlueprintFilterSet filters, params string[] leaveOut)
        {
            if (json is null) return;
            output.AppendLine($"GAME {name} {BlueprintString.Encode(JsonNode.Parse(json)!)}");
            output.AppendLine($"DESIGNER {name} {Make(holder, filters, leaveOut, protos)}");
        }
        Window("window-modules-vehicles-off", Cursor("remembered.txt", 1), BlueprintFilterSet.Defaults with { Modules = false });
        Window("window-shift-drag", Cursor("remembered.txt", 2), BlueprintFilterSet.Defaults);
        // leave-out: the chest and the assembler left out (the module click went with the assembler)
        Window("window-leave-out", Cursor("leave-out.txt", 1), BlueprintFilterSet.Defaults, "wooden-chest", "assembling-machine-3");

        string pairs = Path.Combine(Path.GetDirectoryName(file)!, "pairs.txt");
        File.WriteAllText(pairs, output.ToString());
        Console.WriteLine($"Wrote {pairs}");
    }

    /// <summary>The new blueprint as Create makes it: the whole source boxed, the filters and leave-outs applied.</summary>
    private static string Make(JsonObject holder, BlueprintFilterSet filters, string[]? leaveOut, Prototypes protos)
    {
        var source = new Format.Blueprint((JsonObject)holder["blueprint"]!.DeepClone());
        var left = new BlueprintLeaveOuts();
        foreach (var e in source.Entities)
            if (leaveOut?.Contains(e.Name) == true) left.Entities.Add(e.Json);
        var filtered = BlueprintTool.Apply(source, source.Entities, source.Tiles, filters, left, protos);
        var held = BlueprintFilters.Take(filtered);
        if (held.IsEmpty) return "(empty)";
        var icons = DefaultIcons.For(filtered.Entities.Select(e => e.Name), filtered.Tiles.Select(t => t.Name), protos)
            .Select((item, i) => new BlueprintIcon(i + 1, new SignalId("item", item))).ToList();
        int grid = held.Entities.Any(e => protos.Find(e.Name) is { PasteGrid: 2 }) ? 2 : 1;
        return held.Encode(icons, grid);
    }
}
