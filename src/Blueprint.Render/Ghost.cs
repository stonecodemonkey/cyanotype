using System.Windows;
using System.Windows.Media;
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
/// <remarks>
/// A pole in hand: <paramref name="Wires"/>, the wires it would take (from its wire point to each pole's), copper,
/// red or green; <paramref name="Supply"/>, the area it would power, drawn light blue; <paramref name="PlacedSupply"/>,
/// the areas the poles already placed power, fainter.
/// </remarks>
public sealed record Ghost(IReadOnlyList<GhostPart> Parts, bool Blocked, IReadOnlySet<int>? Replaced = null, bool Warning = false,
    IReadOnlyList<Rect>? Marks = null, IReadOnlyList<Rect>? Tiles = null, System.Windows.Media.Color TileColor = default,
    IReadOnlyList<(WirePoint From, WirePoint To, WireColor Color)>? Wires = null, Rect? Supply = null, IReadOnlyList<Rect>? PlacedSupply = null,
    bool Places = true, IReadOnlyList<RailArrow>? Arrows = null, IReadOnlyList<OverlaySprite>? Overlay = null);

/// <summary>
/// A picture drawn with the hand over what is placed, under the hand itself: the track's block colours and the free
/// spots' marks with a signal or stop in hand. At (<paramref name="X"/>, <paramref name="Y"/>), world tiles; only where sprites are drawn.
/// </summary>
public readonly record struct OverlaySprite(double X, double Y, SpriteLayer Layer);

/// <summary>
/// An arrow on a rail end under the cursor, pointing out along the track (<paramref name="Angle"/>, radians from
/// east, y down); <paramref name="Hot"/>: the end a click would continue from. Drawn at a size that stays visible zoomed out.
/// </summary>
public readonly record struct RailArrow(Point At, double Angle, bool Hot);

/// <summary>
/// One building in hand. <paramref name="Facing"/>: as <see cref="SceneItem.Facing"/>.
/// <paramref name="Solid"/>: a building already placed, shown as it would become (drawn whole, without a footprint).
/// <paramref name="Blocked"/> and <paramref name="Warning"/>: this part alone can't go, or waits (a blueprint in
/// hand, some of whose buildings are in the way); the ghost's own flags tint every part.
/// <paramref name="QualityIcon"/>: the quality it is held at, drawn as alt mode draws a placed building's badge; null for normal.
/// </summary>
public sealed record GhostPart(double X, double Y, IReadOnlyList<SpriteLayer>? Sprites, IconLayer? Icon, double IconSize, Rect Footprint,
    int Facing = 0, bool Solid = false, bool Blocked = false, bool Warning = false, IconLayer? QualityIcon = null,
    Geometry? Line = null);
