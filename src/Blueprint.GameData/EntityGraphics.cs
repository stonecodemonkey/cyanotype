using System.Text.Json;

namespace Blueprint.GameData;

/// <summary>
/// Where each prototype type keeps its picture, and the layers that come out for each direction.
/// A slot is a property path; "a|b" means the first of a or b that exists; "{dir}" in a segment
/// is the direction's name ("north", ...), with the game's fallbacks; "*" walks every item of a list.
/// All slots of a type are drawn, in order.
/// </summary>
public static class EntityGraphics
{
    /// <summary>
    /// Types whose look depends on their neighbours or on more than a direction (M3 and M5 give
    /// them renderers), and vehicles, which take an orientation instead of a direction.
    /// Until then they draw as their icon.
    /// </summary>
    public static readonly IReadOnlySet<string> SpecialTypes = new HashSet<string>(StringComparer.Ordinal)
    {
        "transport-belt", "underground-belt", "splitter", "lane-splitter", "loader", "loader-1x1", "linked-belt",
        "pipe", "infinity-pipe", "heat-pipe", "wall", "gate", "inserter",
        "straight-rail", "curved-rail-a", "curved-rail-b", "half-diagonal-rail", "rail-ramp", "rail-support",
        "elevated-straight-rail", "elevated-curved-rail-a", "elevated-curved-rail-b", "elevated-half-diagonal-rail",
        "legacy-straight-rail", "legacy-curved-rail", "rail-signal", "rail-chain-signal",
        "locomotive", "cargo-wagon", "fluid-wagon", "artillery-wagon", "infinity-cargo-wagon", "car", "spider-vehicle",
        "plant",
        // Robots are placeable but fly off at once; blueprints never hold them.
        "construction-robot", "logistic-robot", "combat-robot",
    };

    private static readonly Dictionary<string, string[]> Slots = BuildTable();

    /// <summary>
    /// Types that look different on a space platform. The cargo bay's platform_graphics_set
    /// "renders on space platforms"; graphics_set is its planet look.
    /// </summary>
    private static readonly Dictionary<string, string[]> PlatformSlots = new(StringComparer.Ordinal)
    {
        ["cargo-bay"] = ["platform_graphics_set.picture|graphics_set.picture"],
    };

    /// <summary>Tried in order for a type not in the table; the first that gives layers is used.</summary>
    private static readonly string[] Fallback =
    [
        "graphics_set.animation", "graphics_set.idle_animation", "animation", "animations", "picture", "pictures",
        "sprites", "sprite", "structure", "graphics_set.structure", "base_picture", "idle_animation",
    ];

    private static Dictionary<string, string[]> BuildTable()
    {
        var t = new Dictionary<string, string[]>(StringComparer.Ordinal);
        void Add(string[] slots, params string[] types)
        {
            foreach (string type in types) t[type] = slots;
        }

        Add(["graphics_set.animation|graphics_set.idle_animation"],
            "assembling-machine", "furnace", "mining-drill", "agricultural-tower", "asteroid-collector", "thruster");
        Add(["graphics_set.animation_list.*.animation"], "beacon");
        // base_visualisation is one part (gun turret) or a list of parts (tesla turret).
        Add(["graphics_set.base_visualisation.animation|graphics_set.base_visualisation.*.animation|base_picture", "folded_animation"],
            "ammo-turret", "electric-turret", "fluid-turret");
        Add(["base_picture", "cannon_base_pictures", "cannon_barrel_pictures"], "artillery-turret");
        Add(["pictures.{dir}.structure"], "boiler");
        Add(["pictures.{dir}.animation|horizontal_animation"], "generator");
        Add(["animation"], "burner-generator");
        Add(["picture|pictures|animations"],
            "container", "infinity-container", "linked-container", "proxy-container", "electric-energy-interface",
            "heat-interface", "simple-entity-with-force", "simple-entity-with-owner", "solar-panel");
        Add(["animation|picture|robot_door.animation"], "logistic-container");
        Add(["pictures"], "electric-pole", "radar");
        Add(["picture_off"], "lamp");
        Add(["off_animation"], "lab");
        Add(["chargable_graphics.picture"], "accumulator", "lightning-attractor");
        Add(["lower_layer_picture", "picture"], "reactor");
        Add(["pictures.picture"], "storage-tank");
        Add(["pictures"], "pipe-to-ground");
        Add(["animations"], "pump", "valve");
        Add(["graphics_set.base_pictures", "graphics_set.animation"], "offshore-pump");
        Add(["sprites"], "arithmetic-combinator", "decider-combinator", "selector-combinator", "constant-combinator", "display-panel");
        Add(["power_on_animation"], "power-switch");
        Add(["sprite"], "programmable-speaker");
        Add(["base", "door_animation_up", "door_animation_down"], "roboport");
        Add(["animations", "top_animations"], "train-stop");
        Add(["picture_set"], "land-mine");
        Add(["graphics_set.picture", "graphics_set.animation"], "cargo-landing-pad", "space-platform-hub", "cargo-bay");
        Add(["graphics_set.structure"], "fusion-reactor");
        Add(["graphics_set.{dir}_graphics_set.animation"], "fusion-generator"); // its inputs' arms: ReadInputs
        Add(["shadow_sprite", "door_back_sprite", "door_front_sprite", "base_day_sprite", "base_front_sprite"], "rocket-silo");
        return t;
    }

