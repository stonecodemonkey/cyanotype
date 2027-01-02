using System.Text.Json;

namespace Blueprint.GameData;

/// <summary>A box in tiles, relative to the entity's position.</summary>
public readonly record struct Box(double Left, double Top, double Right, double Bottom)
{
    public double Width => Right - Left;
    public double Height => Bottom - Top;
}

/// <summary>One layer of an icon. Size is the icon's size in pixels inside the file (the file also holds mipmaps).</summary>
public sealed record IconLayer(string Path, int Size);

/// <summary>
/// A tile's art. Either sheets of variations (Main: each sheet holds Count squares of Size tiles,
/// side by side; bigger sizes are placed with their probability), or one material texture
/// (Material: Count panels side by side, each covering several tiles). Scale is as for sprites:
/// at 0.5 a tile is 64 pixels. Edges: how it meets empty cells, or null where it draws nothing there.
/// </summary>
public sealed record TileArt(IReadOnlyList<TileVariants> Main, TileVariants? Material, TileEdges? Edges = null);

/// <param name="Probability">For sizes over 1: how often a free square of that size takes one.</param>
public sealed record TileVariants(string File, int Count, int Size, double Scale, double Probability);

/// <summary>What the designer needs to know about one entity prototype.</summary>
/// <param name="Sprites">Layers for frame 0 of each direction (north, east, south, west); null means draw the icon.</param>
/// <param name="PlatformSprites">The same on a space platform, or null when it looks the same there.</param>
/// <param name="Connections">How it joins its neighbours (hubs, cargo bays, landing pads), on a planet.</param>
/// <param name="PlatformConnections">The same on a space platform.</param>
/// <param name="CircuitConnector">The box circuit wires attach to, per direction, drawn only when a red or green wire is.</param>
/// <param name="Directions">How many ways R turns it: 0 (it doesn't), 2 (north and east only), 4, 8 or 16.</param>
/// <param name="BuildGrid">The grid its position snaps to, in tiles (2 for the cargo landing pad).</param>
/// <param name="PlacedTurn">What R does to it once it is placed (the game is stricter than with one in hand).</param>
/// <param name="Belt">A transport belt's pieces (straights, corners, line ends), drawn by its neighbours; else null.</param>
/// <param name="Underground">An underground belt's pictures and reach; else null.</param>
/// <param name="Splitter">A splitter's (or lane splitter's) pictures; else null.</param>
/// <param name="Rules">Its collision mask, surface conditions and tile rules; null where the dump has none of them.</param>
/// <param name="Pole">An electric pole's reach and how it wires itself; else null.</param>
/// <param name="SelectionBox">The box the cursor picks it by (bigger than a small pole's collision box); null when the dump has none.</param>
/// <param name="Electric">It runs on (or makes) electricity, so a pole in reach connects it: its <c>energy_source</c> is electric.</param>
/// <param name="MiningTime">Its <c>minable.mining_time</c>, in seconds at mining speed 1; null when it can't be mined (the hub).</param>
/// <param name="Mirrors">A flip toggles its mirror (<c>use_mirroring</c>: chemical plants, inserters, drills, ...); see <see cref="Flipping"/>.</param>
/// <param name="Flips">A blueprint holding it can be flipped: false for train stops, rail signals and thrusters, as in the game.</param>
/// <param name="FlippedSprites">Its layers when mirrored (<c>graphics_set_flipped</c>: the recycler, burner drill, pumpjack); else null.</param>
/// <param name="FlippedCircuitConnector">Its circuit connector when mirrored (<c>circuit_connector_flipped</c>); else null.</param>
/// <param name="Ports">Its fluid connections, with the pipe ends drawn at them; null for none.</param>
/// <param name="PortsNeedFluidRecipe">Its fluid connections are there only with a recipe that takes or makes a fluid (<c>fluid_boxes_off_when_no_fluid_recipe</c>).</param>
/// <param name="Pipe">A pipe's pictures, one per shape (pipes and infinity pipes); else null.</param>
/// <param name="UndergroundReach">A pipe to ground's reach to its other end, in tiles (<see cref="FluidPort.UndergroundReach"/>); else 0.</param>
/// <param name="Wall">A wall's pictures; else null.</param>
/// <param name="Gate">A gate's pictures; else null.</param>
/// <param name="Inserter">An inserter's platform and arm; else null.</param>
/// <param name="Alt">Where alt mode puts its icons (<see cref="AltIcons"/>); null for an entity that can't be placed.</param>
/// <param name="Machine">What its settings window offers: recipes and modules (<see cref="MachineRules"/>); null for a building with neither.</param>
/// <param name="FastReplace">Its <c>fast_replaceable_group</c>: placed by hand on a building of the same group and footprint,
/// it replaces it (a gate on a wall, an iron chest on a wooden one); null when it has none.</param>
public sealed record EntityInfo(string Name, string Type, Box CollisionBox, IReadOnlyList<IconLayer> Icon, bool Placeable,
    IReadOnlyList<SpriteLayer>[]? Sprites = null, IReadOnlyList<SpriteLayer>[]? PlatformSprites = null,
    ConnectionSet? Connections = null, ConnectionSet? PlatformConnections = null,
    IReadOnlyDictionary<int, WirePoint>[]? WirePoints = null, IReadOnlyList<SpriteLayer>[]? CircuitConnector = null,
    int Directions = 4, int BuildGrid = 1, PlacedTurn PlacedTurn = PlacedTurn.Full, BeltArt? Belt = null,
    UndergroundArt? Underground = null, SplitterArt? Splitter = null, PlacementRules? Rules = null,
    double? MiningTime = null, PoleInfo? Pole = null, Box? SelectionBox = null, bool Electric = false,
    bool Mirrors = false, bool Flips = true, IReadOnlyList<SpriteLayer>[]? FlippedSprites = null,
    IReadOnlyList<SpriteLayer>[]? FlippedCircuitConnector = null,
    IReadOnlyList<FluidPort>? Ports = null, bool PortsNeedFluidRecipe = false, PipeArt? Pipe = null, int UndergroundReach = 0,
    WallArt? Wall = null, GateArt? Gate = null, string? FastReplace = null, InserterArt? Inserter = null, AltIcons? Alt = null, MachineRules? Machine = null,
    CircuitWiring? Circuit = null, int InventorySize = 0, int FilterCount = 0, LogisticInfo? Logistic = null, int InventoryBonus = 0, SlotCounts? Slots = null, double SwitchReach = 0,
    bool AllowCopyPaste = true, RailArt? Rail = null, RollingStockArt? Train = null, (int Width, int Height)? Tiles = null,
    SignalArt? Signal = null, RailSupportArt? Support = null, double SupportRange = 0, int SelectionPriority = 50, VehicleArt? Car = null,
    BeaconArt? Beacon = null)
{
    /// <summary>
    /// The grid a blueprint holding it moves by, in tiles: 2 for rails (their pieces sit on a
    /// grid of two tiles, though the dump names no <c>build_grid_size</c> for them) and the cargo
    /// landing pad; else 1.
    /// </summary>
    public int PasteGrid => BuildGrid > 1 || Type.Contains("rail", StringComparison.Ordinal) && Type != "rail-signal" && Type != "rail-chain-signal" ? 2 : 1;

    /// <summary>
    /// The footprint the hand centres it on, in tiles, when the prototype gives its <c>tile_width</c> or
    /// <c>tile_height</c>; null for its collision box's, rounded up. A train stop is 2 by 2 round a 1-by-1 box, which
    /// on the 2-tile grid puts it on odd coordinates (m5-plan C4); an offshore pump is 1 by 1 though its box is wider.
    /// </summary>
    public (double Width, double Height)? HandFootprint => Tiles is { } t ? (t.Width, t.Height) : null;

    /// <summary>A beacon's reach; null for anything else.</summary>
    public BeaconReach? Reach { get; init; }

    /// <summary>Whether beacons affect it (<see cref="BeaconAreas"/>).</summary>
    public bool TakesBeacons { get; init; }

    /// <summary>How far a turret or artillery wagon fires, at normal quality and without research; null for anything else.</summary>
    public TurretRange? Range { get; init; }

    /// <summary>How far a roboport's robots go; null for anything else.</summary>
    public RoboportInfo? Robots { get; init; }

    /// <summary>A fusion reactor's ends, drawn by its neighbours; else null.</summary>
    public ReactorLinks? Links { get; init; }

    /// <summary>A fusion generator's arms, by direction and input connection, each drawn where that input is joined; else null.</summary>
    public IReadOnlyList<SpriteLayer>[][]? InputArms { get; init; }

    /// <summary>
    /// Pictures its fluid connections switch on, by name (<see cref="FluidPort.Shows"/>): a foundry's pipe stubs,
    /// a thruster's pipes. Null for none.
    /// </summary>
    public IReadOnlyDictionary<string, SwitchedArt>? Switched { get; init; }

    /// <summary>A pipe to ground's connection to its other end; else null.</summary>
    public FluidUnderground? Underpipe { get; init; }

    /// <summary>A pipe to ground's line in a network under the cursor, per direction, white, for tinting; else null.</summary>
    public IReadOnlyList<SpriteLayer>[]? UnderpipeLine { get; init; }

    /// <summary>The same with crosses, for a network that can't work.</summary>
    public IReadOnlyList<SpriteLayer>[]? UnderpipeBadLine { get; init; }
}

/// <summary>
/// One of the game's cursor boxes (<c>utility-sprites.cursor_box</c>): a whole box for buildings of
/// one tile or less, else a top-left corner, sized by the box's shorter side, drawn at each corner turned.
/// </summary>
/// <param name="Whole">The whole box, for a box no bigger than <paramref name="WholeWidth"/> by <paramref name="WholeHeight"/>.</param>
/// <param name="Corners">Top-left corners by the longest shorter side each is for, smallest first.</param>
public sealed record CursorBox(SpriteLayer? Whole, double WholeWidth, double WholeHeight, IReadOnlyList<(double MaxSide, SpriteLayer Corner)> Corners);

/// <summary>What R does to a building already placed, as the game's own rotate does.</summary>
public enum PlacedTurn
{
    /// <summary>It stays as it is (rails, signals, train stops, turrets, offshore pumps, steam engines, ...).</summary>
    None,
    /// <summary>Through all its directions, as in hand.</summary>
    Full,
    /// <summary>Only end for end: a building longer than it is wide turns half a turn where it stands.</summary>
    Flip,
    /// <summary>As <see cref="Full"/>, but only with a recipe set (a machine whose pipes show only for fluid recipes).</summary>
    NeedsRecipe,
}

/// <summary>
/// What a new space platform starts with, from the game's starter pack (<c>space-platform-starter-pack</c>):
/// the building its trigger creates at the centre (the hub) and its tiles.
/// </summary>
public sealed record StarterPlatform(string Hub, IReadOnlyList<(string Tile, int X, int Y)> Tiles);

