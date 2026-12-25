using System.Text.Json.Nodes;

namespace Blueprint.Format;

/// <summary>
/// One change to a blueprint, undoable. Undo brings back the same JSON, not just the same look:
/// the same objects, keys in the same order, in the same places in their arrays.
/// </summary>
public interface IEdit
{
    /// <summary>What it did, for the status bar ("Placed 3 buildings").</summary>
    string Description { get; }
    void Do(Blueprint blueprint);
    void Undo(Blueprint blueprint);
}

/// <summary>
/// A blueprint's edits, for undo and redo. Edits are made through <see cref="Apply"/>. Edits made
/// between <see cref="BeginGroup"/> and <see cref="EndGroup"/> (a drag, a sweep while deleting)
/// become one step of undo, as the game undoes a dragged line at once.
/// </summary>
public sealed class EditHistory(Blueprint blueprint)
{
    private readonly List<IEdit> _done = [];
    private readonly List<IEdit> _undone = [];
    private int? _groupFrom;    // where the open group starts in _done, or null

    public Blueprint Blueprint { get; } = blueprint;

    public bool CanUndo => _done.Count > 0;
    public bool CanRedo => _undone.Count > 0;

    /// <summary>What Undo would take back (the last step), or null.</summary>
    public IEdit? NextUndo => _done.Count > 0 ? _done[^1] : null;

    /// <summary>What Redo would make again, or null.</summary>
    public IEdit? NextRedo => _undone.Count > 0 ? _undone[^1] : null;

    /// <summary>Whether the blueprint differs from when it was opened or last saved (as far as edits go).</summary>
    public bool IsDirty => _done.Count != _savedAt || _savedEdit != (_done.Count > 0 ? _done[^1] : null);

    private int _savedAt;
    private IEdit? _savedEdit;

    /// <summary>Raised after every apply, undo and redo.</summary>
    public event Action<IEdit>? Changed;

    /// <summary>
    /// What follows each forward step, never an undo or redo (docs/blueprint-setup.md §3.3: default icons):
    /// <see cref="IStepFollower.Before"/> runs before a step starts and <see cref="IStepFollower.After"/> once it is
    /// done, and the edit it returns joins the same step of undo. A step is one edit applied outside a group, or a
    /// whole group, followed once at <see cref="EndGroup"/>.
    /// </summary>
    public IStepFollower? Follower { get; set; }

    private object? _groupState;

    public void Apply(IEdit edit)
    {
        object? state = Grouping ? null : Follower?.Before(Blueprint, edit);
        edit.Do(Blueprint);
        if (!Grouping && Follower?.After(Blueprint, state, edit) is { } extra)
        {
            extra.Do(Blueprint);
            edit = new CombinedEdit(edit.Description, edit, extra);
        }
        _done.Add(edit);
        _undone.Clear();
        Changed?.Invoke(edit);
    }

    /// <summary>Whether a group is open.</summary>
    public bool Grouping => _groupFrom is not null;

    /// <summary>Starts a group: the edits applied until <see cref="EndGroup"/> undo as one (closes any open one first).</summary>
    public void BeginGroup()
    {
        EndGroup();
        _groupState = Follower?.Before(Blueprint, null);
        _groupFrom = _done.Count;
    }

    /// <summary>
    /// Closes the open group. Two or more edits in it become one <see cref="CombinedEdit"/>, described
    /// by <see cref="Summarize"/>, which is returned; one edit stays as it is, and null is returned then,
    /// or when there was nothing in it.
    /// </summary>
    public IEdit? EndGroup()
    {
        if (_groupFrom is not { } from) return null;
        _groupFrom = null;
        if (_done.Count > from && Follower?.After(Blueprint, _groupState, null) is { } extra)
        {
            extra.Do(Blueprint);
            _done.Add(extra);
            Changed?.Invoke(extra);
        }
        _groupState = null;
        int count = _done.Count - from;
        if (count < 2) return null;
        bool saved = !IsDirty;
        var parts = _done.GetRange(from, count);
        _done.RemoveRange(from, count);
        var group = new CombinedEdit(Summarize(parts), [.. parts]);
        _done.Add(group);
        if (saved) MarkSaved(); // saved after its last edit: the group is what was saved
        return group;
    }