    /// <summary>
    /// The layers for each of the four directions (north, east, south, west), or null when the
    /// type is drawn another way (see <see cref="SpecialTypes"/>) or no picture was found.
    /// </summary>
    public static IReadOnlyList<SpriteLayer>[]? Read(string type, JsonElement prototype) =>
        SpecialTypes.Contains(type) ? null : type == "train-stop" ? ReadTrainStop(prototype)
        : type == "beacon" && ReadBeacon(prototype) is { } beacon ? beacon : Read(Slots.GetValueOrDefault(type), prototype);

    /// <summary>
    /// A beacon's <c>animation_list</c>, each part in its own <c>render_layer</c>: the base lies under its modules
    /// (<see cref="BeaconArt"/>), the mast over them. Parts shown only while working are left out. Null without a list.
    /// </summary>
    private static IReadOnlyList<SpriteLayer>[]? ReadBeacon(JsonElement prototype)
    {
        if (!prototype.TryGetProperty("graphics_set", out var set) || set.ValueKind != JsonValueKind.Object
            || !set.TryGetProperty("animation_list", out var list) || list.ValueKind != JsonValueKind.Array) return null;
        var layers = new List<SpriteLayer>();
        foreach (var part in list.EnumerateArray())
        {
            if (part.ValueKind != JsonValueKind.Object || !part.TryGetProperty("animation", out var animation)
                || part.TryGetProperty("always_draw", out var always) && always.ValueKind == JsonValueKind.False) continue;
            string? name = part.TryGetProperty("render_layer", out var l) && l.ValueKind == JsonValueKind.String ? l.GetString() : null;
            SpriteReader.Read(animation, 0, layers, RenderLayers.Of(name));
        }
        return layers.Count == 0 ? null : [layers, layers, layers, layers];
    }

