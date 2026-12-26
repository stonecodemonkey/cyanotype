using System.Text.Json.Nodes;

namespace Blueprint.Format;

/// <summary>
/// A blueprint in hand, as the game's copy and cut tools and a pasted string leave one: buildings
/// (copies of their JSON, every field kept), the wires among them, and tiles, at positions that
/// move with the cursor. Turning and flipping change it in place; placing copies it again
/// (<see cref="Fragment"/>), so it can be placed as often as wanted.
/// </summary>
public sealed class HeldBlueprint
{
    private readonly List<BlueprintEntity> _entities;
    private readonly List<BlueprintWire> _wires;
    private readonly List<JsonObject> _schedules;
    private readonly List<JsonObject> _stock;
    private List<BlueprintTile> _tiles;

    // A parametrised build's buildings and schedules with their placeholders (blueprint-parameters §6.1): moved, turned
    // and flipped with the rest, so the values picked can be written again from them whatever the hand has done since.
    private List<BlueprintEntity>? _template;
    private List<JsonObject>? _templateSchedules;
    private JsonArray? _templateRows;

    public HeldBlueprint(IEnumerable<JsonObject> entities, IEnumerable<BlueprintWire> wires, IEnumerable<BlueprintTile> tiles, long version,
        IEnumerable<JsonObject>? schedules = null, IEnumerable<JsonObject>? stock = null)
    {
        _entities = entities.Select(e => new BlueprintEntity((JsonObject)e.DeepClone())).ToList();
        _wires = wires.ToList();
        _schedules = schedules?.Select(s => (JsonObject)s.DeepClone()).ToList() ?? [];
        _stock = stock?.Select(s => (JsonObject)s.DeepClone()).ToList() ?? [];
        _tiles = tiles.ToList();
        Version = version;
    }

    public IReadOnlyList<BlueprintEntity> Entities => _entities;
    public IReadOnlyList<BlueprintWire> Wires => _wires;
    public IReadOnlyList<BlueprintTile> Tiles => _tiles;

    /// <summary>The route plans of the buildings in hand (a copied hub's), tied to them by their numbers.</summary>
    public IReadOnlyList<JsonObject> Schedules => _schedules;

    /// <summary>The train records of the vehicles in hand (<c>stock_connections</c>), by their numbers.</summary>
    public IReadOnlyList<JsonObject> Stock => _stock;

    /// <summary>The map version written with it: the blueprint it came from, or the install's for the blueprint tool's new blueprint.</summary>
    public long Version { get; set; }

    public bool IsEmpty => _entities.Count == 0 && _tiles.Count == 0;

    /// <summary>The name a new blueprint was given in "Set up new blueprint" (docs/blueprint-tool.md §4.2); null for none.</summary>
    public string? Label { get; set; }

    /// <summary>Its description, written first, where the game writes it; null for none.</summary>
    public string? Description { get; set; }

    /// <summary>Its icons as set in the window; null to let <see cref="Encode"/>'s caller give the default icons.</summary>
    public IReadOnlyList<BlueprintIcon>? Icons { get; set; }

    /// <summary>Whether it is a new blueprint made by the blueprint tool and not yet saved in the library (§5).</summary>
    public bool Unsaved { get; set; }

    /// <summary>
    /// The parameter rows that go with it (blueprint-parameters §7): a copy's, the rows its placeholders and numbers
    /// need; a resolved build's, the rows of what was left unchosen. Null for none.
    /// </summary>
    public JsonArray? Parameters { get; set; }

    /// <summary>Whether it keeps its placeholders aside for a parametrised build (<see cref="KeepParameters"/>).</summary>
    public bool Parametrised => _template is not null;

    /// <summary>
    /// Keeps the buildings and schedules as they stand, placeholders and all, with the blueprint's rows, for a
    /// parametrised build (§6.1): <see cref="Unresolved"/> gives them back as they stand after any turn or flip.
    /// </summary>
    public void KeepParameters(JsonArray? rows)
    {
        _template = _entities.Select(e => new BlueprintEntity((JsonObject)e.Json.DeepClone())).ToList();
        _templateSchedules = _schedules.Select(s => (JsonObject)s.DeepClone()).ToList();
        _templateRows = (JsonArray?)rows?.DeepClone();
    }

