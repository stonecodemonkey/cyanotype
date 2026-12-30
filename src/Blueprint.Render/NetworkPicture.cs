using System.Windows;
using Blueprint.Format;
using Blueprint.GameData;

namespace Blueprint.Render;

/// <summary>
/// What the pipe networks under the cursor look like (docs/pipe-network.md §4 and §6.1), in world tiles: a line along each
/// pipe, dashes under the ground, corners round the buildings the fluid is in, and an arrow at each machine joined, in the
/// fluid's colour. Where fluids meet, all in red with crosses, each fluid's icon where a building says it, and a red drop
/// and box on the odd ones out.
/// </summary>
public sealed class NetworkPicture
{
    private static readonly Tint Red = new(1, 0, 0, 1);

    /// <summary>A line's width where a mod's pipe has no picture for it, in tiles (as wide as the game's own).</summary>
    public const double LineWidth = 4 / 32.0;

    /// <summary>The sprites, in drawing order: lines and dashes, then drops, then arrows.</summary>
    public IReadOnlyList<(double X, double Y, SpriteLayer Layer)> Sprites { get; private init; } = [];

    /// <summary>Plain lines, for a mod's pipe without pictures.</summary>
    public IReadOnlyList<(Point From, Point To, Tint Color)> Lines { get; private init; } = [];

    /// <summary>The boxes round buildings, by their corners.</summary>
    public IReadOnlyList<(Rect Box, CursorBox Art, double Angle)> Boxes { get; private init; } = [];

    /// <summary>The fluids' icons where fluids meet, shown with alt mode or without.</summary>
    public IReadOnlyList<AltMark> Icons { get; private init; } = [];

    /// <summary>The connections whose arrow here replaces alt mode's.</summary>
    public IReadOnlySet<(int X, int Y, int Way)> Arrows { get; private init; } = new HashSet<(int X, int Y, int Way)>();

    /// <summary>The connections whose fluid icon here replaces alt mode's.</summary>
    public IReadOnlySet<(int X, int Y, int Way)> IconsAt { get; private init; } = new HashSet<(int X, int Y, int Way)>();

