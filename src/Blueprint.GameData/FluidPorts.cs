using System.Text.Json;

namespace Blueprint.GameData;

/// <summary>
/// One fluid connection of a building, as its prototype gives it for the building facing north:
/// the tile inside the building it is on (<paramref name="X"/>, <paramref name="Y"/> from the centre)
/// and the way it points out (0 north, 4 east, 8 south, 12 west). The pipe that joins it is on the
/// next tile that way.
/// </summary>
/// <param name="Positions">For a connection placed by direction instead (the pumpjack's): its tile facing north, east, south and west.</param>
/// <param name="Covers">The pipe end drawn on the tile outside when nothing joins it (<c>pipe_covers</c>), per way it points; null for none.</param>
/// <param name="Picture">The pipe stub drawn on the tile outside always (<c>pipe_picture</c>, on some crafting machines), per way; null for none.</param>
/// <param name="MirroredPicture">The same for a mirrored building (<c>mirrored_pipe_picture</c>); null to use <paramref name="Picture"/>.</param>
/// <param name="AlwaysCovers">The pipe end is drawn on a connection the recipe has closed (<c>always_draw_covers</c>, by default for a
/// box with no pipe picture: a cryogenic plant's outputs making sulfur; an assembling machine's closed output shows nothing).</param>
/// <param name="Flow">Its fluid box's <c>production_type</c>: 'i' input, 'o' output, else ' '.</param>
/// <param name="Rank">Which input (or output) box of the building it belongs to, from 0, in the prototype's order.</param>
/// <param name="Boxes">How many input (or output) boxes the building has, which its recipe's fluids are shared among.</param>
/// <param name="Categories">Its <c>connection_category</c>: it joins only a connection sharing one (fusion plasma
/// doesn't join a pipe); null for the game's default, "default". Heat connections are "heat" (see <see cref="Heat"/>).</param>
/// <param name="Joined">Drawn on its own tile when something joins it (a reactor's <c>connection_patches_connected</c>,
/// the variation for this connection); null for none.</param>
/// <param name="Unjoined">Drawn there when nothing does (<c>connection_patches_disconnected</c>); null for none.</param>
public sealed record FluidPort(double X, double Y, int Direction, IReadOnlyList<(double X, double Y)>? Positions,
    IReadOnlyList<SpriteLayer>[]? Covers, IReadOnlyList<SpriteLayer>[]? Picture, IReadOnlyList<SpriteLayer>[]? MirroredPicture,
    bool AlwaysCovers, char Flow = ' ', int Rank = 0, IReadOnlyList<string>? Categories = null,
    IReadOnlyList<SpriteLayer>? Joined = null, IReadOnlyList<SpriteLayer>? Unjoined = null, int Boxes = 1)
{
    private static readonly string[] Default = ["default"];

    /// <summary>
    /// The way fluid goes through the connection itself (<c>flow_direction</c>), which pipe networks go by
    /// (docs/pipe-network.md §2). Not <see cref="Flow"/>: a steam engine's box is an input, and steam still passes through it.
    /// </summary>
    public PipeFlow FlowDirection { get; init; }

    /// <summary>The only fluid its box takes (<c>filter</c>: a boiler's water); null for any.</summary>
    public string? Filter { get; init; }

    /// <summary>Which of the building's fluid boxes it belongs to, from 0.</summary>
    public int Box { get; init; }

    /// <summary>How far a pipeline with its box in it may span (<c>max_pipeline_extent</c>); null for the game's default.</summary>
    public double? PipelineExtent { get; init; }

    /// <summary>The game draws no arrow at it (<c>hide_connection_info</c>: a pipe's, a tank's, a pump's input).</summary>
    public bool HidesInfo { get; init; }

    /// <summary>
    /// Whether its pipe end and pipe picture are drawn over the building, per way it points where the building
    /// stands (<c>secondary_draw_orders</c>, else <c>secondary_draw_order</c>, 1 when neither is given: over).
    /// An assembling machine's pointing north go under it (-1). Null for a heat connection: under.
    /// </summary>
    public IReadOnlyList<bool>? Over { get; init; }

    /// <summary>The layer they are drawn on (<c>render_layer</c>: a flamethrower turret's is under its body's).</summary>
    public int Layer { get; init; } = RenderLayers.Object;

    /// <summary>
    /// The names of the building's pictures shown while the connection is open (<c>enable_working_visualisations</c>, its
    /// box's and its own; <see cref="EntityInfo.Switched"/>): a foundry's pipe stubs. Null for none.
    /// </summary>
    public IReadOnlyList<string>? Shows { get; init; }

    /// <summary>They are shown only while something joins it (<c>draw_only_when_connected</c>: a thruster's pipes).</summary>
    public bool ShowsWhenJoined { get; init; }

    /// <summary>
    /// A building's fluid connections where it stands: the tile each is on (from its centre's), the way it
    /// points, the connection, and whether it is open (<see cref="Opens"/>: a crafting machine's
    /// recipe opens some). A machine with no connections without a fluid recipe has only the open ones,
    /// and with a recipe the closed ones it caps (<see cref="AlwaysCovers"/>, a cryogenic plant's); a chemical plant or refinery keeps the rest, closed, and still draws their pipe ends, as the game does.
    /// </summary>
    public static IEnumerable<(int X, int Y, int Way, FluidPort Port, bool Open)> Placed(Format.BlueprintEntity e, EntityInfo info, Prototypes prototypes)
    {
        if (info.Ports is not { } ports) yield break;
        var recipe = prototypes.FluidsOf(e.Json["recipe"]?.ToString());
        foreach (var port in ports)
        {
            bool open = port.Opens(info.PortsNeedFluidRecipe, recipe);
            if (!open && info.PortsNeedFluidRecipe && (recipe is null || !port.AlwaysCovers)) continue;
            var (x, y, way) = port.Place(e.Direction, e.Mirror);
            yield return ((int)Math.Floor(e.X + x), (int)Math.Floor(e.Y + y), way, port, open);
        }
    }

    /// <summary>The category of heat connections: they join only each other, never a fluid connection.</summary>
    public const string Heat = "heat";

    private static readonly string[] HeatOnly = [Heat];

    /// <summary>The categories it joins by (the game's default when the prototype names none).</summary>
    public IReadOnlyList<string> JoinsBy => Categories ?? Default;

    /// <summary>
    /// Whether the connection is open, so a pipe beside it joins it, for a crafting machine's recipe
    /// (checked in the game, 2026-12-19). With no recipe, every connection is open, unless the machine
    /// has none without a fluid recipe (<paramref name="needsFluidRecipe"/>: assemblers, the foundry, ...).
    /// With a recipe, each kind (inputs, outputs) opens if the recipe has a fluid of that kind: those
    /// boxes its fluids name (<c>fluidbox_index</c>, from 1 among boxes of the kind: basic oil processing
    /// takes crude oil into the refinery's second input), or else every box of the kind (plastic opens
    /// both of a chemical plant's inputs and neither output). A connection that is neither input nor
    /// output is always open, or for such a machine only with a fluid recipe.
    /// </summary>
    /// <param name="recipe">The recipe's fluids; null with no recipe (or one the game data doesn't know).</param>
    public bool Opens(bool needsFluidRecipe, RecipeFluids? recipe)
    {
        if (recipe is null) return !needsFluidRecipe;
        if (Flow == 'i') return recipe.InputBoxes.Count > 0 ? recipe.InputBoxes.Contains(Rank + 1) : recipe.Inputs > 0;
        if (Flow == 'o') return recipe.OutputBoxes.Count > 0 ? recipe.OutputBoxes.Contains(Rank + 1) : recipe.Outputs > 0;
        return !needsFluidRecipe || recipe.Inputs + recipe.Outputs > 0;
    }

    /// <summary>
    /// Where the connection is for a building at its own direction (16-way) and mirror: the tile's
    /// centre from the building's centre, and the way it points (0 to 3: north, east, south, west).
    /// Mirrored, the building is flipped over the axis it faces along, so what faced east faces west;
    /// then it turns with the building. A connection placed by direction (the pumpjack's) takes its tile for the
    /// way the building faces and flips it over that same axis (checked in the game, 2026-12-29, every
    /// building facing each way, mirrored, and flipped with H and V).
    /// </summary>
    public (double X, double Y, int Way) Place(int direction, bool mirror)
    {
        int turn = SpriteReader.Direction4(direction);
        double x = X, y = Y;
        int way = Direction / 4 % 4;
        if (Positions is { Count: 4 } byDirection)
        {
            (x, y) = byDirection[turn];
            if (mirror)
            {
                (x, y) = turn % 2 == 0 ? (-x, y) : (x, -y);
                if (way % 2 == 1) way = (way + 2) % 4;
            }
            return (x, y, (way + turn) % 4);
        }
        if (mirror)
        {
            x = -x;
            if (way % 2 == 1) way = (way + 2) % 4;
        }
        for (int k = 0; k < turn; k++) (x, y) = (-y, x);
        return (x, y, (way + turn) % 4);
    }

    /// <summary>The step to the next tile each way (north, east, south, west).</summary>
    public static (int X, int Y) Step(int way) => way switch { 0 => (0, -1), 1 => (1, 0), 2 => (0, 1), _ => (-1, 0) };

    private static readonly string[] BoxKeys = ["fluid_box", "input_fluid_box", "output_fluid_box", "fuel_fluid_box", "oxidizer_fluid_box"];

    /// <summary>
    /// Every fluid connection of a prototype that joins the next tile (an underground or linked one doesn't),
    /// from its fluid boxes, including one in its energy source; null when it has none. A mining drill's
    /// input is left out: the game shows it only on ore that needs a fluid, which a blueprint doesn't hold.
    /// </summary>
    public static IReadOnlyList<FluidPort>? Read(string type, JsonElement prototype)
    {
        var boxes = new List<JsonElement>();
        foreach (string key in BoxKeys)
            if (!(type == "mining-drill" && key == "input_fluid_box")
                && prototype.TryGetProperty(key, out var box) && box.ValueKind == JsonValueKind.Object) boxes.Add(box);
        if (prototype.TryGetProperty("fluid_boxes", out var list) && list.ValueKind == JsonValueKind.Array)
            boxes.AddRange(list.EnumerateArray().Where(b => b.ValueKind == JsonValueKind.Object));
        if (prototype.TryGetProperty("energy_source", out var energy) && energy.ValueKind == JsonValueKind.Object
            && energy.TryGetProperty("fluid_box", out var fuel) && fuel.ValueKind == JsonValueKind.Object) boxes.Add(fuel);

        var ports = new List<FluidPort>();
        int inputs = 0, outputs = 0;
        int number = -1;
        foreach (var box in boxes)
        {
            number++;
            string? filter = box.TryGetProperty("filter", out var ft) && ft.ValueKind == JsonValueKind.String && ft.GetString() is { Length: > 0 } fluid ? fluid : null;
            string production = box.TryGetProperty("production_type", out var pt) && pt.ValueKind == JsonValueKind.String ? pt.GetString()! : "";
            char flow = production switch { "input" => 'i', "output" => 'o', _ => ' ' };
            int rank = flow == 'i' ? inputs++ : flow == 'o' ? outputs++ : 0;
            if (!box.TryGetProperty("pipe_connections", out var connections) || connections.ValueKind != JsonValueKind.Array) continue;
            var covers = FourWays(box, "pipe_covers");
            var picture = FourWays(box, "pipe_picture");
            var mirrored = FourWays(box, "mirrored_pipe_picture");
            var over = OverEachWay(box);
            bool whenJoined = box.TryGetProperty("draw_only_when_connected", out var only) && only.ValueKind == JsonValueKind.True;
            int layer = RenderLayers.Of(box.TryGetProperty("render_layer", out var rl) && rl.ValueKind == JsonValueKind.String ? rl.GetString() : null);
            bool always = box.TryGetProperty("always_draw_covers", out var a) && a.ValueKind is JsonValueKind.True or JsonValueKind.False
                ? a.ValueKind == JsonValueKind.True : !box.TryGetProperty("pipe_picture", out _);
            foreach (var c in connections.EnumerateArray())
            {
                if (c.ValueKind != JsonValueKind.Object) continue;
                if (c.TryGetProperty("connection_type", out var kind) && kind.ValueKind == JsonValueKind.String && kind.GetString() != "normal") continue;
                int direction = c.TryGetProperty("direction", out var d) && d.ValueKind == JsonValueKind.Number ? d.GetInt32() : 0;
                if (direction % 4 != 0) continue;
                IReadOnlyList<(double, double)>? positions = null;
                double x = 0, y = 0;
                if (c.TryGetProperty("positions", out var many) && many.ValueKind == JsonValueKind.Array)
                {
                    var read = many.EnumerateArray().Select(Vector).ToList();
                    if (read.Count != 4) continue;
                    positions = read;
                }
                else if (c.TryGetProperty("position", out var p)) (x, y) = Vector(p);
                else continue;
                ports.Add(new FluidPort(x, y, direction, positions, covers, picture, mirrored, always, flow, rank, CategoriesOf(c),
                    Boxes: Math.Max(1, boxes.Count(b => b.TryGetProperty("production_type", out var t) && t.ValueKind == JsonValueKind.String && t.GetString() == production)))
                {
                    FlowDirection = FlowOf(c),
                    Filter = filter,
                    Box = number,
                    PipelineExtent = ExtentOf(box),
                    HidesInfo = c.TryGetProperty("hide_connection_info", out var hide) && hide.ValueKind == JsonValueKind.True,
                    Over = over,
                    Layer = layer,
                    Shows = Names(box).Concat(Names(c)).ToArray() is { Length: > 0 } shows ? shows : null,
                    ShowsWhenJoined = whenJoined,
                });
            }
        }
        // Heat connections: a heat pipe's, reactor's or heat interface's buffer, a heat exchanger's energy source.
        if (prototype.TryGetProperty("heat_buffer", out var buffer) && buffer.ValueKind == JsonValueKind.Object)
            ReadHeat(buffer, prototype, ports);
        if (energy.ValueKind == JsonValueKind.Object && energy.TryGetProperty("type", out var energyType)
            && energyType.ValueKind == JsonValueKind.String && energyType.GetString() == "heat")
            ReadHeat(energy, prototype, ports);
        return ports.Count > 0 ? ports : null;
    }

    /// <summary>
    /// The heat connections of a heat buffer or heat energy source: the end piece drawn outside one
    /// nothing joins (a heat exchanger's <c>pipe_covers</c>), and a reactor's or heating tower's patch
    /// drawn on each, one variation per connection, joined or not.
    /// </summary>
    private static void ReadHeat(JsonElement source, JsonElement prototype, List<FluidPort> ports)
    {
        if (!source.TryGetProperty("connections", out var connections) || connections.ValueKind != JsonValueKind.Array) return;
        var covers = FourWays(source, "pipe_covers");
        int k = 0;
        foreach (var c in connections.EnumerateArray())
        {
            int index = k++;
            if (c.ValueKind != JsonValueKind.Object || !c.TryGetProperty("position", out var p)) continue;
            int direction = c.TryGetProperty("direction", out var d) && d.ValueKind == JsonValueKind.Number ? d.GetInt32() : 0;
            if (direction % 4 != 0) continue;
            var (x, y) = Vector(p);
            ports.Add(new FluidPort(x, y, direction, null, covers, null, null, false, ' ', 0, HeatOnly,
                Variation(prototype, "connection_patches_connected", index), Variation(prototype, "connection_patches_disconnected", index)));
        }
    }

    private static IReadOnlyList<SpriteLayer>? Variation(JsonElement prototype, string key, int k)
    {
        if (!prototype.TryGetProperty(key, out var picture)) return null;
        var layers = new List<SpriteLayer>();
        SpriteReader.ReadVariation(picture, k, layers);
        return layers.Count > 0 ? layers : null;
    }

    /// <summary>
    /// How far apart a pipe to ground and its other end may be, in tiles (<c>max_underground_distance</c>
    /// on its underground connection: 10 for the pipe to ground); 0 for a building without one.
    /// </summary>
    public static int UndergroundReach(JsonElement prototype)
    {
        if (!prototype.TryGetProperty("fluid_box", out var box) || box.ValueKind != JsonValueKind.Object
            || !box.TryGetProperty("pipe_connections", out var connections) || connections.ValueKind != JsonValueKind.Array) return 0;
        int reach = 0;
        foreach (var c in connections.EnumerateArray())
            if (c.ValueKind == JsonValueKind.Object && c.TryGetProperty("connection_type", out var kind) && kind.ValueKind == JsonValueKind.String
                && kind.GetString() == "underground" && c.TryGetProperty("max_underground_distance", out var d) && d.ValueKind == JsonValueKind.Number)
                reach = Math.Max(reach, d.GetInt32());
        return reach;
    }

    private static string[] Names(JsonElement from) =>
        from.TryGetProperty("enable_working_visualisations", out var list) && list.ValueKind == JsonValueKind.Array
            ? [.. list.EnumerateArray().Where(n => n.ValueKind == JsonValueKind.String).Select(n => n.GetString()!)] : [];

    private static bool[] OverEachWay(JsonElement box)
    {
        static double? Number(JsonElement from, string key) =>
            from.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : null;
        double all = Number(box, "secondary_draw_order") ?? 1;
        if (!box.TryGetProperty("secondary_draw_orders", out var each) || each.ValueKind != JsonValueKind.Object)
            return [all > 0, all > 0, all > 0, all > 0];
        return [.. new[] { "north", "east", "south", "west" }.Select(way => (Number(each, way) ?? all) > 0)];
    }

    private static PipeFlow FlowOf(JsonElement connection) =>
        connection.TryGetProperty("flow_direction", out var f) && f.ValueKind == JsonValueKind.String
            ? f.GetString() switch { "input" => PipeFlow.In, "output" => PipeFlow.Out, _ => PipeFlow.Both } : PipeFlow.Both;

    /// <summary>
    /// A pipe to ground's connection to its other end; null for a building without one. Kept apart from
    /// <see cref="EntityInfo.Ports"/>, where every connection is to the next tile.
    /// </summary>
    public static FluidUnderground? ReadUnderground(JsonElement prototype)
    {
        if (!prototype.TryGetProperty("fluid_box", out var box) || box.ValueKind != JsonValueKind.Object
            || !box.TryGetProperty("pipe_connections", out var connections) || connections.ValueKind != JsonValueKind.Array) return null;
        foreach (var c in connections.EnumerateArray())
            if (c.ValueKind == JsonValueKind.Object && c.TryGetProperty("connection_type", out var kind) && kind.ValueKind == JsonValueKind.String
                && kind.GetString() == "underground")
                return new FluidUnderground(c.TryGetProperty("direction", out var d) && d.ValueKind == JsonValueKind.Number ? d.GetInt32() : 0,
                    UndergroundReach(prototype), CategoriesOf(c) ?? Default) { PipelineExtent = ExtentOf(box) };
        return null;
    }

    private static double? ExtentOf(JsonElement box) =>
        box.TryGetProperty("max_pipeline_extent", out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : null;

    private static IReadOnlyList<string>? CategoriesOf(JsonElement connection)
    {
        if (!connection.TryGetProperty("connection_category", out var c)) return null;
        if (c.ValueKind == JsonValueKind.String) return [c.GetString()!];
        if (c.ValueKind != JsonValueKind.Array) return null;
        var list = c.EnumerateArray().Where(v => v.ValueKind == JsonValueKind.String).Select(v => v.GetString()!).ToList();
        return list.Count > 0 ? list : null;
    }

    private static (double, double) Vector(JsonElement v)
    {
        if (v.ValueKind == JsonValueKind.Array && v.GetArrayLength() >= 2) return (v[0].GetDouble(), v[1].GetDouble());
        if (v.ValueKind == JsonValueKind.Object && v.TryGetProperty("x", out var x) && v.TryGetProperty("y", out var y)) return (x.GetDouble(), y.GetDouble());
        return (0, 0);
    }

    /// <summary>A Sprite4Way read for each way; null when missing or empty (the foundry's placeholder pipe picture).</summary>
    internal static IReadOnlyList<SpriteLayer>[]? FourWays(JsonElement box, string key)
    {
        if (!box.TryGetProperty(key, out var picture) || picture.ValueKind != JsonValueKind.Object) return null;
        var result = new IReadOnlyList<SpriteLayer>[4];
        bool any = false;
        for (int way = 0; way < 4; way++)
        {
            var layers = new List<SpriteLayer>();
            SpriteReader.Read(picture, way, layers);
            result[way] = layers;
            any |= layers.Count > 0;
        }
        return any ? result : null;
    }
}

/// <summary>The way fluid goes through a connection, seen from its building.</summary>
public enum PipeFlow { Both, In, Out }

/// <summary>
/// A pipe to ground's connection to its other end, for one facing north.
/// </summary>
/// <param name="Direction">The way its line runs from it (8, south).</param>
/// <param name="Reach">How far the other end may be, in tiles.</param>
/// <param name="Categories">It joins only one sharing a category.</param>
public sealed record FluidUnderground(int Direction, int Reach, IReadOnlyList<string> Categories)
{
    /// <summary>As <see cref="FluidPort.PipelineExtent"/>.</summary>
    public double? PipelineExtent { get; init; }

    /// <summary>The way its line runs, for a pipe to ground facing <paramref name="direction"/> (0 to 3: north, east, south, west).</summary>
    public int Way(int direction) => (Direction / 4 + SpriteReader.Direction4(direction)) % 4;
}

/// <summary>
/// The fluids a recipe takes and makes: how many of each, and the boxes they name
/// (<c>fluidbox_index</c>, from 1 among a machine's inputs or outputs); empty when they name none.
/// </summary>
/// <param name="InputFluids">The fluids it takes, in the recipe's order, each with the box it names (0 for none).</param>
/// <param name="OutputFluids">The fluids it makes, likewise.</param>
public sealed record RecipeFluids(int Inputs, int Outputs, IReadOnlySet<int> InputBoxes, IReadOnlySet<int> OutputBoxes,
    IReadOnlyList<(string Name, int Box)>? InputFluids = null, IReadOnlyList<(string Name, int Box)>? OutputFluids = null)
{
    /// <summary>
    /// The fluid a machine's input (or output) box takes with this recipe, as the game's alt mode shows it
    /// (checked in game, 2026-12-19 and 2026-12-29): the fluid naming the box; else, with none named, the fluids
    /// share the boxes out in order, each fluid's boxes together and the first fluids taking those left over
    /// (plastic shows petroleum gas on both of a chemical plant's inputs; sulfur in a cryogenic plant water on
    /// the first two, petroleum gas on the third; five boxes and three fluids go 2, 2, 1). Null for none.
    /// </summary>
    /// <param name="boxes">How many boxes of that kind the machine has (<see cref="FluidPort.Boxes"/>).</param>
    public string? FluidFor(char flow, int rank, int boxes)
    {
        var fluids = flow == 'i' ? InputFluids : flow == 'o' ? OutputFluids : null;
        if (fluids is not { Count: > 0 }) return null;
        bool named = false;
        foreach (var (name, box) in fluids)
        {
            if (box == rank + 1) return name;
            named |= box > 0;
        }
        return named ? null : boxes > fluids.Count ? fluids[rank * fluids.Count / boxes].Name : rank < fluids.Count ? fluids[rank].Name : null;
    }
}