    /// <summary>
    /// What several edits did, for the status bar: "Placed 12 transport-belt", "Removed 3 buildings",
    /// "Laid 40 foundation", joined when there is more than one kind.
    /// </summary>
    public static string Summarize(IEnumerable<IEdit> edits)
    {
        var placed = new List<string>();
        var removed = new List<string>();
        var laid = new List<string>();
        void Walk(IEdit edit)
        {
            switch (edit)
            {
                case CombinedEdit c: foreach (var e in c.Edits) Walk(e); break;
                case AddEntities a: placed.AddRange(a.Added.Select(AddEntities.Name)); break;
                case RemoveEntities r: removed.AddRange(r.Removed.Select(AddEntities.Name)); break;
                case SetTiles t: laid.AddRange(t.Laid); break;
            }
        }
        var list = edits.ToList();
        foreach (var e in list) Walk(e);
        static string? Part(string verb, List<string> names, string many)
        {
            if (names.Count == 0) return null;
            var kinds = names.Distinct().ToList();
            return names.Count == 1 ? $"{verb} {names[0]}"
                : kinds.Count == 1 ? $"{verb} {names.Count} {kinds[0]}"
                : $"{verb} {names.Count} {many}";
        }
        var parts = new[] { Part("Placed", placed, "buildings"), Part("removed", removed, "buildings"), Part("laid", laid, "tiles") }
            .Where(p => p is not null).Select(p => p!).ToList();
        if (parts.Count == 0) return list.Count > 0 ? list[^1].Description : "Nothing";
        string text = string.Join(", ", parts);
        return char.ToUpperInvariant(text[0]) + text[1..];
    }

    public IEdit? Undo()
    {
        EndGroup();
        if (_done.Count == 0) return null;
        var edit = _done[^1];
        _done.RemoveAt(_done.Count - 1);
        edit.Undo(Blueprint);
        _undone.Add(edit);
        Changed?.Invoke(edit);
        return edit;
    }

    public IEdit? Redo()
    {
        EndGroup();
        if (_undone.Count == 0) return null;
        var edit = _undone[^1];
        _undone.RemoveAt(_undone.Count - 1);
        edit.Do(Blueprint);
        _done.Add(edit);
        Changed?.Invoke(edit);
        return edit;
    }

    /// <summary>Marks the blueprint as saved as it is now.</summary>
    public void MarkSaved()
    {
        _savedAt = _done.Count;
        _savedEdit = _done.Count > 0 ? _done[^1] : null;
    }
}

/// <summary>
/// Follows each forward step of an <see cref="EditHistory"/> (§3.3's default icons). <paramref name="edit"/> is the
/// step's edit, or null for a group.
/// </summary>
public interface IStepFollower
{
    /// <summary>Looks at the blueprint before a step; what it returns is handed to <see cref="After"/>.</summary>
    object? Before(Blueprint blueprint, IEdit? edit);

    /// <summary>After the step: an edit to make in the same step, or null.</summary>
    IEdit? After(Blueprint blueprint, object? before, IEdit? edit);
}

/// <summary>
/// Buildings to add: their JSON (positions relative to the place they're put at) and the wires
/// among them, by their numbers in <see cref="Entities"/>. A copied selection, or one building in hand.
/// </summary>
public sealed record Fragment(IReadOnlyList<JsonObject> Entities, IReadOnlyList<BlueprintWire> Wires, IReadOnlyList<JsonObject>? Schedules = null,
    IReadOnlyList<JsonObject>? Stock = null);

