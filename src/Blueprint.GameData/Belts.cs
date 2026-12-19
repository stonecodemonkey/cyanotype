using System.Text.Json;

namespace Blueprint.GameData;

/// <summary>
/// The pieces of a belt's sheet (its <c>belt_animation_set</c>): one row per piece, in the
/// game's default order unless the prototype names its own rows (<c>east_index</c> and so on,
/// counted from 1). Checked against the game (2026-12-19): straights, corners named from the side
/// fed to the way out (west_to_north: fed from the west, going north), and the line ends, each
/// drawn on the tile beyond the belt: <c>ending_east</c> past the end of a belt going east,
/// <c>starting_west</c> behind the start of one.
/// </summary>
public enum BeltPiece
{
    East, West, North, South,
    EastToNorth, NorthToEast, WestToNorth, NorthToWest, SouthToEast, EastToSouth, SouthToWest, WestToSouth,
    StartingSouth, EndingSouth, StartingWest, EndingWest, StartingNorth, EndingNorth, StartingEast, EndingEast,
}

public sealed class BeltArt
{
    private static readonly string[] IndexKeys =
    [
        "east_index", "west_index", "north_index", "south_index",
        "east_to_north_index", "north_to_east_index", "west_to_north_index", "north_to_west_index",
        "south_to_east_index", "east_to_south_index", "south_to_west_index", "west_to_south_index",
        "starting_south_index", "ending_south_index", "starting_west_index", "ending_west_index",
        "starting_north_index", "ending_north_index", "starting_east_index", "ending_east_index",
    ];

    private readonly SpriteLayer _first;   // frame 0 of the first row
    private readonly int[] _rows;          // each piece's row, from 0

    private BeltArt(SpriteLayer first, int[] rows)
    {
        _first = first;
        _rows = rows;
    }

    /// <summary>
    /// Frame 0 of a piece (the game shows a blueprint's belts still), drawn
    /// <paramref name="dx"/>, <paramref name="dy"/> tiles from the belt: the line ends sit on the
    /// next tile. Ends draw in the game's transport-belt-endings layer, over the belts.
    /// </summary>
    public SpriteLayer Layer(BeltPiece piece, int dx = 0, int dy = 0) => _first with
    {
        Y = _first.Y + _rows[(int)piece] * _first.Height,
        ShiftX = _first.ShiftX + dx,
        ShiftY = _first.ShiftY + dy,
        Layer = piece >= BeltPiece.StartingSouth ? RenderLayers.Of("transport-belt-endings") : RenderLayers.Of("transport-belt"),
    };

    /// <summary>The belt art of a prototype with a <c>belt_animation_set</c>, or null.</summary>
    public static BeltArt? Read(JsonElement prototype)
    {
        if (!prototype.TryGetProperty("belt_animation_set", out var set) || set.ValueKind != JsonValueKind.Object) return null;
        if (!set.TryGetProperty("animation_set", out var animation) || animation.ValueKind != JsonValueKind.Object) return null;
        // One file, rows of frames: the layout every belt in the game uses.
        if (animation.TryGetProperty("stripes", out _) || animation.TryGetProperty("filenames", out _)) return null;
        if (SpriteReader.ReadLayer(animation, 0) is not { } first) return null;
        var rows = new int[IndexKeys.Length];
        for (int i = 0; i < rows.Length; i++)
            rows[i] = (set.TryGetProperty(IndexKeys[i], out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : i + 1) - 1;
        return new BeltArt(first, rows);
    }
}