    /// <summary>
    /// A train stop (m5-plan §6 C4): the rail overlay (the platform across the rail) under everything on the track, the
    /// body, and the top over the trains, with its lights' daytime pictures (<c>light1</c>, <c>light2</c>: glows, drawn
    /// as the game's screenshots show them). The top's mask is drawn as an overlay tint in the prototype's colour; a
    /// stop's own <c>color</c> replaces it when drawn (<see cref="SpriteLayer.Overlay"/>).
    /// </summary>
    private static IReadOnlyList<SpriteLayer>[]? ReadTrainStop(JsonElement prototype)
    {
        var colour = prototype.TryGetProperty("color", out var c) && Prototypes.TryReadColor(c, out var rgb)
            ? new Tint(rgb.R / 255.0, rgb.G / 255.0, rgb.B / 255.0, 1) : new Tint(0.95, 0, 0, 1);
        int overlayLayer = RenderLayers.Of("floor"), topLayer = RenderLayers.Of("train-stop-top");
        var result = new IReadOnlyList<SpriteLayer>[4];
        bool any = false;
        for (int dir = 0; dir < 4; dir++)
        {
            var layers = new List<SpriteLayer>();
            var part = new List<SpriteLayer>();
            ReadSlot(prototype, "rail_overlay_animations", dir, part);
            layers.AddRange(part.Select(l => l with { Layer = overlayLayer }));
            ReadSlot(prototype, "animations", dir, layers);
            part.Clear();
            ReadSlot(prototype, "top_animations", dir, part);
            foreach (var l in part)
                layers.Add(l.RuntimeTint ? l with { Layer = topLayer, Tint = colour, RuntimeTint = false, Overlay = true } : l with { Layer = topLayer });
            foreach (string light in new[] { "light1", "light2" })
                if (prototype.TryGetProperty(light, out var lp) && lp.ValueKind == JsonValueKind.Object
                    && lp.TryGetProperty("picture", out var picture) && picture.ValueKind == JsonValueKind.Object
                    && picture.TryGetProperty(SpriteReader.DirectionNames[dir], out var sprite)
                    && SpriteReader.ReadLayer(sprite, 0, keepGlow: true) is { } glow)
                    layers.Add(glow with { Layer = topLayer });
            result[dir] = layers;
            any |= layers.Count > 0;
        }
        return any ? result : null;
    }

    /// <summary>
    /// The layers of a mirrored building, from its <c>graphics_set_flipped</c> read in place of its
    /// <c>graphics_set</c>; null when it has none (it looks the same mirrored).
    /// </summary>
    public static IReadOnlyList<SpriteLayer>[]? ReadFlipped(string type, JsonElement prototype)
    {
        if (!prototype.TryGetProperty("graphics_set_flipped", out var flipped) || flipped.ValueKind != JsonValueKind.Object
            || System.Text.Json.Nodes.JsonNode.Parse(prototype.GetRawText()) is not System.Text.Json.Nodes.JsonObject copy) return null;
        copy["graphics_set"] = System.Text.Json.Nodes.JsonNode.Parse(flipped.GetRawText());
        using var doc = JsonDocument.Parse(copy.ToJsonString());
        return Read(type, doc.RootElement.Clone());
    }

    /// <summary>
    /// A fusion generator's arms (<c>fluid_input_graphics</c>), by direction and then by input connection in the prototype's
    /// order: the game draws each only where something joins that input (its screenshots, 2026-12-29). Null for none.
    /// </summary>
    public static IReadOnlyList<SpriteLayer>[][]? ReadInputs(JsonElement prototype)
    {
        var result = new IReadOnlyList<SpriteLayer>[4][];
        for (int dir = 0; dir < 4; dir++)
        {
            result[dir] = [];
            foreach (var list in Walk(prototype, ["graphics_set", "{dir}_graphics_set", "fluid_input_graphics"], 0, dir))
                if (list.ValueKind == JsonValueKind.Array)
                    result[dir] = [.. list.EnumerateArray().Select(input =>
                    {
                        var layers = new List<SpriteLayer>();
                        if (input.ValueKind == JsonValueKind.Object && input.TryGetProperty("sprite", out var sprite)) SpriteReader.Read(sprite, 0, layers);
                        return (IReadOnlyList<SpriteLayer>)layers;
                    })];
        }
        return result.Any(d => d.Any(l => l.Count > 0)) ? result : null;
    }

    /// <summary>The layers on a space platform, or null when the type looks the same there.</summary>
    public static IReadOnlyList<SpriteLayer>[]? ReadPlatform(string type, JsonElement prototype) =>
        PlatformSlots.TryGetValue(type, out var slots) ? Read(slots, prototype) : null;

    private static IReadOnlyList<SpriteLayer>[]? Read(string[]? slots, JsonElement prototype)
    {
        var result = new IReadOnlyList<SpriteLayer>[4];
        bool any = false;
        for (int dir = 0; dir < 4; dir++)
        {
            var layers = new List<SpriteLayer>();
            if (slots is not null)
            {
                foreach (string slot in slots) ReadSlot(prototype, slot, dir, layers);
            }
            else
            {
                foreach (string path in Fallback)
                {
                    ReadSlot(prototype, path, dir, layers);
                    if (layers.Count > 0) break;
                }
            }
            ReadAlwaysDrawn(prototype, dir, layers);
            ReadHatches(prototype, layers);
            layers.InsertRange(0, ReadIntegrationPatch(prototype, dir));
            result[dir] = layers;
            any |= layers.Count > 0;
        }
        return any ? result : null;
    }