    /// <summary>The kept buildings, schedules and rows as a blueprint, a copy: what the values are written into.</summary>
    public Blueprint? Unresolved()
    {
        if (_template is null) return null;
        var json = new JsonObject { ["entities"] = new JsonArray(_template.Select(e => (JsonNode)e.Json.DeepClone()).ToArray()) };
        if (_templateSchedules!.Count > 0) json["schedules"] = new JsonArray(_templateSchedules.Select(s => (JsonNode)s.DeepClone()).ToArray());
        if (_templateRows is not null) json["parameters"] = _templateRows.DeepClone();
        return new Blueprint(json);
    }

    /// <summary>Takes the buildings and schedules of <paramref name="resolved"/>, made from <see cref="Unresolved"/>, as what is in hand.</summary>
    public void TakeResolved(Blueprint resolved)
    {
        var entities = resolved.Entities;
        if (entities.Count != _entities.Count) throw new ArgumentException("Not the buildings in hand.", nameof(resolved));
        for (int i = 0; i < entities.Count; i++) _entities[i] = new BlueprintEntity((JsonObject)entities[i].Json.DeepClone());
        _schedules.Clear();
        if (resolved.Json["schedules"] is JsonArray schedules)
            _schedules.AddRange(schedules.OfType<JsonObject>().Select(s => (JsonObject)s.DeepClone()));
        Parameters = (JsonArray?)resolved.Json["parameters"]?.DeepClone();
    }

    /// <summary>The grid it snaps to (a pasted string's, §4.3), or null; its Width and Height are the cell's as it stands now.</summary>
    public GridSettings? Grid { get; private set; }

    /// <summary>The grid cell in whole tiles, moved, turned and flipped with the contents; empty without a grid.</summary>
    public (int X, int Y, int Width, int Height) Cell { get; private set; }

    /// <summary>Gives it a grid: the cell starts at 0,0, where the blueprint's positions count from.</summary>
    public void SetGrid(GridSettings? grid) => SetGrid(grid, 0, 0);

    /// <summary>Gives it a grid whose cell's corner is at (x, y) in its own coordinates (the blueprint tool's draft, §4.2).</summary>
    public void SetGrid(GridSettings? grid, int x, int y)
    {
        Grid = grid;
        Cell = grid is null ? default : (x, y, grid.Width, grid.Height);
    }

    /// <summary>Moves the absolute grid by whole tiles (Ctrl+arrows, §4.3), kept within one cell.</summary>
    public void MoveAbsoluteGrid(int dx, int dy)
    {
        if (Grid is not { Absolute: true } g) return;
        Grid = g with { OffsetX = BlueprintSetup.Mod(g.OffsetX + dx, Cell.Width), OffsetY = BlueprintSetup.Mod(g.OffsetY + dy, Cell.Height) };
    }

    /// <summary>
    /// What the copy tool takes from a blueprint: the buildings given, in the blueprint's own order,
    /// the wires with both ends among them, and the tiles given.
    /// </summary>
    public static HeldBlueprint Copy(Blueprint from, IEnumerable<BlueprintEntity> entities, IEnumerable<BlueprintTile> tiles)
    {
        var chosen = entities.Select(e => e.Json).ToHashSet(); // JsonObject compares by reference
        var taken = from.Entities.Where(e => chosen.Contains(e.Json)).ToList();
        var numbers = taken.Select(e => e.EntityNumber).ToHashSet();
        var wires = from.Wires.Where(w => numbers.Contains(w.Entity1) && numbers.Contains(w.Entity2));
        var schedules = Format.Schedules.Of(from.Json, numbers);
        return new HeldBlueprint(taken.Select(e => e.Json), wires, tiles, VersionOf(from), schedules, Trains.Of(from.Json, numbers))
        {
            Parameters = ParameterCopy.Needed(from.Json, taken.Select(e => e.Json).ToList(), schedules),
        };
    }