/// <summary>
/// The route plans of a blueprint (<c>schedules</c>, m4-design-space §4): each tied to its hubs (or locomotives) by
/// entity number in <c>locomotives</c>. They follow the buildings: copied with them, renumbered with them, and
/// dropped with the last of them.
/// </summary>
public static class Schedules
{
    /// <summary>The plans with at least one of the given buildings, keeping only those buildings in each.</summary>
    public static List<JsonObject> Of(JsonObject blueprint, IReadOnlySet<int> numbers)
    {
        var list = new List<JsonObject>();
        if (blueprint["schedules"] is not JsonArray schedules) return list;
        foreach (var s in schedules.OfType<JsonObject>())
        {
            if (s["locomotives"] is not JsonArray l) continue;
            var kept = l.Where(n => numbers.Contains(Int(n))).Select(n => Int(n)).ToList();
            if (kept.Count == 0) continue;
            var copy = (JsonObject)s.DeepClone();
            copy["locomotives"] = new JsonArray(kept.Select(n => (JsonNode)n).ToArray());
            list.Add(copy);
        }
        return list;
    }

    /// <summary>A copy of a plan with its buildings renumbered; null when none of them is in <paramref name="numbers"/>.</summary>
    public static JsonObject? Renumbered(JsonObject schedule, IReadOnlyDictionary<int, int> numbers)
    {
        if (schedule["locomotives"] is not JsonArray l) return null;
        var mapped = l.Select(n => Int(n)).Where(numbers.ContainsKey).Select(n => numbers[n]).ToList();
        if (mapped.Count == 0) return null;
        var copy = (JsonObject)schedule.DeepClone();
        copy["locomotives"] = new JsonArray(mapped.Select(n => (JsonNode)n).ToArray());
        return copy;
    }

    internal static int Int(JsonNode? node) => node is JsonValue v && v.TryGetValue(out int n) ? n : 0;
}

/// <summary>
/// Gives a building's route plans to another number (fast replace: the new building takes the plan), so removing
/// the old one doesn't drop it. Undo gives them back.
/// </summary>
public sealed class RenumberSchedules(int from, int to) : IEdit
{
    public string Description => "Kept the route plan";

    public void Do(Blueprint blueprint) => Swap(blueprint, from, to);

    public void Undo(Blueprint blueprint) => Swap(blueprint, to, from);

    private static void Swap(Blueprint blueprint, int a, int b)
    {
        if (blueprint.Json["schedules"] is not JsonArray schedules) return;
        foreach (var s in schedules.OfType<JsonObject>())
            if (s["locomotives"] is JsonArray l)
                for (int i = 0; i < l.Count; i++)
                    if (Schedules.Int(l[i]) == a) l[i] = b;
    }
}

/// <summary>Adds buildings, with fresh entity numbers, and the wires among them.</summary>
public sealed class AddEntities : IEdit
{
    private readonly List<JsonObject> _added = [];
    private readonly List<JsonArray> _wires = [];
    private readonly List<JsonObject> _schedules = [];
    private readonly List<JsonObject> _stock = [];
    private bool _madeEntities, _madeWires, _madeSchedules, _madeStock;

    /// <summary>Copies of <paramref name="fragment"/>'s buildings, moved by (dx, dy). The fragment isn't changed.</summary>
    public AddEntities(Blueprint blueprint, Fragment fragment, double dx = 0, double dy = 0)
    {
        int next = blueprint.NextEntityNumber();
        var numbers = new Dictionary<int, int>();
        foreach (var source in fragment.Entities)
        {
            var copy = (JsonObject)source.DeepClone();
            int old = copy["entity_number"] is JsonValue v && v.TryGetValue(out int n) ? n : 0;
            numbers[old] = next;
            copy["entity_number"] = next++;
            var entity = new BlueprintEntity(copy);
            if (dx != 0) entity.X += dx;
            if (dy != 0) entity.Y += dy;
            _added.Add(copy);
        }
        foreach (var w in fragment.Wires)
            if (numbers.TryGetValue(w.Entity1, out int a) && numbers.TryGetValue(w.Entity2, out int b))
                _wires.Add(new JsonArray(a, w.Connector1, b, w.Connector2));
        foreach (var s in fragment.Schedules ?? [])
            if (Schedules.Renumbered(s, numbers) is { } plan) _schedules.Add(plan);
        foreach (var r in fragment.Stock ?? [])
            if (Trains.Renumbered(r, numbers) is { } record) _stock.Add(record);
        Description = _added.Count == 1 ? $"Placed {Name(_added[0])}" : $"Placed {_added.Count} buildings";
    }

