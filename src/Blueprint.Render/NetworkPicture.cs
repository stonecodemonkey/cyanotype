using System.Windows;
using System.Windows.Media;
using Blueprint.Format;
using Blueprint.GameData;

namespace Blueprint.Render;

/// <summary>
/// What the pipe networks under the cursor look like (docs/pipe-network.md §4 and §6.1), in world tiles: a line along each
/// pipe, dashes under the ground, corners round the buildings the fluid is in, and an arrow at each machine joined, in the
/// fluid's colour. Where fluids meet, all in red with crosses, each fluid's icon where a building says it, and a red drop
/// and box on the odd ones out. An overextended pipeline is red with crosses too, arrows and all (docs/pipeline-extent.md §3).
/// </summary>
public sealed class NetworkPicture
{
    private static readonly Tint Red = new(1, 0, 0, 1);

    /// <summary>A line's width where a mod's pipe has no picture for it, in tiles (as wide as the game's own).</summary>
    public const double LineWidth = 4 / 32.0;

    /// <summary>The networks it shows, each with its lines and dashes, and plain lines for a mod's pipe without pictures.</summary>
    public IReadOnlyList<(PipeNetwork Network, IReadOnlyList<(double X, double Y, SpriteLayer Layer)> Sprites, IReadOnlyList<(Point From, Point To, Tint Color)> Plain)> Lines { get; private init; } = [];

    /// <summary>The sprites over the lines, in drawing order: drops, then arrows.</summary>
    public IReadOnlyList<(double X, double Y, SpriteLayer Layer)> Sprites { get; private init; } = [];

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
        var linesOf = new List<(PipeNetwork, IReadOnlyList<(double, double, SpriteLayer)>, IReadOnlyList<(Point, Point, Tint)>)>();
        var drops = new List<(double, double, SpriteLayer)>();
        var arrows = new List<(double, double, SpriteLayer)>();
        var boxes = new Dictionary<int, (CursorBox Art, bool Bad)>();
        var icons = new List<AltMark>();
        var arrowsAt = new HashSet<(int X, int Y, int Way)>();
        var iconsAt = new HashSet<(int X, int Y, int Way)>();
        prototypes.CursorBoxes.TryGetValue("train_visualization", out var white);
        prototypes.CursorBoxes.TryGetValue("not_allowed", out var refused);

        foreach (var network in networks)
        {
            bool bad = network.Mixed || network.Overextended;
            var lines = new List<(double, double, SpriteLayer)>();
            var plain = new List<(Point, Point, Tint)>();
            linesOf.Add((network, lines, plain));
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
                AddArrow(c, color, network.Mixed);
            }

            // A valve's output arrow shows from its plain side too, in this network's colour.
            foreach (int b in network.Through)
                if (prototypes.Find(entities[b].Name)?.Type == "valve")
                    foreach (var c in scene.Networks.ConnectionsOf(b))
                        if (c.Flow == PipeFlow.Out && c.JoinedTo is not null) AddArrow(c, color, false);

            if (!network.Mixed) continue;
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
            Lines = linesOf,
            Sprites = [.. drops, .. arrows],
            Boxes = [.. boxes.Where(b => b.Key != hovered && b.Key < scene.Items.Length)
                .Select(b => (scene.Items[b.Key].Select, b.Value.Art, scene.Items[b.Key].SelectAngle))],
            Icons = icons,
            Arrows = arrowsAt,
            IconsAt = iconsAt,
        };
    }

    /// <summary>
    /// An overextended pipeline as one line, for when its crosses are too small to see: along its pipes, straight under the
    /// ground, and through a tank or machine from each side it is joined on to its middle. Pieces end to end in a row are one
    /// stroke: thousands of short ones take milliseconds a frame.
    /// </summary>
    internal static Geometry PlainLine(PipeNetwork network, IReadOnlyList<BlueprintEntity> entities)
    {
        var strokes = new List<(Point From, Point To)>();
        var across = new List<(double Y, double Left, double Right)>();
        var down = new List<(double X, double Top, double Bottom)>();
        foreach (var c in network.Connections)
        {
            if (c.JoinedTo is not { } other || !network.Through.Contains(c.Building)) continue;
            if (c.Underground && c.Way is not (1 or 2)) continue; // the other end draws it
            var a = new Point(entities[c.Building].X, entities[c.Building].Y);
            var b = c.Underground ? new Point(entities[other.Building].X, entities[other.Building].Y) : Edge(c);
            if (a.Y == b.Y) across.Add((a.Y, Math.Min(a.X, b.X), Math.Max(a.X, b.X)));
            else if (a.X == b.X) down.Add((a.X, Math.Min(a.Y, b.Y), Math.Max(a.Y, b.Y)));
            else strokes.Add((a, b));
        }
        foreach (var (y, left, right) in Runs(across)) strokes.Add((new Point(left, y), new Point(right, y)));
        foreach (var (x, top, bottom) in Runs(down)) strokes.Add((new Point(x, top), new Point(x, bottom)));

        var geometry = new StreamGeometry();
        using (var draw = geometry.Open())
            foreach (var (from, to) in strokes)
            {
                draw.BeginFigure(from, isFilled: false, isClosed: false);
                draw.LineTo(to, isStroked: true, isSmoothJoin: false);
            }
        geometry.Freeze();
        return geometry;
    }

    /// <summary>Pieces on the same line that touch, made one.</summary>
    private static IEnumerable<(double Line, double From, double To)> Runs(List<(double Line, double From, double To)> pieces)
    {
        pieces.Sort();
        for (int i = 0; i < pieces.Count;)
        {
            var (line, from, to) = pieces[i++];
            while (i < pieces.Count && pieces[i].Line == line && pieces[i].From <= to) to = Math.Max(to, pieces[i++].To);
            yield return (line, from, to);
        }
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

/// <summary>An overextended pipeline, drawn whether the cursor is over it or not (docs/pipeline-extent.md §3).</summary>
/// <remarks>Its picture and line are made when first drawn: every edit makes these anew, and a view shows one or the other.</remarks>
public sealed class OverextendedPipeline(PipeNetwork network, Scene scene, IReadOnlyList<BlueprintEntity> entities, Prototypes prototypes)
{
    private NetworkPicture? _picture;
    private Geometry? _line;

    public PipeNetwork Network => network;

    /// <summary>Its pictures, close up.</summary>
    public NetworkPicture Picture => _picture ??= NetworkPicture.Of([network], -1, scene, entities, prototypes);

    /// <summary>The same as one line, in world tiles, zoomed out.</summary>
    public Geometry Line => _line ??= NetworkPicture.PlainLine(network, entities);

    /// <summary>Below this many pixels a tile the crosses can't be made out, and it is drawn as one line.</summary>
    public const double PictureMinScale = 16;

    /// <summary>Those in a scene, laid out from <paramref name="entities"/>.</summary>
    public static IReadOnlyList<OverextendedPipeline> In(Scene scene, IReadOnlyList<BlueprintEntity> entities, Prototypes prototypes) =>
        [.. PipeNetworks.Overextended(entities, prototypes, () => scene.Networks)
            .Select(n => new OverextendedPipeline(n, scene, entities, prototypes))];
}