    /// <summary>
    /// The building's <c>integration_patch</c> (a Sprite4Way, on the prototype or in its <c>graphics_set</c>): the
    /// ground under it, drawn in <c>integration_patch_render_layer</c>, "lower-object" unless it says otherwise.
    /// A layer below the floor ("decals") draws with the floor. For some buildings it is all there is to see: a mod's
    /// wagon reader draws the game's empty sprite and puts its art here.
    /// </summary>
    internal static List<SpriteLayer> ReadIntegrationPatch(JsonElement prototype, int dir)
    {
        var found = new List<SpriteLayer>();
        foreach (var owner in new[] { prototype, prototype.TryGetProperty("graphics_set", out var set) ? set : default })
        {
            if (owner.ValueKind != JsonValueKind.Object || !owner.TryGetProperty("integration_patch", out var patch)) continue;
            string layerName = owner.TryGetProperty("integration_patch_render_layer", out var named) && named.ValueKind == JsonValueKind.String
                ? named.GetString()! : "lower-object";
            int layer = RenderLayers.Of(layerName);
            if (layer == RenderLayers.Object && layerName != "object") layer = RenderLayers.Of("floor"); // a ground layer the list doesn't have
            SpriteReader.Read(patch, dir, found, layer);
            break;
        }
        return found;
    }

    /// <summary>
    /// Working visualisations marked always_draw are part of the entity's look even when idle
    /// (the electric mining drill's body, the foundry's top, ...). Each has one "animation" or one
    /// per direction ("north_animation", ...; a missing direction means nothing is drawn there),
    /// optionally moved by "north_position" and so on. Status lamps (tinted by status) are left out.
    /// One with a <c>secondary_draw_order</c> below 0 goes under the rest (the pumpjack's pipes, under its jack).
    /// </summary>
    private static void ReadAlwaysDrawn(JsonElement prototype, int dir, List<SpriteLayer> into)
    {
        if (!prototype.TryGetProperty("graphics_set", out var set) || set.ValueKind != JsonValueKind.Object
            || !set.TryGetProperty("working_visualisations", out var list) || list.ValueKind != JsonValueKind.Array) return;
        var before = new List<(double Order, SpriteLayer Layer)>();
        foreach (var v in list.EnumerateArray())
        {
            if (!AlwaysDrawn(v) || SwitchedByName(v)) continue;
            if (v.TryGetProperty("apply_tint", out var tint) && tint.ValueKind == JsonValueKind.String && tint.GetString() == "status") continue;
            var (layers, order) = ReadVisualisation(v, dir);
            if (order < 0) before.AddRange(layers.Select(l => (order, l))); else into.AddRange(layers);
        }
        into.InsertRange(0, before.OrderBy(b => b.Order).Select(b => b.Layer));
    }

    private static bool AlwaysDrawn(JsonElement v) =>
        v.ValueKind == JsonValueKind.Object && v.TryGetProperty("always_draw", out var always) && always.ValueKind == JsonValueKind.True;

    private static bool SwitchedByName(JsonElement v) =>
        v.TryGetProperty("enabled_by_name", out var by) && by.ValueKind == JsonValueKind.True;

    /// <summary>A working visualisation's layers one way, where it stands on the building, and its <c>secondary_draw_order</c> that way (0 for none).</summary>
    private static (List<SpriteLayer> Layers, double Order) ReadVisualisation(JsonElement v, int dir)
    {
        string name = SpriteReader.DirectionNames[dir];
        var found = new List<SpriteLayer>();
        if (v.TryGetProperty(name + "_animation", out var picture) || v.TryGetProperty("animation", out picture)) SpriteReader.Read(picture, dir, found);
        (double dx, double dy) = v.TryGetProperty(name + "_position", out var pos) ? ReadVector(pos) : (0, 0);
        double order = (v.TryGetProperty(name + "_secondary_draw_order", out var o) || v.TryGetProperty("secondary_draw_order", out o))
            && o.ValueKind == JsonValueKind.Number ? o.GetDouble() : 0;
        if (dx != 0 || dy != 0) found = found.ConvertAll(l => l with { ShiftX = l.ShiftX + dx, ShiftY = l.ShiftY + dy });
        return (found, order);
    }

