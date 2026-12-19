using System.Windows;
using Blueprint.GameData;

namespace Blueprint.Render;

/// <summary>
/// What is in hand, laid out where it would go: each building's position, pictures (or icon)
/// and footprint, in world tiles; Blocked when it can't be placed there.
/// </summary>
public sealed record Ghost(IReadOnlyList<GhostPart> Parts, bool Blocked);

/// <summary>One building in hand. <paramref name="Facing"/>: as <see cref="SceneItem.Facing"/>.</summary>
public sealed record GhostPart(double X, double Y, IReadOnlyList<SpriteLayer>? Sprites, IconLayer? Icon, double IconSize, Rect Footprint, int Facing = 0);
