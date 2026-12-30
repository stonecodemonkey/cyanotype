using System.Text.Json;

namespace Blueprint.GameData;

/// <summary>
/// A pipe's pictures (<c>pictures</c> on a pipe or infinity pipe), one per shape, read from the
/// prototype: the shape follows which neighbours it joins (see <see cref="PipeShapes"/>).
/// </summary>
public sealed class PipeArt
{
    private readonly Dictionary<string, IReadOnlyList<SpriteLayer>> _pieces;

    private PipeArt(Dictionary<string, IReadOnlyList<SpriteLayer>> pieces) => _pieces = pieces;

    /// <summary>The picture by its name in the prototype ("corner_up_right"); null when the prototype has none.</summary>
    public IReadOnlyList<SpriteLayer>? this[string name] => _pieces.TryGetValue(name, out var layers) ? layers : null;

    public static PipeArt? Read(JsonElement prototype)
    {
        if (!prototype.TryGetProperty("pictures", out var pictures) || pictures.ValueKind != JsonValueKind.Object) return null;
        var pieces = new Dictionary<string, IReadOnlyList<SpriteLayer>>(StringComparer.Ordinal);
        foreach (string name in PipeShapes.Names)
        {
            if (!pictures.TryGetProperty(name, out var picture)) continue;
            var layers = new List<SpriteLayer>();
            SpriteReader.Read(picture, 0, layers);
            if (layers.Count > 0) pieces[name] = layers;
            foreach (string kind in new[] { Network, BadNetwork })
                if (pictures.TryGetProperty(name + kind, out var line) && SpriteReader.ReadLayer(line, 0) is { } layer) pieces[name + kind] = [layer];
        }
        return pieces.Count > 0 ? new PipeArt(pieces) : null;
    }

    private const string Network = "_visualization", BadNetwork = "_disabled_visualization";

    /// <summary>The line along a pipe of that shape in a network under the cursor, white, for tinting; <paramref name="bad"/>: with crosses. Null for none.</summary>
    public SpriteLayer? Line(string name, bool bad) => this[name + (bad ? BadNetwork : Network)] is [var layer, ..] ? layer : null;

    /// <summary>
    /// A heat pipe's pictures (<c>connection_sprites</c>): the same shapes under the heat pipe's own names
    /// ("single", "corner_right_up"), no windows. Straight pieces and corners come in several variations; the
    /// game picks one as a pipe is built and goes back to the first when a neighbour changes its shape (its
    /// screenshots, 2026-12-19), so a pipe laid by hand nearly always shows the first, which is drawn here.
    /// </summary>
    public static PipeArt? ReadHeat(JsonElement prototype)
    {
        if (!prototype.TryGetProperty("connection_sprites", out var pictures) || pictures.ValueKind != JsonValueKind.Object) return null;
        var pieces = new Dictionary<string, IReadOnlyList<SpriteLayer>>(StringComparer.Ordinal);
        foreach (string name in PipeShapes.Names)
        {
            string heat = name switch
            {
                "straight_vertical_single" => "single",
                "corner_up_right" => "corner_right_up",
                "corner_up_left" => "corner_left_up",
                "corner_down_right" => "corner_right_down",
                "corner_down_left" => "corner_left_down",
                _ => name,
            };
            if (!pictures.TryGetProperty(heat, out var picture)) continue;
            var layers = new List<SpriteLayer>();
            SpriteReader.ReadVariation(picture, 0, layers);
            if (layers.Count > 0) pieces[name] = layers;
        }
        return pieces.Count > 0 ? new PipeArt(pieces) : null;
    }
}

/// <summary>
/// Which picture a pipe takes, as the game picks it (checked against the game's screenshots,
/// 2026-12-19). A pipe's joins are a mask of the ways it joins a neighbour: 1 up, 2 right, 4 down,
/// 8 left. The names say where the pipe goes: "ending_up" joins upwards, "t_up" left, right and up,
/// "corner_up_right" up and right; a pipe joining nothing is "straight_vertical_single".
/// </summary>
public static class PipeShapes
{
    public const int Up = 1, Right = 2, Down = 4, Left = 8;

    /// <summary>Every picture name a pipe can take.</summary>
    public static readonly string[] Names =
    [
        "straight_vertical_single", "straight_vertical", "straight_vertical_window", "straight_horizontal",
        "straight_horizontal_window", "corner_up_right", "corner_up_left", "corner_down_right", "corner_down_left",
        "t_up", "t_down", "t_right", "t_left", "cross", "ending_up", "ending_down", "ending_right", "ending_left",
    ];

    /// <summary>The bit for a way (0 north, 1 east, 2 south, 3 west).</summary>
    public static int Bit(int way) => 1 << way;

    /// <summary>Whether the joins make a straight piece (up and down, or left and right, only).</summary>
    public static bool IsStraight(int joins) => joins == (Up | Down) || joins == (Left | Right);

    /// <summary>The picture's name for <paramref name="joins"/>; a straight piece with or without its window.</summary>
    public static string Name(int joins, bool window) => (joins & 15) switch
    {
        0 => "straight_vertical_single",
        1 => "ending_up",
        2 => "ending_right",
        4 => "ending_down",
        8 => "ending_left",
        5 => window ? "straight_vertical_window" : "straight_vertical",      // up, down
        10 => window ? "straight_horizontal_window" : "straight_horizontal", // left, right
        3 => "corner_up_right",
        6 => "corner_down_right",
        12 => "corner_down_left",
        9 => "corner_up_left",
        11 => "t_up",    // up, right, left
        7 => "t_right",  // up, right, down
        14 => "t_down",  // right, down, left
        13 => "t_left",  // up, down, left
        _ => "cross",
    };

    /// <summary>
    /// Whether a straight pipe on tile (<paramref name="x"/>, <paramref name="y"/>) shows its window: on
    /// every other tile, where x + y is odd; and beside anything along its line that isn't a straight
    /// pipe the same way (an end, a corner, a T, a pipe to ground, a machine), so a run always shows a
    /// window next to where it ends. <paramref name="straightBefore"/> and <paramref name="straightAfter"/>:
    /// the pipes on either side along the line are straight the same way.
    /// </summary>
    public static bool Window(int x, int y, bool straightBefore, bool straightAfter) =>
        ((x + y) & 1) == 1 || !straightBefore || !straightAfter;
}