    /// <summary>
    /// The working visualisations shown only when a fluid connection switches them on (<c>enabled_by_name</c>), by
    /// name; null for none.
    /// </summary>
    public static IReadOnlyDictionary<string, SwitchedArt>? ReadSwitched(JsonElement prototype)
    {
        if (!prototype.TryGetProperty("graphics_set", out var set) || set.ValueKind != JsonValueKind.Object
            || !set.TryGetProperty("working_visualisations", out var list) || list.ValueKind != JsonValueKind.Array) return null;
        Dictionary<string, SwitchedArt>? result = null;
        foreach (var v in list.EnumerateArray())
        {
            if (!AlwaysDrawn(v) || !SwitchedByName(v) || !v.TryGetProperty("name", out var name) || name.ValueKind != JsonValueKind.String) continue;
            var ways = Enumerable.Range(0, 4).Select(dir => ReadVisualisation(v, dir)).ToList();
            (result ??= new(StringComparer.Ordinal))[name.GetString()!] =
                new SwitchedArt([.. ways.Select(w => (IReadOnlyList<SpriteLayer>)w.Layers)], [.. ways.Select(w => w.Order < 0)]);
        }
        return result;
    }

    /// <summary>Types that join their neighbours of these types through a connection tileset.</summary>
    public static readonly IReadOnlySet<string> ConnectedTypes = new HashSet<string>(StringComparer.Ordinal)
    {
        "space-platform-hub", "cargo-bay", "cargo-landing-pad",
    };

    /// <summary>
    /// The connection pieces of a hub, cargo bay or landing pad (graphics_set.connections, or on a
    /// platform the bay's platform_graphics_set.connections), or null when it has none.
    /// </summary>
    public static ConnectionSet? ReadConnections(string type, JsonElement prototype, bool platform)
    {
        if (!ConnectedTypes.Contains(type)) return null;
        JsonElement set = default;
        bool found = (platform && prototype.TryGetProperty("platform_graphics_set", out set) && set.ValueKind == JsonValueKind.Object)
            || (prototype.TryGetProperty("graphics_set", out set) && set.ValueKind == JsonValueKind.Object);
        if (!found || !set.TryGetProperty("connections", out var c) || c.ValueKind != JsonValueKind.Object
            || !c.TryGetProperty("tileset", out var tileset) || tileset.ValueKind != JsonValueKind.Array
            || !c.TryGetProperty("tileset_mapping", out var mapping) || mapping.ValueKind != JsonValueKind.Object) return null;

        var pieces = new List<IReadOnlyList<IReadOnlyList<IReadOnlyList<SpriteLayer>>>>();
        foreach (var piece in tileset.EnumerateArray())
        {
            var groups = new List<IReadOnlyList<IReadOnlyList<SpriteLayer>>>();
            if (piece.ValueKind == JsonValueKind.Array)
                foreach (var group in piece.EnumerateArray()) groups.Add(ReadVariations(group));
            pieces.Add(groups);
        }
        var map = new Dictionary<int, int[]>();
        foreach (var entry in mapping.EnumerateObject())
        {
            if (!int.TryParse(entry.Name, out int mask)) continue;
            map[mask] = entry.Value.ValueKind switch
            {
                JsonValueKind.Number => [entry.Value.GetInt32()],
                JsonValueKind.Array => entry.Value.EnumerateArray().Where(v => v.ValueKind == JsonValueKind.Number).Select(v => v.GetInt32()).ToArray(),
                _ => [],
            };
        }
        IReadOnlyList<IReadOnlyList<SpriteLayer>> Bridge(string name) =>
            c.TryGetProperty(name, out var b) ? ReadVariations(b) : [];
        return new ConnectionSet(pieces, map,
            Bridge("bridge_horizontal_narrow"), Bridge("bridge_horizontal_wide"),
            Bridge("bridge_vertical_narrow"), Bridge("bridge_vertical_wide"), Bridge("bridge_crossing"));
    }

