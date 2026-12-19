using System.Windows;
using Blueprint.GameData;

namespace Blueprint.Render;

/// <summary>
/// What is in hand, laid out where it would go: each building's position, pictures (or icon)
/// and footprint, in world tiles; Blocked when it can't be placed there, Warning when it can but
/// the game won't build it yet (off a platform's foundation).
/// </summary>
/// <remarks>
/// <paramref name="Replaced"/>: buildings on the map drawn as parts of the ghost instead (belts that would change shape).
/// <paramref name="Marks"/>: what the game marks red, in world tiles: single cells missing foundation (drawn as small
/// boxes), or a footprint and the area a rule wants kept clear.
/// </remarks>
/// <remarks><paramref name="Tiles"/>: a tile brush's cells, drawn in <paramref name="TileColor"/>.</remarks>
public sealed record Ghost(IReadOnlyList<GhostPart> Parts, bool Blocked, IReadOnlySet<int>? Replaced = null, bool Warning = false,
    IReadOnlyList<Rect>? Marks = null, IReadOnlyList<Rect>? Tiles = null, System.Windows.Media.Color TileColor = default);

/// <summary>
/// One building in hand. <paramref name="Facing"/>: as <see cref="SceneItem.Facing"/>.
/// <paramref name="Solid"/>: a building already placed, shown as it would become (drawn whole, without a footprint).
/// </summary>
public sealed record GhostPart(double X, double Y, IReadOnlyList<SpriteLayer>? Sprites, IconLayer? Icon, double IconSize, Rect Footprint,
    int Facing = 0, bool Solid = false);