    public string Description { get; }

    /// <summary>The added buildings' JSON (they're in the blueprint while done).</summary>
    public IReadOnlyList<JsonObject> Added => _added;

    public void Do(Blueprint blueprint)
    {
        _madeEntities = blueprint.Json["entities"] is not JsonArray;
        var entities = blueprint.EntitiesArray();
        foreach (var e in _added) entities.Add(e);
        if (_wires.Count > 0)
        {
            _madeWires = blueprint.Json["wires"] is not JsonArray;
            var wires = blueprint.WiresArray();
            foreach (var w in _wires) wires.Add(w);
        }
        if (_schedules.Count > 0)
        {
            _madeSchedules = blueprint.Json["schedules"] is not JsonArray;
            var schedules = blueprint.SchedulesArray();
            foreach (var s in _schedules) schedules.Add(s);
        }
        if (_stock.Count > 0)
        {
            _madeStock = blueprint.Json["stock_connections"] is not JsonArray;
            var stock = blueprint.StockArray();
            foreach (var r in _stock) stock.Add(r);
        }
        blueprint.Sync();
    }

    public void Undo(Blueprint blueprint)
    {
        if (blueprint.Json["entities"] is JsonArray entities)
            foreach (var e in _added) entities.Remove(e);
        if (_schedules.Count > 0 && blueprint.Json["schedules"] is JsonArray schedules)
            foreach (var s in _schedules) schedules.Remove(s);
        if (_madeSchedules) blueprint.Json.Remove("schedules");
        if (_stock.Count > 0 && blueprint.Json["stock_connections"] is JsonArray stock)
            foreach (var r in _stock) stock.Remove(r);
        if (_madeStock) blueprint.Json.Remove("stock_connections");
        if (_wires.Count > 0 && blueprint.Json["wires"] is JsonArray wires)
            foreach (var w in _wires) wires.Remove(w);
        if (_madeEntities) blueprint.Json.Remove("entities");
        if (_madeWires) blueprint.Json.Remove("wires");
        blueprint.Sync();
    }

    internal static string Name(JsonObject e) => e["name"] is JsonValue v && v.TryGetValue(out string? s) ? s : "building";
}

/// <summary>Removes buildings and the wires to them, remembering where each was to put it back.</summary>
public sealed class RemoveEntities : IEdit
{
    private readonly HashSet<JsonObject> _targets;
    private List<(int Index, JsonNode Node)> _entities = [];
    private List<(int Index, JsonNode Node)> _wires = [];
    private (int Index, JsonNode Node)? _schedules; // the whole schedules before, when a removed building was in one
    private (int Index, JsonNode Node)? _stock; // the whole stock_connections before, when a removed vehicle was in it

    public RemoveEntities(IEnumerable<BlueprintEntity> entities)
    {
        _targets = entities.Select(e => e.Json).ToHashSet(); // JsonObject compares by reference
        Description = _targets.Count == 1 ? $"Removed {AddEntities.Name(_targets.First())}" : $"Removed {_targets.Count} buildings";
    }

    public string Description { get; }

    /// <summary>The removed buildings' JSON.</summary>
    public IReadOnlyCollection<JsonObject> Removed => _targets;