    /// <summary>A list of variations, each a list of layered parts.</summary>
    private static IReadOnlyList<IReadOnlyList<SpriteLayer>> ReadVariations(JsonElement list)
    {
        var result = new List<IReadOnlyList<SpriteLayer>>();
        if (list.ValueKind != JsonValueKind.Array) return result;
        foreach (var variation in list.EnumerateArray())
        {
            var layers = new List<SpriteLayer>();
            SpriteReader.Read(variation, 0, layers);
            result.Add(layers);
        }
        return result;
    }

    /// <summary>
    /// Where wires attach, for each of the four directions: connector id (1 red, 2 green, 3 and 4
    /// a combinator's red and green outputs, 5 copper) to point. Null when the entity takes no wires.
    /// </summary>
    public static IReadOnlyDictionary<int, WirePoint>[]? ReadWirePoints(JsonElement prototype)
    {
        var result = new Dictionary<int, WirePoint>[4];
        bool any = false;
        for (int dir = 0; dir < 4; dir++)
        {
            var points = result[dir] = new Dictionary<int, WirePoint>();
            void Take(JsonElement list, (string Colour, int Id)[] wires)
            {
                JsonElement p = list;
                if (list.ValueKind == JsonValueKind.Array)
                {
                    int n = list.GetArrayLength();
                    if (n == 0) return;
                    p = list[dir % n];
                }
                if (p.ValueKind != JsonValueKind.Object) return;
                if (p.TryGetProperty("points", out var inner)) p = inner; // a circuit connector's points
                if (!p.TryGetProperty("wire", out var wire) || wire.ValueKind != JsonValueKind.Object) return;
                p.TryGetProperty("shadow", out var shadow);
                foreach (var (colour, id) in wires)
                {
                    if (!wire.TryGetProperty(colour, out var at)) continue;
                    var (x, y) = ReadVector(at);
                    var (sx, sy) = shadow.ValueKind == JsonValueKind.Object && shadow.TryGetProperty(colour, out var s) ? ReadVector(s) : (x, y);
                    points[id] = new WirePoint(x, y, sx, sy);
                }
            }
            (string, int)[] circuit = [("red", 1), ("green", 2)];
            if (prototype.TryGetProperty("connection_points", out var poles)) Take(poles, [("copper", 5), ("red", 1), ("green", 2)]);
            if (prototype.TryGetProperty("input_connection_points", out var input)) Take(input, circuit);
            if (prototype.TryGetProperty("output_connection_points", out var output)) Take(output, [("red", 3), ("green", 4)]);
            if (prototype.TryGetProperty("circuit_wire_connection_points", out var cw)) Take(cw, circuit);
            if (prototype.TryGetProperty("circuit_wire_connection_point", out var one)) Take(one, circuit); // the power switch's
            if (prototype.TryGetProperty("left_wire_connection_point", out var left)) Take(left, [("copper", 5)]);   // the power switch's two copper sides
            if (prototype.TryGetProperty("right_wire_connection_point", out var right)) Take(right, [("copper", 6)]);
            if (prototype.TryGetProperty("circuit_connector", out var cc)) Take(cc, circuit);
            any |= points.Count > 0;
        }
        return any ? result : null;
    }

    /// <summary>The parts of a circuit connector the game draws once a wire is attached and the entity is unpowered, in drawing order.</summary>
    private static readonly string[] ConnectorParts = ["connector_shadow", "wire_pins_shadow", "connector_main", "wire_pins", "led_blue_off"];

    /// <summary>
    /// The little box where circuit wires attach (circuit_connector.sprites), for each of the four
    /// directions. The game draws it only when the entity has a red or green wire. Null when the
    /// entity has none.
    /// </summary>
    public static IReadOnlyList<SpriteLayer>[]? ReadCircuitConnector(JsonElement prototype, string key = "circuit_connector")
    {
        if (!prototype.TryGetProperty(key, out var cc)) return null;
        var result = new IReadOnlyList<SpriteLayer>[4];
        bool any = false;
        for (int dir = 0; dir < 4; dir++)
        {
            var c = cc;
            if (c.ValueKind == JsonValueKind.Array)
            {
                int n = c.GetArrayLength();
                if (n == 0) return null;
                c = c[dir % n];
            }
            var layers = ReadConnectorSprites(c);
            result[dir] = layers;
            any |= layers.Count > 0;
        }
        return any ? result : null;
    }