    /// <summary>A whole blueprint in hand (a pasted string).</summary>
    public static HeldBlueprint Of(Blueprint blueprint) => Copy(blueprint, blueprint.Entities, blueprint.Tiles);

    public static long VersionOf(Blueprint blueprint) =>
        blueprint.Json["version"] is JsonValue v && v.TryGetValue(out long version) ? version : Blueprint.DefaultVersion;

    /// <summary>The buildings and wires to add, as they stand now.</summary>
    public Fragment Fragment => new(_entities.Select(e => e.Json).ToList(), _wires, _schedules, _stock);

    /// <summary>
    /// Moves buildings by any amount: only for a blueprint of vehicles alone (cars, tanks, spidertrons), which the
    /// game places at the cursor itself, off the grid (docs/vehicles.md §3).
    /// </summary>
    public void MoveExact(double dx, double dy)
    {
        if (dx == 0 && dy == 0) return;
        foreach (var e in _template is null ? _entities : _entities.Concat(_template))
        {
            e.X += dx;
            e.Y += dy;
        }
    }

    /// <summary>Moves everything by whole tiles.</summary>
    public void Move(int dx, int dy)
    {
        if (dx == 0 && dy == 0) return;
        foreach (var e in _template is null ? _entities : _entities.Concat(_template))
        {
            e.X += dx;
            e.Y += dy;
        }
        _tiles = _tiles.Select(t => t with { X = t.X + dx, Y = t.Y + dy }).ToList();
        if (Grid is not null) Cell = (Cell.X + dx, Cell.Y + dy, Cell.Width, Cell.Height);
    }

    /// <summary>
    /// Turns everything a quarter clockwise (or back) about the point (cx, cy), a tile corner:
    /// positions and tiles turn with the group, and each building takes the direction
    /// <paramref name="turned"/> gives it (the game's rule for one building, which knows its prototype).
    /// </summary>
    public void Rotate(int cx, int cy, bool clockwise, Func<BlueprintEntity, int> turned)
    {
        foreach (var list in _template is null ? new[] { _entities } : new[] { _entities, _template })
        {
            Transform.Rotate(list, cx, cy, clockwise, _ => false);
            foreach (var e in list)
                if (e.Orientation is null) e.Direction = turned(e);
        }
        // A tile is its top-left corner: turn its centre, then step back half a tile.
        _tiles = _tiles.Select(t => clockwise
            ? t with { X = cx + cy - t.Y - 1, Y = cy + t.X - cx }
            : t with { X = cx + t.Y - cy, Y = cy + cx - t.X - 1 }).ToList();
        if (Grid is null) return;
        var (x, y, w, h) = Cell;
        Cell = clockwise ? (cx + cy - (y + h), cy + x - cx, h, w) : (cx + y - cy, cy + cx - (x + w), h, w);
        Grid = Grid with { Width = h, Height = w };
    }

    /// <summary>Flips everything left to right (<paramref name="horizontal"/>) or top to bottom about the tile corner (cx, cy).</summary>
    public void Flip(int cx, int cy, bool horizontal, Func<BlueprintEntity, (int Direction, bool Mirror)> flipped)
    {
        Transform.Flip(_entities, cx, cy, horizontal, flipped);
        if (_template is not null) Transform.Flip(_template, cx, cy, horizontal, flipped);
        _tiles = _tiles.Select(t => horizontal ? t with { X = 2 * cx - t.X - 1 } : t with { Y = 2 * cy - t.Y - 1 }).ToList();
        if (Grid is null) return;
        var (x, y, w, h) = Cell;
        Cell = horizontal ? (2 * cx - (x + w), y, w, h) : (x, 2 * cy - (y + h), w, h);
    }