    public void Do(Blueprint blueprint)
    {
        _entities = [];
        _wires = [];
        var numbers = new HashSet<int>();
        if (blueprint.Json["entities"] is JsonArray entities)
        {
            for (int i = 0; i < entities.Count; i++)
                if (entities[i] is JsonObject o && _targets.Contains(o))
                {
                    _entities.Add((i, o));
                    if (o["entity_number"] is JsonValue v && v.TryGetValue(out int n)) numbers.Add(n);
                }
            for (int k = _entities.Count - 1; k >= 0; k--) entities.RemoveAt(_entities[k].Index);
        }
        if (blueprint.Json["wires"] is JsonArray wires)
        {
            for (int i = 0; i < wires.Count; i++)
                if (wires[i] is JsonArray w && w.Count >= 4 && (numbers.Contains(Int(w[0])) || numbers.Contains(Int(w[2]))))
                    _wires.Add((i, w));
            for (int k = _wires.Count - 1; k >= 0; k--) wires.RemoveAt(_wires[k].Index);
        }
        // A removed hub leaves its route plans; a plan left with none of its buildings goes (m4-design-space §4).
        _schedules = null;
        if (blueprint.Json["schedules"] is JsonArray schedules
            && schedules.OfType<JsonObject>().Any(s => s["locomotives"] is JsonArray l && l.Any(n => numbers.Contains(Int(n)))))
        {
            _schedules = (blueprint.Json.IndexOf("schedules"), schedules.DeepClone());
            for (int i = schedules.Count - 1; i >= 0; i--)
            {
                if (schedules[i] is not JsonObject s || s["locomotives"] is not JsonArray l) continue;
                for (int k = l.Count - 1; k >= 0; k--)
                    if (numbers.Contains(Int(l[k]))) l.RemoveAt(k);
                if (l.Count == 0) schedules.RemoveAt(i);
            }
            if (schedules.Count == 0) blueprint.Json.Remove("schedules");
        }
        // A removed vehicle takes its record and its neighbours' references to it; the last one takes the array (m5-plan §5 B5).
        _stock = null;
        if (blueprint.Json["stock_connections"] is JsonArray stock
            && stock.Any(r => Trains.Read(r) is { } l && (numbers.Contains(l.Stock) || l.Front is { } f && numbers.Contains(f) || l.Back is { } b && numbers.Contains(b))))
        {
            _stock = (blueprint.Json.IndexOf("stock_connections"), stock.DeepClone());
            for (int i = stock.Count - 1; i >= 0; i--)
            {
                if (Trains.Read(stock[i]) is not { } l) continue;
                if (numbers.Contains(l.Stock)) stock.RemoveAt(i);
                else if (l.Front is { } f && numbers.Contains(f) || l.Back is { } b && numbers.Contains(b))
                    stock[i] = Trains.Write(new StockLink(l.Stock, l.Front is { } f2 && numbers.Contains(f2) ? null : l.Front,
                        l.Back is { } b2 && numbers.Contains(b2) ? null : l.Back));
            }
            if (stock.Count == 0) blueprint.Json.Remove("stock_connections");
        }
        blueprint.Sync();
    }

    public void Undo(Blueprint blueprint)
    {
        // Back in ascending order, so each lands at its old index.
        if (_entities.Count > 0)
        {
            var entities = blueprint.EntitiesArray();
            foreach (var (index, node) in _entities) entities.Insert(index, node);
        }
        if (_wires.Count > 0)
        {
            var wires = blueprint.WiresArray();
            foreach (var (index, node) in _wires) wires.Insert(index, node);
        }
        // Back in the reverse of the order they went: the train records were taken after the schedules.
        if (_stock is { } stockBefore)
        {
            blueprint.Json.Remove("stock_connections");
            blueprint.Json.Insert(Math.Min(stockBefore.Index, blueprint.Json.Count), "stock_connections", stockBefore.Node.DeepClone());
        }
        if (_schedules is { } before)
        {
            blueprint.Json.Remove("schedules");
            blueprint.Json.Insert(Math.Min(before.Index, blueprint.Json.Count), "schedules", before.Node.DeepClone());
        }
        blueprint.Sync();
    }

    private static int Int(JsonNode? node) => node is JsonValue v && v.TryGetValue(out int n) ? n : 0;
}