    /// <summary>One circuit connector definition's sprites (its <c>sprites</c>), in drawing order.</summary>
    internal static List<SpriteLayer> ReadConnectorSprites(JsonElement connector)
    {
        var layers = new List<SpriteLayer>();
        if (connector.ValueKind == JsonValueKind.Object && connector.TryGetProperty("sprites", out var sprites) && sprites.ValueKind == JsonValueKind.Object)
            foreach (var part in ConnectorParts)
                if (sprites.TryGetProperty(part, out var sprite)) SpriteReader.Read(sprite, 0, layers);
        return layers;
    }

    /// <summary>One circuit connector definition's red and green wire points (its <c>points</c>).</summary>
    internal static Dictionary<int, WirePoint> ReadConnectorPoints(JsonElement connector)
    {
        var points = new Dictionary<int, WirePoint>();
        JsonElement p = connector;
        if (p.ValueKind != JsonValueKind.Object) return points;
        if (p.TryGetProperty("points", out var inner)) p = inner;
        if (!p.TryGetProperty("wire", out var wire) || wire.ValueKind != JsonValueKind.Object) return points;
        p.TryGetProperty("shadow", out var shadow);
        foreach (var (colour, id) in new[] { ("red", 1), ("green", 2) })
        {
            if (!wire.TryGetProperty(colour, out var at)) continue;
            var (x, y) = ReadVector(at);
            var (sx, sy) = shadow.ValueKind == JsonValueKind.Object && shadow.TryGetProperty(colour, out var sh) ? ReadVector(sh) : (x, y);
            points[id] = new WirePoint(x, y, sx, sy);
        }
        return points;
    }

    /// <summary>
    /// Cargo hatches, closed (frame 0 of their opening animation): a bay's lids
    /// (hatch_definitions, each at its offset) and the big covers of hubs and landing pads
    /// (cargo_station_parameters.giga_hatch_definitions, back and front).
    /// </summary>
    private static void ReadHatches(JsonElement prototype, List<SpriteLayer> into)
    {
        void Hatches(JsonElement owner)
        {
            if (owner.TryGetProperty("hatch_definitions", out var hatches) && hatches.ValueKind == JsonValueKind.Array)
                foreach (var h in hatches.EnumerateArray())
                {
                    if (h.ValueKind != JsonValueKind.Object || !h.TryGetProperty("hatch_graphics", out var graphics)) continue;
                    int layer = RenderLayers.Of(h.TryGetProperty("hatch_render_layer", out var r) && r.ValueKind == JsonValueKind.String ? r.GetString() : "cargo-hatch");
                    (double dx, double dy) = h.TryGetProperty("offset", out var off) ? ReadVector(off) : (0, 0);
                    var found = new List<SpriteLayer>();
                    SpriteReader.Read(graphics, 0, found, layer);
                    foreach (var l in found) into.Add(l with { ShiftX = l.ShiftX + dx, ShiftY = l.ShiftY + dy });
                }
            if (owner.TryGetProperty("giga_hatch_definitions", out var giga) && giga.ValueKind == JsonValueKind.Array)
                foreach (var h in giga.EnumerateArray())
                    foreach (string part in new[] { "back", "front" })
                        if (h.ValueKind == JsonValueKind.Object && h.TryGetProperty("hatch_graphics_" + part, out var graphics))
                        {
                            string? name = h.TryGetProperty("hatch_render_layer_" + part, out var r) && r.ValueKind == JsonValueKind.String ? r.GetString() : "cargo-hatch";
                            SpriteReader.Read(graphics, 0, into, RenderLayers.Of(name));
                        }
        }
        Hatches(prototype);
        if (prototype.TryGetProperty("cargo_station_parameters", out var station) && station.ValueKind == JsonValueKind.Object)
            Hatches(station);
    }