/// <summary>An item in the palette: it places the building <paramref name="Entity"/>, or with <paramref name="Tile"/> a tile (Entity empty).</summary>
/// <param name="Module">A module: it places nothing, but goes in hand to fill machines' module slots, as the game's
/// Set ghost cursor offers it (the user, 2026-12-22).</param>
/// <summary>
/// A building's logistic fields (m4-design §5.5, §5.6): a logistic chest's <c>logistic_mode</c> (requester, buffer,
/// storage, active-provider, passive-provider; "landing-pad" and "hub" for those two), its trash slots (<c>trash_inventory_size</c>) and filter slots
/// (<c>max_logistic_slots</c>, the storage chest's one); a roboport's robot and repair-pack slots.
/// </summary>
public sealed record LogisticInfo(string? Mode, int TrashSlots, int FilterSlots, int RobotSlots, int MaterialSlots)
{
    /// <summary>Whether its window has request sections: requester and buffer chests, the roboport, the landing pad and hub.</summary>
    public bool Requests => Mode is "requester" or "buffer" || RobotSlots > 0 || Mode is "landing-pad" or "hub";

    internal static LogisticInfo? Read(string type, JsonElement p)
    {
        if (type is not ("logistic-container" or "roboport" or "cargo-landing-pad" or "space-platform-hub")) return null;
        static int Int(JsonElement e, string name) => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : 0;
        // The landing pad and the hub have no logistic_mode: their own modes name them.
        string? mode = type switch
        {
            "cargo-landing-pad" => "landing-pad",
            "space-platform-hub" => "hub",
            _ => p.TryGetProperty("logistic_mode", out var m) && m.ValueKind == JsonValueKind.String ? m.GetString() : null,
        };
        return new LogisticInfo(mode, Int(p, "trash_inventory_size"), Int(p, "max_logistic_slots"), Int(p, "robot_slots_count"), Int(p, "material_slots_count"));
    }
}

/// <summary>
/// The still inventories a building's window draws (m4-design §5): a burner's fuel and burnt-result slots
/// (<c>energy_source.fuel_inventory_size</c>, <c>burnt_inventory_size</c>), a furnace's source and result slots,
/// and the rocket silo's rocket cargo (its <c>rocket_entity</c>'s <c>inventory_size</c>) and trash slots
/// (<c>logistic_trash_inventory_size</c>); the agricultural tower's input and output slots; a lab's science packs
/// (<c>inputs</c>). Null when it has none.
/// </summary>
public sealed record SlotCounts(int Fuel, int Burnt, int Source, int Result, int Rocket, int Input = 0, int Output = 0, int Trash = 0,
    IReadOnlyList<string>? Packs = null)
{
    internal static SlotCounts? Read(JsonElement raw, JsonElement p)
    {
        static int Int(JsonElement e, string name) => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : 0;
        int fuel = 0, burnt = 0;
        if (p.TryGetProperty("energy_source", out var es) && es.ValueKind == JsonValueKind.Object
            && es.TryGetProperty("type", out var t) && t.ValueKind == JsonValueKind.String && t.GetString() == "burner")
        {
            fuel = Int(es, "fuel_inventory_size");
            burnt = Int(es, "burnt_inventory_size");
        }
        int rocket = 0;
        if (p.TryGetProperty("rocket_entity", out var re) && re.ValueKind == JsonValueKind.String
            && raw.TryGetProperty("rocket-silo-rocket", out var rockets) && rockets.ValueKind == JsonValueKind.Object
            && rockets.TryGetProperty(re.GetString()!, out var r) && r.ValueKind == JsonValueKind.Object)
            rocket = Int(r, "inventory_size");
        string type = p.TryGetProperty("type", out var ty) && ty.ValueKind == JsonValueKind.String ? ty.GetString()! : "";
        int input = Int(p, "input_inventory_size");
        // The tower's window shows two output slots where its prototype leaves the size out (the game's screenshot).
        int output = type == "agricultural-tower" && !p.TryGetProperty("output_inventory_size", out _) ? 2 : Int(p, "output_inventory_size");
        List<string>? packs = null;
        if (type == "lab" && p.TryGetProperty("inputs", out var ins) && ins.ValueKind == JsonValueKind.Array)
            packs = ins.EnumerateArray().Where(i => i.ValueKind == JsonValueKind.String).Select(i => i.GetString()!).ToList();
        var counts = new SlotCounts(fuel, burnt, Int(p, "source_inventory_size"), Int(p, "result_inventory_size"), rocket,
            input, output, Int(p, "logistic_trash_inventory_size"), packs);
        return fuel + burnt + counts.Source + counts.Result + rocket + input + output + counts.Trash == 0 && packs is not { Count: > 0 } ? null : counts;
    }
}

/// <summary>A speaker's instrument (<c>instruments[i].name</c>) and its notes' names.</summary>
public sealed record SpeakerInstrument(string Name, IReadOnlyList<string> Notes)
{
    /// <summary>Each note's sound file, the game's way ("__base__/sound/..."), or null.</summary>
    public IReadOnlyList<string?> Sounds { get; init; } = [];
}

/// <summary>A technology: its name, its icon, and whether it goes on forever (<c>max_level = "infinite"</c>), so a research condition sets its level.</summary>
public sealed record TechnologyInfo(string Name, IReadOnlyList<IconLayer> Icon, bool Infinite);

public sealed record PaletteItem(string Item, string Entity, IReadOnlyList<IconLayer> Icon, TilePlacement? Tile = null, bool Module = false);

/// <summary>A tab of the palette (an item group), its subgroups as rows, in the game's order.</summary>
public sealed record PaletteGroup(string Name, IReadOnlyList<IconLayer> Icon, IReadOnlyList<IReadOnlyList<PaletteItem>> Rows);

/// <summary>Where a wire attaches, relative to the entity's position, in tiles; and where its shadow does.</summary>
public readonly record struct WirePoint(double X, double Y, double ShadowX, double ShadowY);

/// <summary>
/// The entity prototypes read from the game's prototype dump (factorio.exe --dump-data).
/// An entity is any prototype with a collision_box; it is placeable when an item's
/// place_result (or a rail planner's rails) names it.
/// </summary>
public sealed class Prototypes
{
    private readonly Dictionary<string, EntityInfo> _entities;

    private readonly Dictionary<string, (byte R, byte G, byte B)> _tileColors;
    private readonly Dictionary<string, TileArt> _tileArt = new(StringComparer.Ordinal);
    private readonly Dictionary<(string Type, string Name), IconLayer> _signalIcons = new();
    private readonly Dictionary<string, IconLayer> _qualityIcons;

    private Prototypes(Dictionary<string, EntityInfo> entities, Dictionary<string, (byte, byte, byte)> tileColors,
        Dictionary<string, IconLayer> qualityIcons)
    {
        _entities = entities;
        _tileColors = tileColors;
        _qualityIcons = qualityIcons;
        Placeable = entities.Values.Where(e => e.Placeable).OrderBy(e => e.Name, StringComparer.Ordinal).ToList();
    }

    /// <summary>
    /// The game's own dump (factorio.exe --dump-data writes it to script-output, with the user's
    /// enabled mods), else the development copy. Null when neither exists.
    /// </summary>
    public static string? DefaultDumpPath => DumpCandidates.FirstOrDefault(File.Exists);

    public static IEnumerable<string> DumpCandidates =>
    [
        Path.Combine(FactorioInstall.DefaultUserDataPath, "script-output", "data-raw-dump.json"),
        @"C:\My\factorio\mods\_shared\data-raw-dump.json",
    ];

    public IReadOnlyList<EntityInfo> Placeable { get; }

    /// <summary>A building's module slots (<c>module_slots</c>): crafting machines, drills, labs and beacons; else 0.</summary>
    public static int ModuleSlots(EntityInfo info) => info.Machine is not null || info.Type is "beacon" or "lab" or "mining-drill" ? info.Alt?.Slots ?? 0 : 0;

    /// <summary>The buildings with module slots: what the upgrade planner's Entity filter offers (docs/upgrade-modules.md §4.4).</summary>
    public IEnumerable<EntityInfo> WithModuleSlots => Placeable.Where(e => ModuleSlots(e) > 0);

    /// <summary>The most module slots any building has: the top of the upgrade planner's Count limit (§4.3).</summary>
    public int MostModuleSlots => _mostModuleSlots ??= Placeable.Select(ModuleSlots).DefaultIfEmpty(0).Max();

    private int? _mostModuleSlots;

    /// <summary>The items that place buildings, by item group and subgroup, as the game's crafting menu orders them.</summary>
    public IReadOnlyList<PaletteGroup> Palette { get; private set; } = [];

    /// <summary>
    /// Every building a blueprint can hold (mod-support §3.3), with the item that places it: an item names it as its
    /// <c>place_result</c>, a rail planner lists it in <c>rails</c>, or its <c>placeable_by</c> names the item; the item
    /// isn't hidden; the entity isn't hidden, has <c>player-creation</c> and lacks <c>not-blueprintable</c>.
    /// </summary>
    public IReadOnlyDictionary<string, string> Blueprintable { get; private set; } = new Dictionary<string, string>();

    /// <summary>Items' order, tiles' items and what each building costs to place (docs/blueprint-setup.md §3.3, §3.5).</summary>
    public ItemCatalog Items { get; private set; } = ItemCatalog.Empty;

    public int EntityCount => _entities.Count;

    /// <summary>
    /// How fast the player's character mines (its <c>mining_speed</c>, 0.5 in the game): a building
    /// takes its <see cref="EntityInfo.MiningTime"/> over this to mine by hand.
    /// </summary>
    public double MiningSpeed { get; private set; } = 0.5;

    /// <summary>How long holding the right button over a building takes to remove it, as mining it by hand does; null when it can't be.</summary>
    public TimeSpan? MiningDuration(EntityInfo info) =>
        info.MiningTime is { } time ? TimeSpan.FromSeconds(time / MiningSpeed) : null;

    /// <summary>
    /// A prototype's <c>tile_width</c> and <c>tile_height</c>, when it gives either; the one it leaves out is its
    /// collision box's, rounded up, as the game fills it in (the railgun turret gives only its height).
    /// </summary>
    private static (int Width, int Height)? TilesOf(JsonElement p, Box box)
    {
        int? Read(string name) => p.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : null;
        int? w = Read("tile_width"), h = Read("tile_height");
        return w is null && h is null ? null : (w ?? (int)Placement.Tiles(box.Width), h ?? (int)Placement.Tiles(box.Height));
    }

    private static double? MiningTimeOf(JsonElement p) =>
        p.TryGetProperty("minable", out var m) && m.ValueKind == JsonValueKind.Object
            ? m.TryGetProperty("mining_time", out var t) && t.ValueKind == JsonValueKind.Number ? Math.Max(0, t.GetDouble()) : 0
            : null;

    private Dictionary<string, RecipeFluids> _fluidRecipes = new(StringComparer.Ordinal);
    private readonly HashSet<string> _recipes = new(StringComparer.Ordinal);