/// <summary>
/// Changes buildings in place (position, direction, mirror, ...): each building's whole JSON is
/// kept before and after, and put back key by key, so the order of its keys survives an undo.
/// </summary>
public sealed class ChangeEntities : IEdit
{
    private readonly List<(JsonObject Target, JsonObject Before, JsonObject After)> _changes = [];

    /// <summary>Runs <paramref name="change"/> on the buildings now, and keeps what it did.</summary>
    public ChangeEntities(string description, IEnumerable<BlueprintEntity> entities, Action<BlueprintEntity> change)
    {
        Description = description;
        foreach (var entity in entities)
        {
            var before = (JsonObject)entity.Json.DeepClone();
            change(entity);
            _changes.Add((entity.Json, before, (JsonObject)entity.Json.DeepClone()));
        }
    }

    public string Description { get; }

    /// <summary>Whether it changed anything at all.</summary>
    public bool IsEmpty => _changes.All(c => JsonNode.DeepEquals(c.Before, c.After));

    public void Do(Blueprint blueprint)
    {
        foreach (var (target, _, after) in _changes) Restore(target, after);
    }

    public void Undo(Blueprint blueprint)
    {
        foreach (var (target, before, _) in _changes) Restore(target, before);
    }

    private static void Restore(JsonObject target, JsonObject state)
    {
        target.Clear();
        foreach (var (key, value) in state) target[key] = value?.DeepClone();
    }
}

/// <summary>
/// Lays tiles, as the game does with a tile in hand: a tile replaces a different one on its
/// cell and leaves the same one alone. Undo puts each replaced tile back in its place in the array.
/// </summary>
public sealed class SetTiles : IEdit
{
    private readonly List<BlueprintTile> _tiles;
    private readonly List<(int Index, JsonObject Before, JsonObject After)> _replaced = [];
    private readonly List<JsonObject> _added = [];
    private bool _madeTiles;

    public SetTiles(IEnumerable<BlueprintTile> tiles, string? description = null)
    {
        _tiles = tiles.DistinctBy(t => (t.X, t.Y)).ToList();
        Description = description ?? (_tiles.Count == 1 ? $"Laid {_tiles[0].Name}" : $"Laid {_tiles.Count} tiles");
    }

    public string Description { get; }

    /// <summary>The names of the tiles it put down while done (not those already there).</summary>
    public IEnumerable<string> Laid => _replaced.Select(r => r.After).Concat(_added).Select(t => t["name"]?.GetValue<string>() ?? "tile");

    /// <summary>Whether it would change nothing on <paramref name="blueprint"/> (every tile is there already).</summary>
    public bool ChangesNothing(Blueprint blueprint)
    {
        var have = blueprint.Tiles.ToDictionary(t => (t.X, t.Y), t => t.Name);
        return _tiles.All(t => have.TryGetValue((t.X, t.Y), out var name) && name == t.Name);
    }

    public void Do(Blueprint blueprint)
    {
        _replaced.Clear();
        _added.Clear();
        _madeTiles = blueprint.Json["tiles"] is not JsonArray;
        var array = blueprint.TilesArray();
        var at = new Dictionary<(int, int), int>();
        for (int i = 0; i < array.Count; i++)
            if (array[i] is JsonObject o && o["position"] is JsonObject p
                && p["x"] is JsonValue x && x.TryGetValue(out int tx) && p["y"] is JsonValue y && y.TryGetValue(out int ty))
                at[(tx, ty)] = i;
        foreach (var t in _tiles)
        {
            var made = new JsonObject { ["position"] = new JsonObject { ["x"] = t.X, ["y"] = t.Y }, ["name"] = t.Name };
            if (at.TryGetValue((t.X, t.Y), out int i))
            {
                var old = (JsonObject)array[i]!;
                if (old["name"] is JsonValue n && n.TryGetValue(out string? name) && name == t.Name) continue;
                array[i] = made;
                _replaced.Add((i, old, made));
            }
            else
            {
                array.Add(made);
                _added.Add(made);
            }
        }
    }

