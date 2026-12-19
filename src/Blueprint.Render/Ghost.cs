using System.Windows;
using Blueprint.GameData;

namespace Blueprint.Render;

/// <summary>
/// What is in hand, laid out where it would go: each building's position, pictures (or icon)
/// and footprint, in world tiles; Blocked when it can't be placed there.
/// </summary>
/// <remarks><paramref name="Replaced"/>: buildings on the map drawn as parts of the ghost instead (belts that would change shape).</remarks>
public sealed record Ghost(IReadOnlyList<GhostPart> Parts, bool Blocked, IReadOnlySet<int>? Replaced = null);

/// <summary>
/// One building in hand. <paramref name="Facing"/>: as <see cref="SceneItem.Facing"/>.
/// <paramref name="Solid"/>: a building already placed, shown as it would become (drawn whole, without a footprint).
/// </summary>
public sealed record GhostPart(double X, double Y, IReadOnlyList<SpriteLayer>? Sprites, IconLayer? Icon, double IconSize, Rect Footprint,
    int Facing = 0, bool Solid = false);