    /// <summary>The fluids a recipe takes and makes; null for no recipe, or one the game data doesn't know.</summary>
    public RecipeFluids? FluidsOf(string? recipe) =>
        recipe is null ? null : _fluidRecipes.TryGetValue(recipe, out var n) ? n : _recipes.Contains(recipe) ? NoFluids : null;

    private static readonly RecipeFluids NoFluids = new(0, 0, new HashSet<int>(), new HashSet<int>());

    private static Dictionary<string, RecipeFluids> ReadFluidRecipes(JsonElement raw, HashSet<string> names)
    {
        var result = new Dictionary<string, RecipeFluids>(StringComparer.Ordinal);
        if (!raw.TryGetProperty("recipe", out var recipes) || recipes.ValueKind != JsonValueKind.Object) return result;
        static (int Count, HashSet<int> Boxes, List<(string, int)> Names) Fluids(JsonElement r, string key)
        {
            int count = 0;
            var boxes = new HashSet<int>();
            var names = new List<(string, int)>();
            if (r.TryGetProperty(key, out var list) && list.ValueKind == JsonValueKind.Array)
                foreach (var i in list.EnumerateArray())
                    if (i.ValueKind == JsonValueKind.Object && i.TryGetProperty("type", out var t)
                        && t.ValueKind == JsonValueKind.String && t.GetString() == "fluid")
                    {
                        count++;
                        int box = i.TryGetProperty("fluidbox_index", out var index) && index.ValueKind == JsonValueKind.Number ? index.GetInt32() : 0;
                        if (box > 0) boxes.Add(box);
                        if (i.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String) names.Add((n.GetString()!, box));
                    }
            return (count, boxes, names);
        }
        foreach (var r in recipes.EnumerateObject())
        {
            names.Add(r.Name);
            if (r.Value.ValueKind != JsonValueKind.Object) continue;
            var (inputs, inBoxes, inNames) = Fluids(r.Value, "ingredients");
            var (outputs, outBoxes, outNames) = Fluids(r.Value, "results");
            if (inputs + outputs > 0) result[r.Name] = new RecipeFluids(inputs, outputs, inBoxes, outBoxes, inNames, outNames);
        }
        return result;
    }

    /// <summary>Recipes, modules and qualities, and what goes in what (<see cref="MachineSettings"/>).</summary>
    public MachineSettings Settings { get; private set; } = null!;

    private readonly Dictionary<string, IReadOnlyList<SpeakerInstrument>> _instruments = new(StringComparer.Ordinal);

    /// <summary>A programmable speaker's instruments, each with its notes, in the order <c>instrument_id</c> and <c>note_id</c> count them.</summary>
    public IReadOnlyList<SpeakerInstrument> Instruments(string speaker) => _instruments.GetValueOrDefault(speaker) ?? [];

    /// <summary>The first file a sound names: a filename, or its first variation's.</summary>
    private static string? FirstSoundFile(JsonElement sound) => sound.ValueKind switch
    {
        JsonValueKind.Object when sound.TryGetProperty("filename", out var f) && f.ValueKind == JsonValueKind.String => f.GetString(),
        JsonValueKind.Object when sound.TryGetProperty("variations", out var v) => FirstSoundFile(v),
        JsonValueKind.Array => sound.EnumerateArray().Select(FirstSoundFile).FirstOrDefault(x => x is not null),
        _ => null,
    };

    private static void ReadInstruments(JsonElement raw, Dictionary<string, IReadOnlyList<SpeakerInstrument>> into)
    {
        if (!raw.TryGetProperty("programmable-speaker", out var speakers) || speakers.ValueKind != JsonValueKind.Object) return;
        foreach (var sp in speakers.EnumerateObject())
        {
            if (!sp.Value.TryGetProperty("instruments", out var list) || list.ValueKind != JsonValueKind.Array) continue;
            var instruments = new List<SpeakerInstrument>();
            foreach (var ins in list.EnumerateArray())
            {
                string name = ins.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString()! : "";
                var notes = ins.TryGetProperty("notes", out var ns) && ns.ValueKind == JsonValueKind.Array
                    ? ns.EnumerateArray().Select(x => x.TryGetProperty("name", out var nn) && nn.ValueKind == JsonValueKind.String ? nn.GetString()! : "").ToList()
                    : [];
                var sounds = ins.TryGetProperty("notes", out var ns2) && ns2.ValueKind == JsonValueKind.Array
                    ? ns2.EnumerateArray().Select(x => x.TryGetProperty("sound", out var snd) ? FirstSoundFile(snd) : null).ToList()
                    : [];
                instruments.Add(new SpeakerInstrument(name, notes) { Sounds = sounds });
            }
            into[sp.Name] = instruments;
        }
    }

    /// <summary>Every technology that isn't hidden, in the game's order: a lab's research conditions pick one.</summary>
    public IReadOnlyList<TechnologyInfo> Technologies { get; private set; } = [];

    /// <summary>The game's shortcut bar buttons, in the bar's order (<see cref="Shortcut"/>).</summary>
    public IReadOnlyList<Shortcut> Shortcuts { get; private set; } = [];

    /// <summary>A technology by name; null when the game data has none.</summary>
    public TechnologyInfo? Technology(string name) => Technologies.FirstOrDefault(t => t.Name == name);

    private static List<TechnologyInfo> ReadTechnologies(JsonElement raw)
    {
        var list = new List<(string Order, TechnologyInfo Tech)>();
        if (!raw.TryGetProperty("technology", out var techs) || techs.ValueKind != JsonValueKind.Object) return [];
        foreach (var t in techs.EnumerateObject())
        {
            var p = t.Value;
            if (p.ValueKind != JsonValueKind.Object) continue;
            if (p.TryGetProperty("hidden", out var h) && h.ValueKind == JsonValueKind.True) continue;
            var icon = ReadIcon(p);
            if (icon.Count == 0) continue;
            bool infinite = p.TryGetProperty("max_level", out var max) && max.ValueKind == JsonValueKind.String && max.GetString() == "infinite";
            string order = p.TryGetProperty("order", out var o) && o.ValueKind == JsonValueKind.String ? o.GetString()! : "";
            list.Add((order, new TechnologyInfo(t.Name, icon, infinite)));
        }
        return list.OrderBy(x => x.Order, StringComparer.Ordinal).ThenBy(x => x.Tech.Name, StringComparer.Ordinal).Select(x => x.Tech).ToList();
    }

    /// <summary>Every signal the game's signal picker offers, by its tabs.</summary>
    public SignalCatalog Signals { get; private set; } = null!;

    /// <summary>The game's cursor boxes by kind ("regular", "not_allowed", "electricity", "pair", ...).</summary>
    public IReadOnlyDictionary<string, CursorBox> CursorBoxes { get; private set; } = new Dictionary<string, CursorBox>();

    /// <summary>Which building an upgrade planner may map to which (<see cref="UpgradeRules"/>).</summary>
    public UpgradeRules Upgrades { get; private set; } = UpgradeRules.Empty;

    /// <summary>The rail planner's costs per piece, from the rail prototypes (docs/m5-plan.md §4 A1).</summary>
    public RailCosts RailCosts { get; private set; } = RailCosts.Default;

    /// <summary>The yellow triangle the game draws where an inserter drops (<c>utility-sprites.indication_arrow</c>; it points up).</summary>
    public SpriteLayer? IndicationArrow { get; private set; }

    /// <summary>The yellow bar the game draws where an inserter picks up (<c>utility-sprites.indication_line</c>; it lies across).</summary>
    public SpriteLayer? IndicationLine { get; private set; }

    /// <summary>Alt mode's blue arrow at a fluid connection (<c>utility-sprites.fluid_indication_arrow</c>; it points up).</summary>
    public SpriteLayer? FluidArrow { get; private set; }

    /// <summary>Alt mode's arrow at a connection fluid goes both ways through (<c>fluid_indication_arrow_both_ways</c>).</summary>
    public SpriteLayer? FluidArrowBothWays { get; private set; }

    /// <summary>A pipe network's arrow at a machine's connection (<c>fluid_visualization_connection</c>): white, for tinting; it points up.</summary>
    public SpriteLayer? NetworkArrow { get; private set; }

    /// <summary>The same where fluid goes both ways (<c>..._both_ways</c>).</summary>
    public SpriteLayer? NetworkArrowBothWays { get; private set; }

    /// <summary>A pipe network's dash on each tile between two pipes to ground (<c>..._underground</c>): white, for tinting; it runs north to south.</summary>
    public SpriteLayer? NetworkUnderground { get; private set; }

    /// <summary>The red drop where two fluids meet (<c>fluid_mixing_icon</c>).</summary>
    public SpriteLayer? FluidMixing { get; private set; }

    /// <summary>The red drop on an overextended pipeline (<c>pipeline_disabled_icon</c>).</summary>
    public SpriteLayer? PipelineDisabled { get; private set; }

    /// <summary>How far a pipeline may span, in tiles (<c>utility-constants.default_pipeline_extent</c>), where its boxes don't say.</summary>
    public double PipelineExtent { get; private set; } = 320;

    /// <summary>The least that any pipeline may span: the default, or a mod's box's own if that is less.</summary>
    public double LeastPipelineExtent { get; private set; } = 320;

    private readonly Dictionary<string, Tint> _fluidColors = new(StringComparer.Ordinal);

    /// <summary>
    /// The colour the game shows a fluid's network in: its <c>base_color</c> with the saturation less 0.1 and the value 0.8
    /// (measured on nine fluids, docs/pipe-network.md §4); grey when no fluid is known.
    /// </summary>
    public Tint NetworkColor(string? fluid) =>
        fluid is not null && _fluidColors.TryGetValue(fluid, out var c) ? PipeNetworks.ColorOf(c) : PipeNetworks.UnknownColor;

    /// <summary>The colours blocks of track show in with a signal in hand (<c>utility-constants.rail_segment_colors</c>), in the game's order.</summary>
    public IReadOnlyList<Tint> RailSegmentColors { get; private set; } = [];

    /// <summary>
    /// The marks on free spots with a signal or stop in hand (<c>utility-sprites</c>): a signal spot's green square,
    /// the grey one on a spot the too-close rule closes, a stop spot's, and the legs (upright) that join them to the track.
    /// </summary>
    public SpriteLayer? SignalSpotMark { get; private set; }
    public SpriteLayer? ClosedSignalSpotMark { get; private set; }
    public SpriteLayer? StopSpotMark { get; private set; }
    public SpriteLayer? SpotMarkLeg { get; private set; }
    public SpriteLayer? ClosedSpotMarkLeg { get; private set; }

    /// <summary>The mark of a filter that takes any quality (<c>utility-sprites.any_quality</c>).</summary>
    public IconLayer? AnyQuality { get; private set; }