    public void Undo(Blueprint blueprint)
    {
        if (blueprint.Json["tiles"] is not JsonArray array) return;
        foreach (var t in _added) array.Remove(t);
        foreach (var (i, before, _) in _replaced) array[i] = before;
        if (_madeTiles) blueprint.Json.Remove("tiles");
    }
}

/// <summary>
/// Takes tiles away from their cells, as the deconstruction planner does. Undo puts each back where it was in the
/// array; a blueprint left with no tiles loses its "tiles" key, and undo puts it back in its place.
/// </summary>
public sealed class RemoveTiles : IEdit
{
    private readonly HashSet<(int X, int Y)> _cells;
    private List<(int Index, JsonNode Node)> _removed = [];
    private int? _keyIndex;

    public RemoveTiles(IEnumerable<BlueprintTile> tiles)
    {
        _cells = tiles.Select(t => (t.X, t.Y)).ToHashSet();
        Description = _cells.Count == 1 ? "Removed a tile" : $"Removed {_cells.Count} tiles";
    }

    public string Description { get; }

    public void Do(Blueprint blueprint)
    {
        _removed = [];
        _keyIndex = null;
        if (blueprint.Json["tiles"] is not JsonArray array) return;
        for (int i = 0; i < array.Count; i++)
            if (array[i] is JsonObject o && o["position"] is JsonObject p
                && p["x"] is JsonValue x && x.TryGetValue(out int tx) && p["y"] is JsonValue y && y.TryGetValue(out int ty)
                && _cells.Contains((tx, ty)))
                _removed.Add((i, o));
        for (int k = _removed.Count - 1; k >= 0; k--) array.RemoveAt(_removed[k].Index);
        if (array.Count == 0 && _removed.Count > 0)
        {
            _keyIndex = blueprint.Json.IndexOf("tiles");
            blueprint.Json.Remove("tiles");
        }
    }

    public void Undo(Blueprint blueprint)
    {
        if (_removed.Count == 0) return;
        if (_keyIndex is { } at && blueprint.Json["tiles"] is null)
            blueprint.Json.Insert(Math.Min(at, blueprint.Json.Count), "tiles", new JsonArray());
        var array = blueprint.TilesArray();
        foreach (var (index, node) in _removed) array.Insert(index, node);
    }
}

/// <summary>Adds wires between buildings already in the blueprint (a placed pole's copper wires, as the game wires it).</summary>
public sealed class AddWires(IEnumerable<BlueprintWire> wires) : IEdit
{
    private readonly List<BlueprintWire> _wires = wires.ToList();
    private readonly List<JsonArray> _added = [];
    private bool _madeWires;

    public string Description => _wires.Count == 1 ? "Added a wire" : $"Added {_wires.Count} wires";

    public int Count => _wires.Count;

    public void Do(Blueprint blueprint)
    {
        _added.Clear();
        if (_wires.Count == 0) return;
        _madeWires = blueprint.Json["wires"] is not JsonArray;
        var array = blueprint.WiresArray();
        foreach (var w in _wires)
        {
            var node = new JsonArray(w.Entity1, w.Connector1, w.Entity2, w.Connector2);
            array.Add(node);
            _added.Add(node);
        }
        blueprint.Sync();
    }

    public void Undo(Blueprint blueprint)
    {
        if (blueprint.Json["wires"] is JsonArray array)
            foreach (var node in _added) array.Remove(node);
        if (_madeWires) blueprint.Json.Remove("wires");
        _added.Clear();
        blueprint.Sync();
    }
}

/// <summary>Takes wires away (either way round, as the blueprint lists them); undo puts each back where it was.</summary>
public sealed class RemoveWires(IEnumerable<BlueprintWire> wires) : IEdit
{
    private readonly List<BlueprintWire> _wires = wires.ToList();
    private readonly List<(int Index, JsonArray Node)> _removed = [];

