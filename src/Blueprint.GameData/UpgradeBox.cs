using System.Text.Json.Nodes;
using Blueprint.Format;

namespace Blueprint.GameData;

/// <summary>
/// What an upgrade planner's box changes (docs/upgrade-modules.md §5): each building, what it becomes and its module
/// slots after. Shared by the window's drag and the game check, so both run the same rules.
/// </summary>
public static class UpgradeBox
{
    /// <summary>
    /// The changes for the buildings in a box: an underground belt's partner comes along, judged by the mappers on its
    /// own (§5.6); each building once. <paramref name="down"/> is a right drag, the game's downgrade (§5.5).
    /// </summary>
    public static List<UpgradeChange> Choose(Format.Blueprint blueprint, IEnumerable<BlueprintEntity> inBox, UpgradeSettings settings, Prototypes prototypes, bool down)
    {
        var result = new List<UpgradeChange>();
        var rules = prototypes.Upgrades;
        var machines = prototypes.Settings;
        int Level(string q) => machines.Quality(q)?.Level ?? 0;
        var seen = new HashSet<JsonObject>(ReferenceEqualityComparer.Instance);
        var taken = new List<BlueprintEntity>();
        Dictionary<(int, int), BlueprintEntity>? undergrounds = null;
        // An underground's partner comes too, and the undergrounds between them, each with its own partner (the game
        // check's weave, upgrade-modules.md §8.4); each is judged by the mappers on its own.
        var queue = new Queue<BlueprintEntity>(inBox);
        while (queue.TryDequeue(out var entity))
        {
            if (!seen.Add(entity.Json)) continue;
            taken.Add(entity);
            if (prototypes.Find(entity.Name)?.Underground is not { } underground) continue;
            undergrounds ??= Undergrounds(blueprint, prototypes);
            if (Partner(undergrounds, entity, underground) is not { } partner) continue;
            queue.Enqueue(partner);
            foreach (var between in Between(undergrounds, entity, partner)) queue.Enqueue(between);
        }
        foreach (var entity in taken)
        {
            string name = entity.Name, quality = entity.Quality;
            string newName = name, newQuality = quality;
            IReadOnlyList<(string? Name, string? Quality)>? mapperSlots = null;
            if (down)
            {
                if (settings.Downgrade(name, quality, rules.Allowed, rules.NextUpgrade) is { } back) (newName, newQuality) = back;
            }
            else if (settings.Upgrade(name, quality, Level, rules.Allowed, rules.NextUpgrade) is { } up)
            {
                (newName, newQuality) = (up.Name, up.Quality);
                mapperSlots = up.Mapper.ModuleSlots;
            }
            // Its modules, in the new building's module inventory, cut to its slots (§5.3).
            IReadOnlyList<ModuleInSlot?>? slots = null;
            int inventory = 0;
            if (prototypes.Find(newName) is { } info)
            {
                inventory = AltIcons.ModuleInventory(info.Type);
                int count = Prototypes.ModuleSlots(info);
                var held = entity.Slots(inventory);
                if (count > 0 || held.Count > 0)
                {
                    var before = new ModuleInSlot?[held.Count == 0 ? 0 : held.Keys.Max() + 1];
                    foreach (var (k, v) in held) before[k] = new ModuleInSlot(v.Name, v.Quality ?? "normal");
                    var recipe = entity.Recipe is { } r ? machines.Recipe(r) : null;
                    Func<string, bool> TakesFor(EntityInfo building) =>
                        module => building.Machine is { } m && machines.Module(module) is { } mi && MachineSettings.Takes(m, mi, recipe);
                    bool upgraded = !down && mapperSlots is null && (newName, newQuality) != (name, quality);
                    if (!upgraded)
                        slots = settings.PlanModules(name, quality, count, before, mapperSlots, down, TakesFor(info), Level);
                    else
                    {
                        // A building being upgraded (the game check, upgrade-modules.md §8.4): the module mappers are
                        // judged first against the building as it is; only if they change something there is the plan
                        // made again, from the same modules, against the building after its upgrade. Otherwise its
                        // modules stay, cut to the new building's slots.
                        var old = prototypes.Find(name);
                        int oldCount = old is null ? 0 : Prototypes.ModuleSlots(old);
                        var first = old is null ? null : settings.PlanModules(name, quality, oldCount, before, null, false, TakesFor(old), Level);
                        slots = first is null
                            ? settings.PlanModules(newName, newQuality, count, before, null, false, _ => false, Level, mappers: false)
                            : settings.PlanModules(newName, newQuality, count, before, null, false, TakesFor(info), Level);
                    }
                }
            }
            if ((newName, newQuality) == (name, quality) && slots is null) continue;
            result.Add(new UpgradeChange(entity, newName, newQuality, inventory, slots));
        }
        return result;
    }

    private static readonly (int X, int Y)[] Steps = [(0, -1), (1, 0), (0, 1), (-1, 0)];

    /// <summary>The blueprint's underground belts by tile.</summary>
    public static Dictionary<(int, int), BlueprintEntity> Undergrounds(Format.Blueprint blueprint, Prototypes prototypes)
    {
        var map = new Dictionary<(int, int), BlueprintEntity>();
        foreach (var e in blueprint.Entities)
            if (prototypes.Find(e.Name)?.Underground is not null) map[((int)Math.Floor(e.X), (int)Math.Floor(e.Y))] = e;
        return map;
    }

    /// <summary>The undergrounds strictly between a pair's two ends, on their line.</summary>
    public static IEnumerable<BlueprintEntity> Between(IReadOnlyDictionary<(int, int), BlueprintEntity> undergrounds, BlueprintEntity a, BlueprintEntity b)
    {
        int ax = (int)Math.Floor(a.X), ay = (int)Math.Floor(a.Y), bx = (int)Math.Floor(b.X), by = (int)Math.Floor(b.Y);
        int sx = Math.Sign(bx - ax), sy = Math.Sign(by - ay);
        if (sx != 0 && sy != 0) yield break;
        for (int x = ax + sx, y = ay + sy; (x, y) != (bx, by); x += sx, y += sy)
            if (undergrounds.TryGetValue((x, y), out var e)) yield return e;
    }

    /// <summary>Whether an underground belt is an exit (<c>type</c> "output").</summary>
    public static bool IsExit(BlueprintEntity e) => e.Json["type"] is JsonValue t && t.TryGetValue(out string? s) && s == "output";

    /// <summary>
    /// The other end of an underground's pair, as the designer pairs them for drawing: the nearest underground of the
    /// same name facing the same way within reach, ahead of an entrance or behind an exit, if it is the other kind.
    /// </summary>
    public static BlueprintEntity? Partner(IReadOnlyDictionary<(int, int), BlueprintEntity> undergrounds, BlueprintEntity entity, UndergroundArt underground)
    {
        bool exit = IsExit(entity);
        int way = BeltShapes.Way(entity.Direction);
        var (sx, sy) = Steps[exit ? (way + 2) % 4 : way];
        int x = (int)Math.Floor(entity.X), y = (int)Math.Floor(entity.Y);
        for (int k = 1; k <= underground.MaxDistance; k++)
        {
            if (!undergrounds.TryGetValue((x + sx * k, y + sy * k), out var other) || BeltShapes.Way(other.Direction) != way) continue;
            if (other.Name != entity.Name) continue;
            return IsExit(other) != exit ? other : null;
        }
        return null;
    }
}