    /// <summary>The picture of <paramref name="networks"/>, with the building <paramref name="hovered"/> keeping its own yellow box.</summary>
    public static NetworkPicture Of(IReadOnlyList<PipeNetwork> networks, int hovered, Scene scene, IReadOnlyList<BlueprintEntity> entities, Prototypes prototypes)
    {
        var lines = new List<(double, double, SpriteLayer)>();
        var drops = new List<(double, double, SpriteLayer)>();
        var arrows = new List<(double, double, SpriteLayer)>();
        var plain = new List<(Point, Point, Tint)>();
        var boxes = new Dictionary<int, (CursorBox Art, bool Bad)>();
        var icons = new List<AltMark>();
        var arrowsAt = new HashSet<(int X, int Y, int Way)>();
        var iconsAt = new HashSet<(int X, int Y, int Way)>();
        prototypes.CursorBoxes.TryGetValue("train_visualization", out var white);
        prototypes.CursorBoxes.TryGetValue("not_allowed", out var refused);

        foreach (var network in networks)
        {
            bool bad = network.Mixed;
            var color = bad ? Red : prototypes.NetworkColor(network.Fluids.Count > 0 ? network.Fluids[0] : null);
            var corners = white is null ? null : Tinted(white, color);
            foreach (int b in network.Buildings)
            {
                var e = entities[b];
                if (prototypes.Find(e.Name) is not { } info) continue;
                if (scene.PipeShape(e, info) is { } shape)
                {
                    if ((info.Pipe!.Line(shape, bad) ?? info.Pipe.Line(shape, false)) is { } line) lines.Add((e.X, e.Y, line with { Tint = color }));
                    else AddPlain(plain, network, b, e, color);
                }
                else if (info.Underpipe is not null)
                {
                    int d = SpriteReader.Direction4(e.Direction);
                    if ((bad ? info.UnderpipeBadLine : info.UnderpipeLine) is { } ends && ends[d].Count > 0)
                        foreach (var layer in ends[d]) lines.Add((e.X, e.Y, layer with { Tint = color }));
                    else AddPlain(plain, network, b, e, color);
                }
                else if (network.Through.Contains(b) && corners is not null) boxes.TryAdd(b, (corners, false));
            }

            foreach (var c in network.Connections)
            {
                if (c.JoinedTo is not { } other) continue;
                if (c.Underground)
                {
                    // Once for the pair: from its northern or western end.
                    if (c.Way is not (1 or 2)) continue;
                    var (sx, sy) = FluidPort.Step(c.Way);
                    if (prototypes.NetworkUnderground is { } dash)
                    {
                        var layer = dash with { Tint = color, Angle = c.Way == 1 ? 90 : 0 };
                        for (int x = c.X + sx, y = c.Y + sy; (x, y) != (other.X, other.Y); x += sx, y += sy) lines.Add((x + 0.5, y + 0.5, layer));
                    }
                    else plain.Add((Centre(c), Centre(other), color));
                    continue;
                }
                AddArrow(c, color, bad);
            }

            // A valve's output arrow shows from its plain side too, in this network's colour.
            foreach (int b in network.Through)
                if (prototypes.Find(entities[b].Name)?.Type == "valve")
                    foreach (var c in scene.Networks.ConnectionsOf(b))
                        if (c.Flow == PipeFlow.Out && c.JoinedTo is not null) AddArrow(c, color, false);

            if (!bad) continue;
            foreach (var c in network.Connections)
            {
                if (c.JoinedTo is null || c.Fluid is null) continue;
                var e = entities[c.Building];
                // An infinity pipe says its fluid as a whole: at its centre, once.
                bool whole = prototypes.Find(e.Name)?.Type == "infinity-pipe";
                var tile = (c.X, c.Y, whole ? -1 : c.Way);
                if (iconsAt.Add(tile) && prototypes.SignalIcon("fluid", c.Fluid) is { } icon)
                    icons.Add(new AltMark(c.X + 0.5, c.Y + 0.5, AltIcons.FluidIcon, icon, null, Shadow: true));
                if (!network.Odd.Contains(c)) continue;
                var at = whole ? Centre(c) : Edge(c);
                if (prototypes.FluidMixing is { Width: > 0 } drop && !drops.Any(d => d.Item1 == at.X && d.Item2 == at.Y))
                    drops.Add((at.X, at.Y, drop with { Scale = SpriteLayer.PixelsPerTile / drop.Width })); // one tile wide
                if (refused is not null) boxes[c.Building] = (refused, true);
            }

            // Where a machine is joined: one set for the pair, both ways if either end is; none where neither end shows it.
            void AddArrow(PipeConnection c, Tint shade, bool ownFluid)
            {
                var other = c.JoinedTo!;
                if (!c.Shows && !other.Shows || arrowsAt.Contains((c.X, c.Y, c.Way))) return;
                var from = !c.Shows ? other : other.Shows && other.Flow == PipeFlow.Both ? other : c;
                arrowsAt.Add((c.X, c.Y, c.Way));
                arrowsAt.Add((other.X, other.Y, other.Way));
                var sprite = from.Flow == PipeFlow.Both ? prototypes.NetworkArrowBothWays : prototypes.NetworkArrow;
                if (sprite is null) return;
                if (ownFluid && (from.Fluid ?? from.JoinedTo!.Fluid) is { } fluid) shade = prototypes.NetworkColor(fluid);
                var at = Edge(from);
                arrows.Add((at.X, at.Y, sprite with { Tint = shade, Angle = (from.Way * 90 + (from.Flow == PipeFlow.In ? 180 : 0)) % 360 }));
            }
        }

        return new NetworkPicture
        {
            Sprites = [.. lines, .. drops, .. arrows],
            Lines = plain,
            Boxes = [.. boxes.Where(b => b.Key != hovered && b.Key < scene.Items.Length)
                .Select(b => (scene.Items[b.Key].Select, b.Value.Art, scene.Items[b.Key].SelectAngle))],
            Icons = icons,
            Arrows = arrowsAt,
            IconsAt = iconsAt,
        };
    }

    private static Point Centre(PipeConnection c) => new(c.X + 0.5, c.Y + 0.5);

    /// <summary>The middle of the building's edge at a connection.</summary>
    private static Point Edge(PipeConnection c)
    {
        var (sx, sy) = FluidPort.Step(c.Way);
        return new Point(c.X + 0.5 + sx * 0.5, c.Y + 0.5 + sy * 0.5);
    }

    /// <summary>From a pipe's middle to each side it is joined on.</summary>
    private static void AddPlain(List<(Point, Point, Tint)> into, PipeNetwork network, int building, BlueprintEntity e, Tint color)
    {
        foreach (var c in network.Connections)
            if (c.Building == building && c.JoinedTo is not null) into.Add((new Point(e.X, e.Y), Edge(c), color));
    }

    private static CursorBox Tinted(CursorBox art, Tint color) => art with
    {
        Whole = art.Whole is { } whole ? whole with { Tint = color } : null,
        Corners = [.. art.Corners.Select(c => (c.MaxSide, c.Corner with { Tint = color }))],
    };
}