    internal static (double, double) ReadVector(JsonElement v) => v.ValueKind switch
    {
        JsonValueKind.Array when v.GetArrayLength() >= 2 => (v[0].GetDouble(), v[1].GetDouble()),
        JsonValueKind.Object when v.TryGetProperty("x", out var x) && v.TryGetProperty("y", out var y) => (x.GetDouble(), y.GetDouble()),
        _ => (0, 0),
    };

    private static void ReadSlot(JsonElement prototype, string slot, int dir, List<SpriteLayer> into)
    {
        foreach (string path in slot.Split('|'))
        {
            int before = into.Count;
            foreach (var found in Walk(prototype, path.Split('.'), 0, dir))
                SpriteReader.Read(found, dir, into);
            if (into.Count > before) return;
        }
    }

    private static IEnumerable<JsonElement> Walk(JsonElement e, string[] segments, int i, int dir)
    {
        if (i == segments.Length)
        {
            yield return e;
            yield break;
        }
        string segment = segments[i];
        if (segment == "*")
        {
            if (e.ValueKind != JsonValueKind.Array) yield break;
            foreach (var item in e.EnumerateArray())
            {
                // The beacon's list marks parts shown only while working.
                if (item.ValueKind == JsonValueKind.Object && item.TryGetProperty("always_draw", out var always)
                    && always.ValueKind == JsonValueKind.False) continue;
                foreach (var found in Walk(item, segments, i + 1, dir)) yield return found;
            }
            yield break;
        }
        if (e.ValueKind != JsonValueKind.Object) yield break;
        if (segment.Contains("{dir}"))
        {
            foreach (int d in DirectionOrder(dir))
            {
                if (e.TryGetProperty(segment.Replace("{dir}", SpriteReader.DirectionNames[d]), out var child))
                {
                    foreach (var found in Walk(child, segments, i + 1, dir)) yield return found;
                    yield break;
                }
            }
            yield break;
        }
        if (e.TryGetProperty(segment, out var next))
            foreach (var found in Walk(next, segments, i + 1, dir)) yield return found;
    }

    /// <summary>A direction, then its opposite (south falls back to north, west to east), then the rest.</summary>
    private static int[] DirectionOrder(int dir) => dir switch
    {
        0 => [0, 2, 1, 3],
        1 => [1, 3, 0, 2],
        2 => [2, 0, 3, 1],
        _ => [3, 1, 2, 0],
    };
}

/// <summary>
/// How hubs, cargo bays and landing pads join up. Each tile of such an entity takes a bitmask of
/// which of its 8 neighbours also belong to one, clockwise from the top-left (bit 0 top-left,
/// 1 top, 2 top-right, 3 right, 4 bottom-right, 5 bottom, 6 bottom-left, 7 left); Mapping turns
/// the mask into pieces to draw (1-based: walls top, right, bottom, left; outer corners
/// top-left, top-right, bottom-left, bottom-right; inner corners in the same order).
/// </summary>
/// <param name="Pieces">For each piece, its groups (picked by position), each a list of variations, each a list of layers.</param>
public sealed record ConnectionSet(
    IReadOnlyList<IReadOnlyList<IReadOnlyList<IReadOnlyList<SpriteLayer>>>> Pieces,
    IReadOnlyDictionary<int, int[]> Mapping,
    IReadOnlyList<IReadOnlyList<SpriteLayer>> BridgeHorizontalNarrow,
    IReadOnlyList<IReadOnlyList<SpriteLayer>> BridgeHorizontalWide,
    IReadOnlyList<IReadOnlyList<SpriteLayer>> BridgeVerticalNarrow,
    IReadOnlyList<IReadOnlyList<SpriteLayer>> BridgeVerticalWide,
    IReadOnlyList<IReadOnlyList<SpriteLayer>> BridgeCrossing);

/// <summary>A picture a fluid connection switches on.</summary>
/// <param name="Layers">Its layers for each way the building faces.</param>
/// <param name="Under">Whether it goes under the building's own pictures, that way (a <c>secondary_draw_order</c> below 0).</param>
public sealed record SwitchedArt(IReadOnlyList<SpriteLayer>[] Layers, bool[] Under);