    /// <summary>
    /// A blueprint string of what is in hand, for the clipboard and the game: buildings numbered
    /// from 1 in their order, the wires among them renumbered to match, everything moved by an even
    /// number of tiles (rails keep their grid) to sit about the origin, as the game writes a copy.
    /// <paramref name="icons"/>, the default icons the App works out (docs/blueprint-setup.md §3.3), go first, where
    /// the game writes them, so a copy pasted into the game shows them. With a grid, positions count from the cell's
    /// corner (rounded down to even with rails, <paramref name="railGrid"/> 2, so they keep their grid) and the grid is written.
    /// </summary>
    public string Encode(IEnumerable<BlueprintIcon>? icons = null, int railGrid = 1)
    {
        double left = double.MaxValue, top = double.MaxValue, right = double.MinValue, bottom = double.MinValue;
        foreach (var e in _entities)
        {
            left = Math.Min(left, e.X); right = Math.Max(right, e.X);
            top = Math.Min(top, e.Y); bottom = Math.Max(bottom, e.Y);
        }
        foreach (var t in _tiles)
        {
            left = Math.Min(left, t.X); right = Math.Max(right, t.X + 1);
            top = Math.Min(top, t.Y); bottom = Math.Max(bottom, t.Y + 1);
        }
        int dx = IsEmpty ? 0 : -2 * (int)Math.Round((left + right) / 4);
        int dy = IsEmpty ? 0 : -2 * (int)Math.Round((top + bottom) / 4);
        if (Grid is not null)
        {
            dx = -(railGrid == 2 ? 2 * (int)Math.Floor(Cell.X / 2.0) : Cell.X);
            dy = -(railGrid == 2 ? 2 * (int)Math.Floor(Cell.Y / 2.0) : Cell.Y);
        }

        var numbers = new Dictionary<int, int>();
        var entities = new JsonArray();
        int next = 0;
        foreach (var e in _entities)
        {
            var copy = new BlueprintEntity((JsonObject)e.Json.DeepClone());
            numbers.TryAdd(e.EntityNumber, ++next);
            copy.Json["entity_number"] = next;
            copy.X += dx;
            copy.Y += dy;
            entities.Add(copy.Json);
        }
        var blueprint = new JsonObject();
        if (BlueprintSetup.TextNode(Description, BlueprintSetup.DescriptionLimit) is { } description) blueprint["description"] = description;
        if (Grid is not null)
            foreach (var (key, value) in BlueprintSetup.GridValues(Grid))
                if (value is not null) blueprint[key] = value;
        if ((Icons ?? icons) is { } shown && BlueprintSetup.IconsNode(shown) is { } list) blueprint["icons"] = list;
        if (entities.Count > 0) blueprint["entities"] = entities;
        var schedules = new JsonArray();
        foreach (var s in _schedules)
            if (Format.Schedules.Renumbered(s, numbers) is { } plan) schedules.Add(plan);
        if (schedules.Count > 0) blueprint["schedules"] = schedules;
        var stock = new JsonArray();
        foreach (var r in _stock)
            if (Trains.Renumbered(r, numbers) is { } record) stock.Add(record);
        if (stock.Count > 0) blueprint["stock_connections"] = stock;
        var wires = new JsonArray();
        foreach (var w in _wires)
            if (numbers.TryGetValue(w.Entity1, out int a) && numbers.TryGetValue(w.Entity2, out int b))
                wires.Add(new JsonArray(a, w.Connector1, b, w.Connector2));
        if (wires.Count > 0) blueprint["wires"] = wires;
        if (_tiles.Count > 0)
            blueprint["tiles"] = new JsonArray(_tiles.Select(t => (JsonNode)new JsonObject
            {
                ["position"] = new JsonObject { ["x"] = t.X + dx, ["y"] = t.Y + dy },
                ["name"] = t.Name,
            }).ToArray());
        if (Parameters is { Count: > 0 } rows) blueprint["parameters"] = rows.DeepClone(); // after tiles, as the game writes it
        blueprint["item"] = "blueprint";
        if (BlueprintSetup.TextNode(Label, BlueprintSetup.LabelLimit) is { } label) blueprint["label"] = label;
        blueprint["version"] = Version;
        return BlueprintString.Encode(new JsonObject { ["blueprint"] = blueprint });
    }
}