    private static List<Tint> ReadSegmentColors(JsonElement raw)
    {
        var result = new List<Tint>();
        if (!raw.TryGetProperty("utility-constants", out var constants) || constants.ValueKind != JsonValueKind.Object) return result;
        foreach (var c in constants.EnumerateObject())
            if (c.Value.TryGetProperty("rail_segment_colors", out var colors) && colors.ValueKind == JsonValueKind.Array)
            {
                foreach (var color in colors.EnumerateArray())
                {
                    double Part(int i, string name) => color.ValueKind == JsonValueKind.Array
                        ? (color.GetArrayLength() > i ? color[i].GetDouble() : 1)
                        : color.TryGetProperty(name, out var v) ? v.GetDouble() : 1;
                    double r = Part(0, "r"), g = Part(1, "g"), b = Part(2, "b");
                    if (r > 1 || g > 1 || b > 1) (r, g, b) = (r / 255, g / 255, b / 255);
                    result.Add(new Tint(r, g, b, 1));
                }
                break;
            }
        return result;
    }

    private static SpriteLayer? ReadUtilitySprite(JsonElement raw, string name)
    {
        if (!raw.TryGetProperty("utility-sprites", out var utility) || utility.ValueKind != JsonValueKind.Object) return null;
        foreach (var u in utility.EnumerateObject())
            if (u.Value.TryGetProperty(name, out var sprite) && sprite.ValueKind == JsonValueKind.Object)
                return SpriteReader.ReadLayer(sprite, 0);
        return null;
    }

    private static Dictionary<string, CursorBox> ReadCursorBoxes(JsonElement raw)
    {
        var result = new Dictionary<string, CursorBox>(StringComparer.Ordinal);
        if (!raw.TryGetProperty("utility-sprites", out var utility) || utility.ValueKind != JsonValueKind.Object) return result;
        foreach (var u in utility.EnumerateObject())
        {
            if (!u.Value.TryGetProperty("cursor_box", out var boxes) || boxes.ValueKind != JsonValueKind.Object) continue;
            foreach (var kind in boxes.EnumerateObject())
            {
                if (kind.Value.ValueKind != JsonValueKind.Array) continue;
                SpriteLayer? whole = null;
                double w = 0, h = 0;
                var corners = new List<(double, SpriteLayer)>();
                foreach (var entry in kind.Value.EnumerateArray())
                {
                    if (!entry.TryGetProperty("sprite", out var s) || SpriteReader.ReadLayer(s, 0) is not { } layer) continue;
                    if (entry.TryGetProperty("is_whole_box", out var iw) && iw.ValueKind == JsonValueKind.True)
                    {
                        whole = layer;
                        w = entry.TryGetProperty("side_length", out var sl) && sl.ValueKind == JsonValueKind.Number ? sl.GetDouble() : 1;
                        h = entry.TryGetProperty("side_height", out var sh) && sh.ValueKind == JsonValueKind.Number ? sh.GetDouble() : w;
                    }
                    else if (entry.TryGetProperty("max_side_length", out var m) && m.ValueKind == JsonValueKind.Number)
                        corners.Add((m.GetDouble(), layer));
                }
                corners.Sort((a, b) => a.Item1.CompareTo(b.Item1));
                if (whole is not null || corners.Count > 0) result.TryAdd(kind.Name, new CursorBox(whole, w, h, corners));
            }
            break;
        }
        return result;
    }

    private static PoleInfo PoleOf(JsonElement p) => new(
        p.TryGetProperty("maximum_wire_distance", out var r) && r.ValueKind == JsonValueKind.Number ? r.GetDouble() : 0,
        p.TryGetProperty("auto_connect_up_to_n_wires", out var n) && n.ValueKind == JsonValueKind.Number ? n.GetInt32() : 5,
        !(p.TryGetProperty("rewire_neighbours_when_destroying", out var w) && w.ValueKind == JsonValueKind.False),
        p.TryGetProperty("supply_area_distance", out var s) && s.ValueKind == JsonValueKind.Number ? s.GetDouble() : 0);

    private static double ReadMiningSpeed(JsonElement raw)
    {
        if (raw.TryGetProperty("character", out var characters) && characters.ValueKind == JsonValueKind.Object)
            foreach (var c in characters.EnumerateObject())
                if (c.Value.TryGetProperty("mining_speed", out var s) && s.ValueKind == JsonValueKind.Number && s.GetDouble() > 0)
                    return s.GetDouble();
        return 0.5;
    }

    /// <summary>The collision layers, for reading masks and naming them.</summary>
    public CollisionLayers Layers { get; private set; } = new();

    /// <summary>The surfaces a blueprint can be for: the planets in the game's order, then the space platform.</summary>
    public IReadOnlyList<Surface> Surfaces { get; private set; } = [];

    /// <summary>The surface with this name ("nauvis", "space-platform", ...), or null.</summary>
    public Surface? FindSurface(string? name) => Surfaces.FirstOrDefault(s => s.Name == name);

    private readonly Dictionary<string, CollisionMask> _tileMasks = new(StringComparer.Ordinal);

    /// <summary>A tile's collision mask, or null for a tile the dump doesn't have.</summary>
    public CollisionMask? TileMask(string name) => _tileMasks.TryGetValue(name, out var m) ? m : null;

    /// <summary>The game's starter platform (the hub and its foundation), or null without Space Age.</summary>
    public StarterPlatform? Starter { get; private set; }

    private readonly HashSet<string> _uncoverable = new(StringComparer.Ordinal);

    /// <summary>Whether another tile may be laid over this one (platform foundation may not: <c>allows_being_covered</c>).</summary>
    public bool CanBeCovered(string tile) => !_uncoverable.Contains(tile);

    /// <summary>The tile a space platform has wherever it has no foundation.</summary>
    public CollisionMask EmptySpace => TileMask("empty-space") ?? default;

    public EntityInfo? Find(string name) => _entities.GetValueOrDefault(name);

    /// <summary>A tile's colour on the map, or null for a tile the dump doesn't have.</summary>
    public (byte R, byte G, byte B)? TileColor(string name) =>
        _tileColors.TryGetValue(name, out var c) ? c : null;

    /// <summary>A tile's art, or null for a tile the dump doesn't have or that has none.</summary>
    public TileArt? TileArtOf(string name) => _tileArt.GetValueOrDefault(name);

    /// <summary>
    /// The icon for a signal, as blueprint icons name them: type "item" (the default when a
    /// signal has no type), "fluid", "virtual", "entity", "recipe", "space-location",
    /// "asteroid-chunk" or "quality". The first layer of the icon; null when unknown.
    /// </summary>
    public IconLayer? SignalIcon(string? type, string name) =>
        _signalIcons.GetValueOrDefault((type ?? "item", name));

    /// <summary>A quality's icon ("uncommon", "rare", ...), or null for normal and unknown names.</summary>
    public IconLayer? QualityIcon(string quality) =>
        quality == "normal" ? null : _qualityIcons.GetValueOrDefault(quality);

    /// <summary>A quality's mark, normal's grey dot included: what a filter's slot and alt mode draw beside a comparator
    /// (docs/quality-filters.md §5). Null for unknown names.</summary>
    public IconLayer? QualityMark(string quality) => _qualityIcons.GetValueOrDefault(quality);

    public static Prototypes Load(string dumpPath)
    {
        using var stream = File.OpenRead(dumpPath);
        using var doc = JsonDocument.Parse(stream, new JsonDocumentOptions { MaxDepth = 1024 });
        return Load(doc.RootElement);
    }

    public static Prototypes Load(JsonElement raw)
    {
        // Pass 1: what items place, and each placed entity's item (for its icon).
        var placedBy = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var type in raw.EnumerateObject())
        {
            if (type.Value.ValueKind != JsonValueKind.Object) continue;
            foreach (var proto in type.Value.EnumerateObject())
            {
                if (proto.Value.ValueKind != JsonValueKind.Object) continue;
                if (proto.Value.TryGetProperty("place_result", out var placed) && placed.ValueKind == JsonValueKind.String)
                    placedBy.TryAdd(placed.GetString()!, proto.Value);
                if (proto.Value.TryGetProperty("rails", out var rails) && rails.ValueKind == JsonValueKind.Array)
                    foreach (var rail in rails.EnumerateArray())
                        if (rail.ValueKind == JsonValueKind.String)
                            placedBy.TryAdd(rail.GetString()!, proto.Value);
            }
        }

        // Collision layers in the game's order, then each type's default mask.
        var collisionLayers = new CollisionLayers();
        if (raw.TryGetProperty("collision-layer", out var layerProtos) && layerProtos.ValueKind == JsonValueKind.Object)
            foreach (var layer in layerProtos.EnumerateObject()) collisionLayers.Bit(layer.Name);
        var defaultMasks = new Dictionary<string, CollisionMask>(StringComparer.Ordinal);
        if (raw.TryGetProperty("utility-constants", out var constants) && constants.ValueKind == JsonValueKind.Object)
            foreach (var c in constants.EnumerateObject())
                if (c.Value.TryGetProperty("default_collision_masks", out var masks) && masks.ValueKind == JsonValueKind.Object)
                    foreach (var m in masks.EnumerateObject())
                        if (m.Value.ValueKind == JsonValueKind.Object) defaultMasks.TryAdd(m.Name, collisionLayers.Read(m.Value));

        var capacityBonus = InserterArt.CapacityBonus(raw);

