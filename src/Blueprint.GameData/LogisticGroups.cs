using Blueprint.Format;

namespace Blueprint.GameData;

/// <summary>
/// Which buildings share logistic groups. The game keeps two lists, roboports' and all others'
/// (<c>defines.logistic_group_type</c>), so one name can be in both. A building's kind is told by its prototype's
/// type, never its name: mods have roboports too.
/// </summary>
public static class LogisticGroups
{
    public static bool IsRoboport(Prototypes? prototypes, BlueprintEntity entity) => prototypes?.Find(entity.Name)?.Type == "roboport";

    /// <summary>The buildings, this one included, whose groups are in the same list as <paramref name="entity"/>'s.</summary>
    public static List<BlueprintEntity> SharedWith(Prototypes? prototypes, IEnumerable<BlueprintEntity> entities, BlueprintEntity entity)
    {
        bool roboport = IsRoboport(prototypes, entity);
        return entities.Where(e => IsRoboport(prototypes, e) == roboport).ToList();
    }
}
