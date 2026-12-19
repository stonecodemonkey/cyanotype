namespace Blueprint.GameData;

/// <summary>
/// What H (flip horizontal) and V (flip vertical) do to one building, as the game does. Checked in
/// the game (2.1, 2026-12-19) with every placeable building, each direction, mirrored or not, with
/// and without a fluid recipe: flipped where it stands (LuaEntity.flip) and built as a one-building
/// blueprint flipped (build_from_cursor with flip_horizontal and flip_vertical).
/// </summary>
public static class Flipping
{
    /// <summary>Rails that look the same from either end, so a direction and its opposite are one.</summary>
    private static readonly HashSet<string> EndlessRails = new(StringComparer.Ordinal)
    {
        "straight-rail", "legacy-straight-rail", "elevated-straight-rail", "rail-support",
    };

    /// <summary>
    /// The building's direction and mirror after a flip, left to right (<paramref name="horizontal"/>)
    /// or top to bottom; null when it can't be flipped at all (the game's "This cannot be flipped").
    /// The direction reflects: east and west swap left to right, north and south top to bottom; a
    /// building that only faces two ways keeps its axis (a gate, a steam engine), except a storage tank,
    /// whose corner pipes make a flip a quarter turn; a straight rail or rail support is the same both
    /// ways along, so it keeps its axis too. Buildings that mirror (chemical plants, inserters,
    /// drills, ...) toggle their mirror; others lose a stray one. A machine whose pipes show only for a
    /// fluid recipe doesn't change without one, nor does a building that doesn't turn. Train stops, rail
    /// signals and thrusters flip on their own too; only a blueprint holding one can't be flipped
    /// (see <see cref="EntityInfo.Flips"/>).
    /// </summary>
    public static (int Direction, bool Mirror) Flip(EntityInfo info, int direction, bool mirror, bool hasRecipe, bool horizontal)
    {
        if (info.Directions == 0 && !info.Mirrors) return (direction, mirror);
        if (info.PlacedTurn == PlacedTurn.NeedsRecipe && !hasRecipe) return (direction, mirror);
        int to = direction;
        if (info.Directions > 0)
        {
            to = horizontal ? (16 - direction) % 16 : (24 - direction) % 16;
            if (info.Directions == 2) to = info.Type == "storage-tank" ? (direction == 0 ? 4 : 0) : to % 8;
            else if (EndlessRails.Contains(info.Type)) to %= 8;
        }
        return (to, info.Mirrors && !mirror);
    }
}