        // Pass 2: every prototype with a collision box is an entity.
        var entities = new Dictionary<string, EntityInfo>(StringComparer.Ordinal);
        foreach (var type in raw.EnumerateObject())
        {
            if (type.Value.ValueKind != JsonValueKind.Object) continue;
            foreach (var proto in type.Value.EnumerateObject())
            {
                var p = proto.Value;
                if (p.ValueKind != JsonValueKind.Object || !p.TryGetProperty("collision_box", out var cb)) continue;
                if (!TryReadBox(cb, out Box box)) continue;
                // The ramp's box is the engine's, 3.2 by 15.2 (RailRampPrototype::collision_box in the API docs), not the dump's (D3).
                if (type.Name == "rail-ramp") box = new Box(-1.6, -7.6, 1.6, 7.6);

                bool placeable = placedBy.TryGetValue(proto.Name, out var item);
                var icon = ReadIcon(p);
                if (icon.Count == 0 && placeable) icon = ReadIcon(item);
                // Pictures are read now, for placeable entities only, so drawing never touches JSON.
                var sprites = placeable ? EntityGraphics.Read(type.Name, p) : null;
                var platformSprites = placeable ? EntityGraphics.ReadPlatform(type.Name, p) : null;
                var connections = placeable ? EntityGraphics.ReadConnections(type.Name, p, platform: false) : null;
                var platformConnections = placeable ? EntityGraphics.ReadConnections(type.Name, p, platform: true) : null;
                var wirePoints = placeable ? EntityGraphics.ReadWirePoints(p) : null;
                var circuitConnector = placeable ? EntityGraphics.ReadCircuitConnector(p) : null;
                int grid = p.TryGetProperty("build_grid_size", out var g) && g.ValueKind == JsonValueKind.Number ? Math.Max(1, g.GetInt32()) : 1;
                // The API: build_grid_size is "internally forced to be 2" for these, so the dump leaves it out (m5-plan C4).
                // Not the rail support: it already pastes on 2 (PasteGrid), and in hand it snaps to support spots (stage D).
                if (type.Name is "train-stop" or "cargo-bay") grid = 2;
                int directions = DirectionsOf(type.Name, p, sprites);
                entities.TryAdd(proto.Name, new EntityInfo(proto.Name, type.Name, box, icon, placeable, sprites, platformSprites,
                    connections, platformConnections, wirePoints, circuitConnector, directions, grid,
                    PlacedTurnOf(type.Name, p, directions, box),
                    placeable && type.Name == "transport-belt" ? BeltArt.Read(p) : null,
                    placeable && type.Name == "underground-belt" ? UndergroundArt.Read(p) : null,
                    placeable && type.Name is "splitter" or "lane-splitter" ? SplitterArt.Read(p) : null,
                    placeable ? ReadRules(type.Name, p, collisionLayers, defaultMasks) : null,
                    MiningTimeOf(p),
                    type.Name == "electric-pole" ? PoleOf(p) : null,
                    p.TryGetProperty("selection_box", out var sb) && TryReadBox(sb, out Box selection) ? selection : null,
                    p.TryGetProperty("energy_source", out var es) && es.ValueKind == JsonValueKind.Object
                        && es.TryGetProperty("type", out var est) && est.ValueKind == JsonValueKind.String && est.GetString() == "electric",
                    MirrorsOf(type.Name, p), !NeverFlips.Contains(type.Name),
                    placeable ? EntityGraphics.ReadFlipped(type.Name, p) : null,
                    placeable ? EntityGraphics.ReadCircuitConnector(p, "circuit_connector_flipped") : null,
                    placeable ? FluidPort.Read(type.Name, p) : null,
                    p.TryGetProperty("fluid_boxes_off_when_no_fluid_recipe", out var off) && off.ValueKind == JsonValueKind.True,
                    !placeable ? null : type.Name is "pipe" or "infinity-pipe" ? PipeArt.Read(p) : type.Name == "heat-pipe" ? PipeArt.ReadHeat(p) : null,
                    placeable && type.Name == "pipe-to-ground" ? FluidPort.UndergroundReach(p) : 0,
                    placeable && type.Name == "wall" ? WallArt.Read(p) : null,
                    placeable && type.Name == "gate" ? GateArt.Read(p) : null,
                    placeable && p.TryGetProperty("fast_replaceable_group", out var frg) && frg.ValueKind == JsonValueKind.String
                        && frg.GetString() is { Length: > 0 } group ? group : null,
                    placeable && type.Name == "inserter" ? InserterArt.Read(p, capacityBonus) : null,
                    placeable ? AltIcons.Read(type.Name, p) : null,
                    placeable ? MachineRules.Read(type.Name, p) : null,
                    placeable ? CircuitWiring.Read(type.Name, p, type.Name == "electric-pole" ? PoleOf(p) : null) : null,
                    p.TryGetProperty("inventory_size", out var inv) && inv.ValueKind == JsonValueKind.Number ? inv.GetInt32() : 0,
                    p.TryGetProperty("filter_count", out var fc) && fc.ValueKind == JsonValueKind.Number ? fc.GetInt32() : 0,
                    LogisticInfo.Read(type.Name, p),
                    p.TryGetProperty("inventory_size_bonus", out var ib) && ib.ValueKind == JsonValueKind.Number ? ib.GetInt32() : 0,
                    SlotCounts.Read(raw, p),
                    type.Name == "power-switch" && p.TryGetProperty("wire_max_distance", out var wmd) && wmd.ValueKind == JsonValueKind.Number ? wmd.GetDouble() : 0,
                    // The game's own paste refuses a prototype that sets this false (mod-support §7).
                    !(p.TryGetProperty("allow_copy_paste", out var acp) && acp.ValueKind == JsonValueKind.False),
                    placeable && Rails.ShapeOf(type.Name) is not null ? RailArt.Read(p) : null,
                    RollingStockArt.Read(type.Name, p),
                    TilesOf(p, box),
                    placeable && type.Name is "rail-signal" or "rail-chain-signal" ? SignalArt.Read(p) : null,
                    placeable && type.Name == "rail-support" ? RailSupportArt.Read(p) : null,
                    // How far along the track a support or ramp holds elevated track up (D3).
                    p.TryGetProperty("support_range", out var range) && range.ValueKind == JsonValueKind.Number ? range.GetDouble() : 0,
                    SelectionPriorityOf(type.Name, p),
                    placeable ? VehicleArt.Read(type.Name, p, raw) : null,
                    placeable && type.Name == "beacon" ? BeaconArt.Read(p) : null)
                {
                    Reach = BeaconAreas.ReadReach(type.Name, p),
                    TakesBeacons = BeaconAreas.ReadTakes(type.Name, p),
                    Range = TurretRanges.Read(type.Name, p, raw),
                    Robots = RoboportInfo.Read(type.Name, p),
                    Links = placeable && type.Name == "fusion-reactor" ? ReactorLinks.Read(p) : null,
                    Switched = placeable ? EntityGraphics.ReadSwitched(p) : null,
                    InputArms = placeable && type.Name == "fusion-generator" ? EntityGraphics.ReadInputs(p) : null,
                    Underpipe = placeable && type.Name == "pipe-to-ground" ? FluidPort.ReadUnderground(p) : null,
                    UnderpipeLine = placeable && type.Name == "pipe-to-ground" ? FluidPort.FourWays(p, "visualization") : null,
                    UnderpipeBadLine = placeable && type.Name == "pipe-to-ground" ? FluidPort.FourWays(p, "disabled_visualization") : null,
                });
            }
        }
        var tileColors = new Dictionary<string, (byte, byte, byte)>(StringComparer.Ordinal);
        if (raw.TryGetProperty("tile", out var tiles) && tiles.ValueKind == JsonValueKind.Object)
            foreach (var tile in tiles.EnumerateObject())
                if (tile.Value.TryGetProperty("map_color", out var color) && TryReadColor(color, out var rgb))
                    tileColors[tile.Name] = rgb;

        var qualityIcons = new Dictionary<string, IconLayer>(StringComparer.Ordinal);
        if (raw.TryGetProperty("quality", out var qualities) && qualities.ValueKind == JsonValueKind.Object)
            foreach (var quality in qualities.EnumerateObject())
                if (ReadIcon(quality.Value) is [var first, ..])
                    qualityIcons[quality.Name] = first;