    public string Description => _wires.Count == 1 ? "Removed a wire" : $"Removed {_wires.Count} wires";

    private static bool Same(JsonArray node, BlueprintWire w)
    {
        if (node.Count < 4) return false;
        int Int(int i) => node[i] is JsonValue v && v.TryGetValue(out int n) ? n : 0;
        return Int(0) == w.Entity1 && Int(1) == w.Connector1 && Int(2) == w.Entity2 && Int(3) == w.Connector2
            || Int(0) == w.Entity2 && Int(1) == w.Connector2 && Int(2) == w.Entity1 && Int(3) == w.Connector1;
    }

    public void Do(Blueprint blueprint)
    {
        _removed.Clear();
        if (blueprint.Json["wires"] is not JsonArray array) return;
        for (int i = array.Count - 1; i >= 0; i--)
            if (array[i] is JsonArray node && _wires.Any(w => Same(node, w)))
            {
                _removed.Add((i, node));
                array.RemoveAt(i);
            }
        blueprint.Sync();
    }

    public void Undo(Blueprint blueprint)
    {
        if (_removed.Count == 0) return;
        var array = blueprint.WiresArray();
        for (int k = _removed.Count - 1; k >= 0; k--)
        {
            var (i, node) = _removed[k];
            array.Insert(Math.Min(i, array.Count), node);
        }
        _removed.Clear();
        blueprint.Sync();
    }
}

/// <summary>Several edits as one step of undo (a building and the foundation laid under it).</summary>
public sealed class CombinedEdit(string description, params IEdit[] edits) : IEdit
{
    public string Description { get; } = description;

    public IReadOnlyList<IEdit> Edits => edits;

    public void Do(Blueprint blueprint)
    {
        foreach (var e in edits) e.Do(blueprint);
    }

    public void Undo(Blueprint blueprint)
    {
        for (int i = edits.Length - 1; i >= 0; i--) edits[i].Undo(blueprint);
    }
}

/// <summary>Turning and flipping a group of buildings, as the game does to a blueprint in hand.</summary>
public static class Transform
{
    /// <summary>
    /// Turns buildings a quarter clockwise (or back) about (cx, cy): positions turn with the group;
    /// directions turn by 4 of the format's 16 for buildings that <paramref name="turns"/> says can.
    /// </summary>
    public static void Rotate(IEnumerable<BlueprintEntity> entities, double cx, double cy, bool clockwise, Func<BlueprintEntity, bool> turns)
    {
        foreach (var e in entities)
        {
            double dx = e.X - cx, dy = e.Y - cy;
            (double nx, double ny) = clockwise ? (cx - dy, cy + dx) : (cx + dy, cy - dx);
            e.X = nx;
            e.Y = ny;
            if (e.Orientation is { } o) e.Orientation = Trains.Normalize(o + (clockwise ? 0.25 : -0.25));
            else if (turns(e)) e.Direction = (e.Direction + (clockwise ? 4 : 12)) % 16;
        }
    }

    /// <summary>
    /// Flips buildings left to right (<paramref name="horizontal"/>) or top to bottom about (cx, cy):
    /// positions reflect, and each building takes the direction and mirror <paramref name="flipped"/>
    /// gives it (the game's rule for one building flipped, which knows its prototype).
    /// </summary>
    public static void Flip(IEnumerable<BlueprintEntity> entities, double cx, double cy, bool horizontal,
        Func<BlueprintEntity, (int Direction, bool Mirror)> flipped)
    {
        foreach (var e in entities)
        {
            if (horizontal) e.X = 2 * cx - e.X;
            else e.Y = 2 * cy - e.Y;
            // A vehicle's heading mirrors (the probe's flipped trains, m5-plan §5 B1); it has no direction.
            if (e.Orientation is { } o) e.Orientation = Trains.Normalize(horizontal ? 1 - o : 0.5 - o);
            else (e.Direction, e.Mirror) = flipped(e);
        }
    }
}
