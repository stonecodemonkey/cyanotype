using System.Text.Json;

namespace Blueprint.GameData;

/// <summary>
/// A fusion reactor's ends (<c>graphics_set.connections_graphics</c>): its body is a core and, at each of its eight
/// connections to a neighbour (<c>neighbour_connectable</c>), a piece that follows what is there. Without them the
/// reactor has holes. Checked against the game's screenshots, 2026-12-29. A generator is no neighbour in this sense: it
/// joins by its fluid, and the end stays as with nothing there.
/// </summary>
public sealed class ReactorLinks
{
    /// <summary>One connection of a reactor facing north: where it meets a neighbour, on the reactor's edge, and the way it points.</summary>
    /// <param name="Way">0 to 3: north, east, south, west.</param>
    /// <param name="Accepts">The neighbour categories it links to.</param>
    public sealed record Link(double X, double Y, int Way, string Category, IReadOnlyList<string> Accepts);

    private readonly IReadOnlyList<Link> _links;
    private readonly IReadOnlyList<SpriteLayer>[][] _pieces; // by piece, then by state
    private readonly int[][] _pieceOf; // by direction, then by connection
    private readonly string? _plasma;

    private ReactorLinks(IReadOnlyList<Link> links, IReadOnlyList<SpriteLayer>[][] pieces, int[][] pieceOf, string? plasma) =>
        (_links, _pieces, _pieceOf, _plasma) = (links, pieces, pieceOf, plasma);

    /// <summary>The states a piece is drawn in, in the order of its frames.</summary>
    private const int States = 5, CoolantEnd = 0, PlasmaEnd = 1, CoolantLink = 2, PlasmaLink = 3, Mismatch = 4;

    /// <summary>A place where two reactors may link, by half tiles, and the way the connection there points.</summary>
    public static (long X, long Y, int Way) Key(double x, double y, int way) => ((long)Math.Round(x * 2), (long)Math.Round(y * 2), way);

    /// <summary>Each connection of a reactor standing at (<paramref name="x"/>, <paramref name="y"/>) facing <paramref name="direction"/> (16-way), in the prototype's order.</summary>
    public IEnumerable<((long X, long Y, int Way) Key, Link Link)> Placed(double x, double y, int direction)
    {
        int turn = SpriteReader.Direction4(direction);
        foreach (var link in _links)
        {
            double px = link.X, py = link.Y;
            for (int k = 0; k < turn; k++) (px, py) = (-py, px);
            yield return (Key(x + px, y + py, (link.Way + turn) % 4), link);
        }
    }

    /// <summary>The pieces of a reactor where it stands; <paramref name="linkAt"/> gives the connection at a place pointing a way.</summary>
    public IEnumerable<SpriteLayer> Layers(double x, double y, int direction, Func<(long X, long Y, int Way), Link?> linkAt)
    {
        var pieceOf = _pieceOf[SpriteReader.Direction4(direction)];
        int k = 0;
        foreach (var (key, link) in Placed(x, y, direction))
        {
            int piece = k < pieceOf.Length ? pieceOf[k] : -1;
            k++;
            if (piece < 0 || piece >= _pieces.Length) continue;
            var other = linkAt((key.X, key.Y, (key.Way + 2) % 4));
            foreach (var layer in _pieces[piece][StateOf(link, other)]) yield return layer;
        }
    }

    private int StateOf(Link link, Link? other)
    {
        bool plasma = link.Category == _plasma;
        if (other is null || !link.Accepts.Contains(other.Category) || !other.Accepts.Contains(link.Category)) return plasma ? PlasmaEnd : CoolantEnd;
        return link.Category != other.Category ? Mismatch : plasma ? PlasmaLink : CoolantLink;
    }

    public static ReactorLinks? Read(JsonElement prototype)
    {
        if (!prototype.TryGetProperty("graphics_set", out var set) || set.ValueKind != JsonValueKind.Object
            || !set.TryGetProperty("connections_graphics", out var graphics) || graphics.ValueKind != JsonValueKind.Array
            || !prototype.TryGetProperty("neighbour_connectable", out var connectable) || connectable.ValueKind != JsonValueKind.Object
            || !connectable.TryGetProperty("connections", out var connections) || connections.ValueKind != JsonValueKind.Array) return null;

        var links = new List<Link>();
        foreach (var c in connections.EnumerateArray())
        {
            if (!c.TryGetProperty("location", out var at) || !at.TryGetProperty("position", out var position)) return null;
            var (x, y) = EntityGraphics.ReadVector(position);
            int way = at.TryGetProperty("direction", out var d) && d.ValueKind == JsonValueKind.Number ? d.GetInt32() / 4 % 4 : 0;
            string category = c.TryGetProperty("category", out var name) ? name.GetString() ?? "" : "";
            var accepts = c.TryGetProperty("neighbour_category", out var list) && list.ValueKind == JsonValueKind.Array
                ? list.EnumerateArray().Select(v => v.GetString() ?? "").ToList() : [category];
            links.Add(new Link(x, y, way, category, accepts));
        }

        var pieces = graphics.EnumerateArray().Select(g => Enumerable.Range(0, States).Select(state =>
        {
            var layers = new List<SpriteLayer>();
            if (g.TryGetProperty("pictures", out var pictures)) SpriteReader.ReadVariation(pictures, state, layers);
            return (IReadOnlyList<SpriteLayer>)layers;
        }).ToArray()).ToArray();
        if (pieces.Length == 0 || links.Count == 0) return null;

        // Which piece each connection takes, per direction: from 1 in the prototype, in the connections' order; a missing
        // south or west is the opposite way's, as for pictures.
        var inOrder = Enumerable.Range(0, links.Count).ToArray();
        int[]? Of(int dir) => set.TryGetProperty("direction_to_connections_graphics", out var map) && map.ValueKind == JsonValueKind.Object
            && map.TryGetProperty(SpriteReader.DirectionNames[dir], out var order) && order.ValueKind == JsonValueKind.Array
            ? order.EnumerateArray().Select(v => v.GetInt32() - 1).ToArray() : null;
        var pieceOf = Enumerable.Range(0, 4).Select(dir => Of(dir) ?? Of((dir + 2) % 4) ?? inOrder).ToArray();
        return new ReactorLinks(links, pieces, pieceOf, set.TryGetProperty("plasma_category", out var plasma) ? plasma.GetString() : null);
    }
}