        var result = new Prototypes(entities, tileColors, qualityIcons) { Layers = collisionLayers };
        if (tiles.ValueKind == JsonValueKind.Object)
            foreach (var tile in tiles.EnumerateObject())
                if (tile.Value.TryGetProperty("collision_mask", out var mask) && mask.ValueKind == JsonValueKind.Object)
                {
                    result._tileMasks[tile.Name] = collisionLayers.Read(mask);
                    if (tile.Value.TryGetProperty("allows_being_covered", out var c) && c.ValueKind == JsonValueKind.False)
                        result._uncoverable.Add(tile.Name);
                }
        result.Surfaces = ReadSurfaces(raw);
        result.Starter = ReadStarter(raw, entities);
        result.MiningSpeed = ReadMiningSpeed(raw);
        result.CursorBoxes = ReadCursorBoxes(raw);
        result.IndicationArrow = ReadUtilitySprite(raw, "indication_arrow");
        result.IndicationLine = ReadUtilitySprite(raw, "indication_line");
        result.FluidArrow = ReadUtilitySprite(raw, "fluid_indication_arrow");
        result.FluidArrowBothWays = ReadUtilitySprite(raw, "fluid_indication_arrow_both_ways");
        result.NetworkArrow = ReadUtilitySprite(raw, "fluid_visualization_connection");
        result.NetworkArrowBothWays = ReadUtilitySprite(raw, "fluid_visualization_connection_both_ways");
        result.NetworkUnderground = ReadUtilitySprite(raw, "fluid_visualization_connection_underground");
        result.FluidMixing = ReadUtilitySprite(raw, "fluid_mixing_icon");
        result.PipelineDisabled = ReadUtilitySprite(raw, "pipeline_disabled_icon");
        if (raw.TryGetProperty("utility-constants", out var utility) && utility.ValueKind == JsonValueKind.Object)
            foreach (var c in utility.EnumerateObject())
                if (c.Value.TryGetProperty("default_pipeline_extent", out var extent) && extent.ValueKind == JsonValueKind.Number)
                    result.PipelineExtent = extent.GetDouble();
        result.LeastPipelineExtent = entities.Values.SelectMany(e => (e.Ports?.Select(p => p.PipelineExtent) ?? []).Append(e.Underpipe?.PipelineExtent))
            .OfType<double>().Append(result.PipelineExtent).Min();
        if (raw.TryGetProperty("fluid", out var fluids) && fluids.ValueKind == JsonValueKind.Object)
            foreach (var fluid in fluids.EnumerateObject())
                if (fluid.Value.TryGetProperty("base_color", out var baseColor)) result._fluidColors[fluid.Name] = SpriteReader.ReadColor(baseColor);
        result.SignalSpotMark = ReadUtilitySprite(raw, "rail_signal_placement_indicator");
        result.ClosedSignalSpotMark = ReadUtilitySprite(raw, "grey_rail_signal_placement_indicator");
        result.StopSpotMark = ReadUtilitySprite(raw, "train_stop_placement_indicator");
        result.SpotMarkLeg = ReadUtilitySprite(raw, "placement_indicator_leg");
        result.ClosedSpotMarkLeg = ReadUtilitySprite(raw, "grey_placement_indicator_leg");
        result.RailSegmentColors = ReadSegmentColors(raw);
        if (ReadUtilitySprite(raw, "any_quality") is { } anyQuality) result.AnyQuality = new IconLayer(anyQuality.File, 64);
        result._fluidRecipes = ReadFluidRecipes(raw, result._recipes);
        if (tiles.ValueKind == JsonValueKind.Object)
            foreach (var tile in tiles.EnumerateObject())
                if (ReadTileArt(tile.Value) is { } art) result._tileArt[tile.Name] = art;
        ReadSignalIcons(raw, entities, result._signalIcons);
        result.Settings = MachineSettings.Read(raw, ReadIcon);
        result.Signals = SignalCatalog.Read(raw, ReadIcon);
        result.Technologies = ReadTechnologies(raw);
        result.Shortcuts = Shortcut.Read(raw);
        ReadInstruments(raw, result._instruments);
        result.Palette = ReadPalette(raw, entities, collisionLayers);
        result.Blueprintable = ReadBlueprintable(raw);
        result.Items = ItemCatalog.Read(raw);
        result.Upgrades = UpgradeRules.Read(raw, collisionLayers, defaultMasks);
        result.RailCosts = RailCosts.Read(raw);
        ReadEquipment(raw, result._equipment);
        return result;
    }

    private readonly Dictionary<string, EquipmentArt> _equipment = new(StringComparer.Ordinal);

    /// <summary>A piece of equipment by name (any of the equipment types), as an equipment grid draws it; null for none.</summary>
    public EquipmentArt? Equipment(string name) => _equipment.GetValueOrDefault(name);

    private HashSet<string>? _equipmentItems;

    /// <summary>The items a grid gives back for its pieces: each equipment's <c>take_result</c>, else its own name.</summary>
    public IReadOnlySet<string> EquipmentItems => _equipmentItems ??= _equipment.Values.Select(e => e.Item).ToHashSet(StringComparer.Ordinal);

    /// <summary>Every equipment prototype: the types with a <c>shape</c> and a <c>sprite</c> (night-vision-equipment, roboport-equipment, ...).</summary>
    private static void ReadEquipment(JsonElement raw, Dictionary<string, EquipmentArt> into)
    {
        foreach (var type in raw.EnumerateObject())
        {
            if (!type.Name.EndsWith("equipment", StringComparison.Ordinal) || type.Value.ValueKind != JsonValueKind.Object) continue;
            foreach (var p in type.Value.EnumerateObject())
            {
                if (p.Value.ValueKind != JsonValueKind.Object || !p.Value.TryGetProperty("shape", out var shape) || shape.ValueKind != JsonValueKind.Object) continue;
                int w = shape.TryGetProperty("width", out var sw) && sw.ValueKind == JsonValueKind.Number ? sw.GetInt32() : 1;
                int h = shape.TryGetProperty("height", out var sh) && sh.ValueKind == JsonValueKind.Number ? sh.GetInt32() : 1;
                var sprite = p.Value.TryGetProperty("sprite", out var s) ? SpriteReader.ReadLayer(s, 0) : null;
                List<(int, int)>? points = null;
                if (shape.TryGetProperty("type", out var st) && st.ValueKind == JsonValueKind.String && st.GetString() == "manual"
                    && shape.TryGetProperty("points", out var pts) && pts.ValueKind == JsonValueKind.Array)
                {
                    points = [];
                    foreach (var pt in pts.EnumerateArray())
                        if (pt.ValueKind == JsonValueKind.Array && pt.GetArrayLength() >= 2) points.Add((pt[0].GetInt32(), pt[1].GetInt32()));
                        else if (pt.ValueKind == JsonValueKind.Object && pt.TryGetProperty("x", out var px) && pt.TryGetProperty("y", out var py))
                            points.Add((px.GetInt32(), py.GetInt32()));
                }
                into[p.Name] = new EquipmentArt(w, h, sprite)
                {
                    Categories = p.Value.TryGetProperty("categories", out var cs) && cs.ValueKind == JsonValueKind.Array
                        ? cs.EnumerateArray().Where(c => c.ValueKind == JsonValueKind.String).Select(c => c.GetString()!).ToList() : [],
                    Points = points,
                    Item = p.Value.TryGetProperty("take_result", out var tr) && tr.ValueKind == JsonValueKind.String ? tr.GetString()! : p.Name,
                };
            }
        }
    }

    /// <summary>The buildings a blueprint can hold, each with the item that places it (see <see cref="Blueprintable"/>).</summary>
    internal static Dictionary<string, string> ReadBlueprintable(JsonElement raw)
    {
        static bool Flag(JsonElement e, string flag) =>
            e.TryGetProperty("flags", out var f) && f.ValueKind == JsonValueKind.Array
            && f.EnumerateArray().Any(x => x.ValueKind == JsonValueKind.String && x.GetString() == flag);
        static bool Hidden(JsonElement e) => e.TryGetProperty("hidden", out var h) && h.ValueKind == JsonValueKind.True || Flag(e, "hidden");

        // Items (any prototype with a stack size or a place_result), hidden or not, and what each places.
        var items = new Dictionary<string, bool>(StringComparer.Ordinal); // name -> hidden
        var placedBy = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var type in raw.EnumerateObject())
        {
            if (type.Value.ValueKind != JsonValueKind.Object) continue;
            foreach (var proto in type.Value.EnumerateObject())
            {
                var p = proto.Value;
                if (p.ValueKind != JsonValueKind.Object || !p.TryGetProperty("stack_size", out _)) continue;
                bool hidden = Hidden(p);
                items.TryAdd(proto.Name, hidden);
                if (hidden) continue;
                if (p.TryGetProperty("place_result", out var placed) && placed.ValueKind == JsonValueKind.String)
                    placedBy.TryAdd(placed.GetString()!, proto.Name);
                if (p.TryGetProperty("rails", out var rails) && rails.ValueKind == JsonValueKind.Array)
                    foreach (var rail in rails.EnumerateArray())
                        if (rail.ValueKind == JsonValueKind.String) placedBy.TryAdd(rail.GetString()!, proto.Name);
            }
        }

        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var type in raw.EnumerateObject())
        {
            if (type.Value.ValueKind != JsonValueKind.Object) continue;
            foreach (var proto in type.Value.EnumerateObject())
            {
                var p = proto.Value;
                if (p.ValueKind != JsonValueKind.Object || !p.TryGetProperty("collision_box", out _)) continue;
                if (Hidden(p) || !Flag(p, "player-creation") || Flag(p, "not-blueprintable")) continue;
                string? item = placedBy.GetValueOrDefault(proto.Name);
                if (item is null && p.TryGetProperty("placeable_by", out var by))
                {
                    var choices = by.ValueKind == JsonValueKind.Array ? by.EnumerateArray().ToList() : [by];
                    item = choices.Select(c => c.ValueKind == JsonValueKind.Object && c.TryGetProperty("item", out var i) && i.ValueKind == JsonValueKind.String ? i.GetString() : null)
                        .FirstOrDefault(i => i is not null && items.TryGetValue(i, out bool hidden) && !hidden);
                }
                if (item is not null) result.TryAdd(proto.Name, item);
            }
        }
        return result;
    }

    /// <summary>A building's collision mask (its own, or its type's default), surface conditions and tile rules.</summary>
    /// <summary>
    /// <c>selection_priority</c>, which decides what the cursor picks where several selection boxes overlap; the default
    /// is 50, and rails' own defaults are 45 on the ground and 55 elevated (the API docs; m5-plan D4).
    /// </summary>
    private static int SelectionPriorityOf(string type, JsonElement p) =>
        p.TryGetProperty("selection_priority", out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32()
        : Rails.ShapeOf(type) is { Shape: not RailShape.Ramp } shape ? (shape.Elevated ? 55 : 45) : 50;

    private static PlacementRules ReadRules(string type, JsonElement p, CollisionLayers layers, Dictionary<string, CollisionMask> defaults)
    {
        var mask = p.TryGetProperty("collision_mask", out var own) && own.ValueKind == JsonValueKind.Object
            ? layers.Read(own)
            : defaults.GetValueOrDefault(type, defaults.GetValueOrDefault("assembling-machine"));
        var conditions = new List<SurfaceCondition>();
        if (p.TryGetProperty("surface_conditions", out var sc) && sc.ValueKind == JsonValueKind.Array)
            foreach (var c in sc.EnumerateArray())
                if (c.TryGetProperty("property", out var name) && name.ValueKind == JsonValueKind.String)
                    conditions.Add(new SurfaceCondition(name.GetString()!,
                        c.TryGetProperty("min", out var min) && min.ValueKind == JsonValueKind.Number ? min.GetDouble() : double.NegativeInfinity,
                        c.TryGetProperty("max", out var max) && max.ValueKind == JsonValueKind.Number ? max.GetDouble() : double.PositiveInfinity));
        var rules = new List<TileRule>();
        if (p.TryGetProperty("tile_buildability_rules", out var tb) && tb.ValueKind == JsonValueKind.Array)
            foreach (var r in tb.EnumerateArray())
            {
                if (!r.TryGetProperty("area", out var area) || !TryReadBox(area, out Box box)) continue;
                ulong Layers(string key) => r.TryGetProperty(key, out var m) && m.ValueKind == JsonValueKind.Object ? layers.Read(m).Layers : 0;
                rules.Add(new TileRule(box, Layers("required_tiles"), Layers("colliding_tiles")));
            }
        return new PlacementRules(mask, conditions, rules);
    }

    /// <summary>The planets, in the game's order, then the space platform; each property not given takes its default.</summary>
    private static IReadOnlyList<Surface> ReadSurfaces(JsonElement raw)
    {
        var defaults = new Dictionary<string, double>(StringComparer.Ordinal);
        if (raw.TryGetProperty("surface-property", out var props) && props.ValueKind == JsonValueKind.Object)
            foreach (var prop in props.EnumerateObject())
                if (prop.Value.TryGetProperty("default_value", out var v) && v.ValueKind == JsonValueKind.Number)
                    defaults[prop.Name] = v.GetDouble();
        Surface Make(string name, string title, bool platform, JsonElement p)
        {
            var values = new Dictionary<string, double>(defaults, StringComparer.Ordinal);
            if (p.TryGetProperty("surface_properties", out var sp) && sp.ValueKind == JsonValueKind.Object)
                foreach (var v in sp.EnumerateObject())
                    if (v.Value.ValueKind == JsonValueKind.Number) values[v.Name] = v.Value.GetDouble();
            return new Surface(name, title, platform, values, ReadIcon(p));
        }
        var surfaces = new List<Surface>();
        if (raw.TryGetProperty("planet", out var planets) && planets.ValueKind == JsonValueKind.Object)
            surfaces.AddRange(planets.EnumerateObject()
                .OrderBy(p => p.Value.TryGetProperty("order", out var o) && o.ValueKind == JsonValueKind.String ? o.GetString() : p.Name, StringComparer.Ordinal)
                .Select(p => Make(p.Name, Title(p.Name), false, p.Value)));
        if (raw.TryGetProperty("surface", out var others) && others.ValueKind == JsonValueKind.Object
            && others.TryGetProperty("space-platform", out var platform))
            surfaces.Add(Make("space-platform", "a space platform", true, platform));
        return surfaces;
    }

    /// <summary>The starter pack: the game's own, else the first a mod has; its hub is the entity its trigger creates.</summary>
    private static StarterPlatform? ReadStarter(JsonElement raw, Dictionary<string, EntityInfo> entities)
    {
        if (!raw.TryGetProperty("space-platform-starter-pack", out var packs) || packs.ValueKind != JsonValueKind.Object) return null;
        var all = packs.EnumerateObject().ToList();
        if (all.Count == 0) return null;
        var pack = (all.FirstOrDefault(p => p.Name == "space-platform-starter-pack").Value is { ValueKind: JsonValueKind.Object } own ? own : all[0].Value);
        string? hub = null;
        void Find(JsonElement e)
        {
            if (hub is not null) return;
            if (e.ValueKind == JsonValueKind.Object)
            {
                if (e.TryGetProperty("type", out var t) && t.ValueKind == JsonValueKind.String && t.GetString() == "create-entity"
                    && e.TryGetProperty("entity_name", out var n) && n.ValueKind == JsonValueKind.String && entities.ContainsKey(n.GetString()!))
                    hub = n.GetString();
                foreach (var p in e.EnumerateObject()) Find(p.Value);
            }
            else if (e.ValueKind == JsonValueKind.Array)
                foreach (var x in e.EnumerateArray()) Find(x);
        }
        if (pack.TryGetProperty("trigger", out var trigger)) Find(trigger);
        var tiles = new List<(string, int, int)>();
        if (pack.TryGetProperty("tiles", out var ts) && ts.ValueKind == JsonValueKind.Array)
            foreach (var t in ts.EnumerateArray())
                if (t.TryGetProperty("tile", out var name) && name.ValueKind == JsonValueKind.String
                    && t.TryGetProperty("position", out var pos) && pos.ValueKind == JsonValueKind.Array && pos.GetArrayLength() >= 2)
                    tiles.Add((name.GetString()!, pos[0].GetInt32(), pos[1].GetInt32()));
        return hub is null ? null : new StarterPlatform(hub, tiles);
    }

    /// <summary>A prototype name as a title: "nauvis" as "Nauvis", "my-world" as "My world".</summary>
    private static string Title(string name) => name.Length == 0 ? name : char.ToUpperInvariant(name[0]) + name[1..].Replace('-', ' ');

    /// <summary>Types drawn another way for now whose buildings turn (the rest of those don't, but gates go two ways).</summary>
    private static readonly HashSet<string> TurningSpecialTypes = new(StringComparer.Ordinal)
    {
        "transport-belt", "underground-belt", "splitter", "lane-splitter", "loader", "loader-1x1", "linked-belt",
        "pipe-to-ground", "inserter", "rail-ramp", "car",
    };

    /// <summary>Types whose pictures come in directions the game picks itself (a pole's look follows its wires), so R doesn't turn them.</summary>
    private static readonly HashSet<string> NeverTurn = new(StringComparer.Ordinal) { "electric-pole", "radar", "cargo-bay" };

    /// <summary>Types that turn whatever their pictures (a mod's combinator may draw the same picture every way).</summary>
    private static readonly HashSet<string> AlwaysTurn = new(StringComparer.Ordinal)
    {
        "constant-combinator", "arithmetic-combinator", "decider-combinator", "selector-combinator",
    };

    /// <summary>Turrets: the gun, laser, rocket and tesla turrets aim themselves and keep no facing; only a turret_base_has_direction (or 8-way) one does.</summary>
    private static readonly HashSet<string> TurretTypes = new(StringComparer.Ordinal) { "ammo-turret", "electric-turret", "fluid-turret", "turret" };

    /// <summary>
    /// Types that keep the game from flipping a blueprint holding them (their prototypes' <c>allows_flipping</c>
    /// is false in the running game; the dump doesn't hold it). Checked in game, 2026-12-19.
    /// </summary>
    private static readonly HashSet<string> NeverFlips = new(StringComparer.Ordinal)
    {
        "train-stop", "rail-signal", "rail-chain-signal", "thruster",
    };

    /// <summary>
    /// Whether a flip toggles its mirror: <c>use_mirroring</c> when the dump has it, else the game's
    /// defaults: true for inserters and mining drills, and for crafting machines that have a
    /// <c>vector_to_place_result</c> (none of the base game's do).
    /// </summary>
    private static bool MirrorsOf(string type, JsonElement p)
    {
        if (p.TryGetProperty("use_mirroring", out var m) && m.ValueKind is JsonValueKind.True or JsonValueKind.False)
            return m.ValueKind == JsonValueKind.True;
        if (type is "inserter" or "mining-drill") return true;
        return type is "assembling-machine" or "furnace" or "rocket-silo" && p.TryGetProperty("vector_to_place_result", out _);
    }

    /// <summary>Types the game never turns once placed (checked with its own rotate, 2026-12-19).</summary>
    private static readonly HashSet<string> FixedOncePlaced = new(StringComparer.Ordinal)
    {
        "straight-rail", "half-diagonal-rail", "curved-rail-a", "curved-rail-b", "legacy-straight-rail", "legacy-curved-rail",
        "elevated-straight-rail", "elevated-half-diagonal-rail", "elevated-curved-rail-a", "elevated-curved-rail-b",
        "rail-ramp", "rail-support", "rail-signal", "rail-chain-signal", "train-stop",
        "offshore-pump", "generator", "asteroid-collector", "ammo-turret", "electric-turret", "turret",
    };

    /// <summary>
    /// What R does to a placed building, by the game's own rotate: some types stay put; a building
    /// longer than it is wide only turns end for end; a crafting machine whose pipes show only for a
    /// fluid recipe needs a recipe; the rest turn as in hand.
    /// </summary>
    private static PlacedTurn PlacedTurnOf(string type, JsonElement p, int directions, Box box)
    {
        if (directions == 0 || FixedOncePlaced.Contains(type)) return PlacedTurn.None;
        if (type == "underground-belt") return PlacedTurn.Flip; // entrance and exit swap
        static double Tiles(double size) => Math.Max(1, Math.Ceiling(size - 0.01));
        if (Tiles(box.Width) != Tiles(box.Height)) return type == "assembling-machine" ? PlacedTurn.None : PlacedTurn.Flip;
        if (p.TryGetProperty("fluid_boxes_off_when_no_fluid_recipe", out var off) && off.ValueKind == JsonValueKind.True)
            return PlacedTurn.NeedsRecipe;
        return PlacedTurn.Full;
    }

    /// <summary>
    /// How many ways R turns a building. The running game knows (its prototypes' supports_direction
    /// and rotatable), but the dump holds only the data, so: flags first (not-rotatable, 8-way, 16-way,
    /// two_direction_only); then the types drawn as icons for now; then anything whose picture changes
    /// with its direction, or that has fluid connections (an assembling machine 2 takes fluid recipes),
    /// turns four ways.
    /// </summary>
    private static int DirectionsOf(string type, JsonElement p, IReadOnlyList<SpriteLayer>[]? sprites)
    {
        var flags = p.TryGetProperty("flags", out var f) && f.ValueKind == JsonValueKind.Array
            ? f.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()).ToHashSet()
            : [];
        if (flags.Contains("not-rotatable")) return 0;
        if (flags.Contains("building-direction-16-way")) return 16;
        if (flags.Contains("building-direction-8-way")) return 8;
        if (p.TryGetProperty("two_direction_only", out var two) && two.ValueKind == JsonValueKind.True) return 2;
        if (type == "gate") return 2;
        if (TurretTypes.Contains(type)
            && !(p.TryGetProperty("turret_base_has_direction", out var based) && based.ValueKind == JsonValueKind.True)) return 0;
        // A cargo bay that says it has a direction turns, with a picture each way (2.1's unloading bay, docs/vehicles.md §6).
        if (type == "cargo-bay" && p.TryGetProperty("has_direction", out var hd) && hd.ValueKind == JsonValueKind.True) return 4;
        if (NeverTurn.Contains(type)) return 0;
        if (AlwaysTurn.Contains(type)) return 4;
        if (EntityGraphics.SpecialTypes.Contains(type)) return TurningSpecialTypes.Contains(type) ? 4 : 0;
        foreach (var key in new[] { "fluid_box", "fluid_boxes", "input_fluid_box", "output_fluid_box" })
            if (p.TryGetProperty(key, out _)) return 4;
        if (sprites is null) return 0;
        for (int d = 1; d < sprites.Length; d++)
            if (!sprites[d].SequenceEqual(sprites[0])) return 4;
        return 0;
    }

    /// <summary>
    /// The palette: items whose place_result is a placeable building (not robots, vehicles that
    /// come in M5, or hidden items), by item group and subgroup, each sorted by its
    /// order string and then its name, as the game sorts them.
    /// </summary>
    private static IReadOnlyList<PaletteGroup> ReadPalette(JsonElement raw, Dictionary<string, EntityInfo> entities, CollisionLayers layers)
    {
        static string Str(JsonElement e, string name, string fallback = "") =>
            e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : fallback;
        static bool Hidden(JsonElement e) =>
            e.TryGetProperty("hidden", out var h) && h.ValueKind == JsonValueKind.True
            || e.TryGetProperty("flags", out var f) && f.ValueKind == JsonValueKind.Array && f.EnumerateArray().Any(x => x.ValueKind == JsonValueKind.String && x.GetString() == "hidden");

        var groups = new Dictionary<string, (string Order, IReadOnlyList<IconLayer> Icon)>(StringComparer.Ordinal);
        if (raw.TryGetProperty("item-group", out var ig) && ig.ValueKind == JsonValueKind.Object)
            foreach (var g in ig.EnumerateObject())
                groups[g.Name] = (Str(g.Value, "order"), ReadIcon(g.Value));
        var subgroups = new Dictionary<string, (string Group, string Order)>(StringComparer.Ordinal);
        if (raw.TryGetProperty("item-subgroup", out var isg) && isg.ValueKind == JsonValueKind.Object)
            foreach (var s in isg.EnumerateObject())
                subgroups[s.Name] = (Str(s.Value, "group", "other"), Str(s.Value, "order"));

        var items = new List<(string Group, string Subgroup, string Order, PaletteItem Item)>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var type in raw.EnumerateObject())
        {
            if (type.Value.ValueKind != JsonValueKind.Object) continue;
            foreach (var proto in type.Value.EnumerateObject())
            {
                var p = proto.Value;
                if (p.ValueKind != JsonValueKind.Object || Hidden(p)) continue;
                string subgroup = Str(p, "subgroup", "other");
                string group = subgroups.TryGetValue(subgroup, out var sg) ? sg.Group : "other";
                var icon = ReadIcon(p);
                if (TilePlacement.Read(proto.Name, p, layers) is { } tile)
                {
                    if (seen.Add(proto.Name)) items.Add((group, subgroup, Str(p, "order"), new PaletteItem(proto.Name, "", icon, tile)));
                    continue;
                }
                if (type.Name == "module")
                {
                    if (seen.Add(proto.Name)) items.Add((group, subgroup, Str(p, "order"), new PaletteItem(proto.Name, "", icon, Module: true)));
                    continue;
                }
                string placed = Str(p, "place_result");
                if (placed.Length == 0 || !entities.TryGetValue(placed, out var entity) || !entity.Placeable) continue;
                if (NotInBlueprints.Contains(entity.Type) || !seen.Add(proto.Name)) continue;
                items.Add((group, subgroup, Str(p, "order"), new PaletteItem(proto.Name, placed, icon.Count > 0 ? icon : entity.Icon)));
            }
        }

        return items
            .GroupBy(i => i.Group)
            .OrderBy(g => groups.TryGetValue(g.Key, out var info) ? info.Order : "", StringComparer.Ordinal).ThenBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => new PaletteGroup(g.Key, groups.TryGetValue(g.Key, out var info) ? info.Icon : [],
                g.GroupBy(i => i.Subgroup)
                    .OrderBy(s => subgroups.TryGetValue(s.Key, out var sg) ? sg.Order : "", StringComparer.Ordinal).ThenBy(s => s.Key, StringComparer.Ordinal)
                    .Select(s => (IReadOnlyList<PaletteItem>)s
                        .OrderBy(i => i.Order, StringComparer.Ordinal).ThenBy(i => i.Item.Item, StringComparer.Ordinal)
                        .Select(i => i.Item).ToList())
                    .ToList()))
            .ToList();
    }

    /// <summary>
    /// Placeable types the palette leaves out: robots fly off at once and a blueprint the game makes never holds
    /// one (docs/m4-design.md §7 B7). Cars, tanks and spidertrons are in it (docs/vehicles.md).
    /// </summary>
    private static readonly HashSet<string> NotInBlueprints = new(StringComparer.Ordinal)
    {
        "construction-robot", "logistic-robot", "combat-robot",
    };

    private static TileArt? ReadTileArt(JsonElement tile)
    {
        if (!tile.TryGetProperty("variants", out var v) || v.ValueKind != JsonValueKind.Object) return null;
        static TileVariants? Read(JsonElement e)
        {
            if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty("picture", out var pic) || pic.ValueKind != JsonValueKind.String) return null;
            int Int(string name, int fallback) => e.TryGetProperty(name, out var x) && x.ValueKind == JsonValueKind.Number ? x.GetInt32() : fallback;
            double Num(string name, double fallback) => e.TryGetProperty(name, out var x) && x.ValueKind == JsonValueKind.Number ? x.GetDouble() : fallback;
            return new TileVariants(pic.GetString()!, Math.Max(1, Int("count", 1)), Math.Max(1, Int("size", 1)), Num("scale", 1), Num("probability", 1));
        }
        var main = new List<TileVariants>();
        if (v.TryGetProperty("main", out var m) && m.ValueKind == JsonValueKind.Array)
            foreach (var e in m.EnumerateArray())
                if (Read(e) is { } variants) main.Add(variants);
        var material = v.TryGetProperty("material_background", out var mb) ? Read(mb) : null;
        return main.Count > 0 || material is not null ? new TileArt(main, material, ReadEdges(v)) : null;
    }

    private static readonly (string Name, EdgeKind Kind)[] EdgeNames =
    [
        ("side", EdgeKind.Side), ("outer_corner", EdgeKind.OuterCorner), ("inner_corner", EdgeKind.InnerCorner),
        ("double_side", EdgeKind.DoubleSide), ("u_transition", EdgeKind.U),
    ];

    /// <summary>
    /// The edge a tile draws into empty cells: only tiles whose transition background is drawn
    /// under the tiles (the space platform's underside). On a planet the ground under a blueprint
    /// is unknown, so other transitions aren't drawn.
    /// </summary>
    private static TileEdges? ReadEdges(JsonElement variants)
    {
        if (!variants.TryGetProperty("transition", out var tr) || tr.ValueKind != JsonValueKind.Object) return null;
        if (!(tr.TryGetProperty("draw_background_layer_under_tiles", out var under) && under.ValueKind == JsonValueKind.True)) return null;
        string? defaultSheet = Str(tr, "background_spritesheet") ?? Str(tr, "spritesheet");
        var background = new Dictionary<EdgeKind, EdgeSheet>();
        if (tr.TryGetProperty("background_layout", out var layout) && layout.ValueKind == JsonValueKind.Object)
            foreach (var (name, kind) in EdgeNames)
                if (ReadEdgeSheet(layout, name, defaultSheet) is { } sheet) background[kind] = sheet;
        EdgeSheet? hole = tr.TryGetProperty("overlay_layout", out var overlay) && overlay.ValueKind == JsonValueKind.Object
            ? ReadEdgeSheet(overlay, "o_transition", Str(tr, "overlay_spritesheet") ?? Str(tr, "spritesheet"))
            : null;
        return background.Count > 0 || hole is not null ? new TileEdges(background, hole) : null;
    }

    /// <summary>One kind's sheet from a TileTransitionVariantLayout: its own table, else the layout's name_* fields.</summary>
    private static EdgeSheet? ReadEdgeSheet(JsonElement layout, string name, string? defaultSheet)
    {
        layout.TryGetProperty(name, out var own);
        JsonElement? Get(string field) =>
            own.ValueKind == JsonValueKind.Object && own.TryGetProperty(field, out var x) ? x
            : layout.TryGetProperty(name + "_" + field, out var y) ? y
            : layout.TryGetProperty(field, out var z) ? z
            : null;
        double? Num(string field) => Get(field) is { ValueKind: JsonValueKind.Number } n ? n.GetDouble() : null;
        string? file = Get("spritesheet") is { ValueKind: JsonValueKind.String } s ? s.GetString() : defaultSheet;
        int count = (int)(Num("count") ?? 0);
        if (file is null || count <= 0) return null;
        return new EdgeSheet(file, count, Num("scale") ?? 1, (int)(Num("tile_height") ?? 1),
            (int)(Num("x") ?? 0) + (int)(Num("x_offset") ?? 0), (int)(Num("y") ?? 0) + (int)(Num("y_offset") ?? 0));
    }

    private static string? Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var x) && x.ValueKind == JsonValueKind.String ? x.GetString() : null;

    /// <summary>Every icon a blueprint's icons can name, by signal type and name.</summary>
    private static void ReadSignalIcons(JsonElement raw, Dictionary<string, EntityInfo> entities, Dictionary<(string, string), IconLayer> into)
    {
        void Add(string signalType, string name, JsonElement p)
        {
            if (ReadIcon(p) is [var first, ..]) into.TryAdd((signalType, name), first);
        }
        foreach (var type in raw.EnumerateObject())
        {
            if (type.Value.ValueKind != JsonValueKind.Object) continue;
            string? signalType = type.Name switch
            {
                "fluid" => "fluid",
                "virtual-signal" => "virtual",
                "space-location" or "planet" => "space-location",
                "asteroid-chunk" => "asteroid-chunk",
                "quality" => "quality",
                _ => null,
            };
            foreach (var proto in type.Value.EnumerateObject())
            {
                if (proto.Value.ValueKind != JsonValueKind.Object) continue;
                if (signalType is not null) Add(signalType, proto.Name, proto.Value);
                else if (proto.Value.TryGetProperty("stack_size", out _)) Add("item", proto.Name, proto.Value); // every kind of item has a stack size
            }
        }
        foreach (var e in entities.Values)
            if (e.Icon is [var first, ..]) into.TryAdd(("entity", e.Name), first);
        // A recipe without its own icon shows its main product's.
        if (raw.TryGetProperty("recipe", out var recipes) && recipes.ValueKind == JsonValueKind.Object)
            foreach (var recipe in recipes.EnumerateObject())
            {
                if (ReadIcon(recipe.Value) is [var own, ..])
                {
                    into.TryAdd(("recipe", recipe.Name), own);
                    continue;
                }
                string? product = recipe.Value.TryGetProperty("main_product", out var mp) && mp.ValueKind == JsonValueKind.String ? mp.GetString() : null;
                string productType = "item";
                if (product is null && recipe.Value.TryGetProperty("results", out var results) && results.ValueKind == JsonValueKind.Array
                    && results.GetArrayLength() > 0 && results[0].TryGetProperty("name", out var rn))
                {
                    product = rn.GetString();
                    if (results[0].TryGetProperty("type", out var rt) && rt.GetString() == "fluid") productType = "fluid";
                }
                if (product is not null && (into.GetValueOrDefault((productType, product)) ?? into.GetValueOrDefault(("item", product))) is { } icon)
                    into.TryAdd(("recipe", recipe.Name), icon);
            }
    }

    private static IReadOnlyList<IconLayer> ReadIcon(JsonElement p)
    {
        int defaultSize = p.TryGetProperty("icon_size", out var s) && s.TryGetInt32(out int size) ? size : 64;
        if (p.TryGetProperty("icons", out var icons) && icons.ValueKind == JsonValueKind.Array)
        {
            var layers = new List<IconLayer>();
            foreach (var layer in icons.EnumerateArray())
            {
                if (layer.TryGetProperty("icon", out var path) && path.ValueKind == JsonValueKind.String)
                {
                    int layerSize = layer.TryGetProperty("icon_size", out var ls) && ls.TryGetInt32(out int n) ? n : defaultSize;
                    layers.Add(new IconLayer(path.GetString()!, layerSize));
                }
            }
            if (layers.Count > 0) return layers;
        }
        if (p.TryGetProperty("icon", out var single) && single.ValueKind == JsonValueKind.String)
            return [new IconLayer(single.GetString()!, defaultSize)];
        return [];
    }

    /// <summary>Reads [r,g,b(,a)] or {r,g,b(,a)}, in 0-1 or 0-255 (the game takes 0-255 when any part is over 1).</summary>
    internal static bool TryReadColor(JsonElement e, out (byte R, byte G, byte B) rgb)
    {
        rgb = default;
        double r, g, b;
        if (e.ValueKind == JsonValueKind.Array && e.GetArrayLength() >= 3)
        {
            r = e[0].GetDouble();
            g = e[1].GetDouble();
            b = e[2].GetDouble();
        }
        else if (e.ValueKind == JsonValueKind.Object && e.TryGetProperty("r", out var er)
                 && e.TryGetProperty("g", out var eg) && e.TryGetProperty("b", out var eb))
        {
            r = er.GetDouble();
            g = eg.GetDouble();
            b = eb.GetDouble();
        }
        else return false;
        double k = r > 1 || g > 1 || b > 1 ? 1 : 255;
        rgb = ((byte)Math.Clamp(r * k, 0, 255), (byte)Math.Clamp(g * k, 0, 255), (byte)Math.Clamp(b * k, 0, 255));
        return true;
    }

    /// <summary>Reads [[x1,y1],[x2,y2]], or the same with {x,y} points, or {left_top, right_bottom}.</summary>
    internal static bool TryReadBox(JsonElement e, out Box box)
    {
        box = default;
        JsonElement a, b;
        if (e.ValueKind == JsonValueKind.Array && e.GetArrayLength() >= 2)
        {
            a = e[0];
            b = e[1];
        }
        else if (e.ValueKind == JsonValueKind.Object
                 && e.TryGetProperty("left_top", out a) && e.TryGetProperty("right_bottom", out b))
        {
        }
        else return false;

        if (!TryReadVector(a, out double x1, out double y1) || !TryReadVector(b, out double x2, out double y2))
            return false;
        box = new Box(Math.Min(x1, x2), Math.Min(y1, y2), Math.Max(x1, x2), Math.Max(y1, y2));
        return true;
    }

    private static bool TryReadVector(JsonElement e, out double x, out double y)
    {
        x = y = 0;
        if (e.ValueKind == JsonValueKind.Array && e.GetArrayLength() >= 2)
            return e[0].TryGetDouble(out x) && e[1].TryGetDouble(out y);
        if (e.ValueKind == JsonValueKind.Object && e.TryGetProperty("x", out var ex) && e.TryGetProperty("y", out var ey))
            return ex.TryGetDouble(out x) && ey.TryGetDouble(out y);
        return false;
    }
}
