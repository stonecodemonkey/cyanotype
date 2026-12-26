using System.Windows;
using System.Windows.Media;
using Blueprint.Format;
using Blueprint.GameData;
using Blueprint.Render;

namespace Blueprint.App;

/// <summary>
/// A tile in hand (concrete, landfill, platform foundation, ...): a square brush at the cursor;
/// a click or a drag lays tiles where the tile item allows them, as the game does. Numpad + and -
/// change the brush size, one size for every tile, kept between runs as the game keeps it.
/// </summary>
public partial class MainWindow
{
    private const int MaxBrush = 16;

    private TilePlacement? _handTile;
    private int Brush => Math.Clamp(_settings.TileBrush, 1, MaxBrush);
    private Point _tileLast;          // where the last tile drag event was, to fill the cells between
    private Dictionary<(int X, int Y), string> _tileNames = [];

    /// <summary>What is in hand, as the palette names it: a building's name, or "tile:" and a tile's.</summary>
    private string? HandKey => _handTile is { } t ? "tile:" + t.Tile : _hand ?? (_cursorItem is { } c && IsModule(c.Item) ? "module:" + c.Item : null);

    private bool HandFull => _hand is not null || _handTile is not null || _print is not null;

    private void TakeTile(TilePlacement? tile)
    {
        _hand = null;
        if (tile is not null) NoteUnsavedDropped();
        _print = null;
        if (tile is not null && _cursorItem is not null) SetCursorItem(null);
        _handTile = tile;
        if (tile is not null) SetTool(Tool.None);
        UpdateGhost();
        if (tile is not null)
        {
            Canvas.Focus();
            Message($"{tile.Tile} in hand: click or drag to lay it; Numpad + and - change the brush ({Brush}×{Brush}).");
        }
    }

    private void ChangeBrush(int by)
    {
        int size = Math.Clamp(Brush + by, 1, MaxBrush);
        if (size == _settings.TileBrush) return;
        _settings.TileBrush = size;
        _settings.Save();
        Message($"Brush {Brush}×{Brush}");
        UpdateGhost();
    }

    /// <summary>The cells under a brush of the current size at a world point: centred on a cell when odd, on a corner when even.</summary>
    private IEnumerable<(int X, int Y)> BrushCells(Point world)
    {
        int left = (int)Math.Floor(world.X - Brush / 2.0 + 0.5), top = (int)Math.Floor(world.Y - Brush / 2.0 + 0.5);
        for (int x = left; x < left + Brush; x++)
            for (int y = top; y < top + Brush; y++)
                yield return (x, y);
    }

    /// <summary>The tile on a cell: the blueprint's own, else empty space on a platform; null for a planet's unknown ground.</summary>
    private (string Name, CollisionMask Mask)? TileUnder(int x, int y)
    {
        if (_prototypes is null) return null;
        if (_tileNames.TryGetValue((x, y), out var name)) return (name, _prototypes.TileMask(name) ?? default);
        return _surface?.Platform == true ? ("empty-space", _prototypes.EmptySpace) : null;
    }

    /// <summary>Splits cells into those the tile would be laid on and those it can't go on; cells that have it already are left out.</summary>
    private (List<(int X, int Y)> Lay, List<(int X, int Y)> Refused) SortCells(TilePlacement tile, IEnumerable<(int X, int Y)> cells)
    {
        var lay = new List<(int X, int Y)>();
        var refused = new List<(int X, int Y)>();
        foreach (var c in cells.Distinct())
        {
            var under = TileUnder(c.X, c.Y);
            if (under?.Name == tile.Tile) continue;
            if (tile.CanGoOn(under, _prototypes!.CanBeCovered)) lay.Add(c);
            else refused.Add(c);
        }
        if (tile.Tile == FoundationTile && lay.Count > 0)
        {
            lay = PlatformHoles.Lay(_tileNames.Keys.ToHashSet(), lay, out var closing);
            refused.AddRange(closing);
        }
        return (lay, refused);
    }

    /// <summary>Whether laying foundation on these cells would close a hole in the platform (the game allows none).</summary>
    private bool ClosesHole(IReadOnlyList<(int X, int Y)> cells)
    {
        PlatformHoles.Lay(_tileNames.Keys.ToHashSet(), cells, out var closing);
        return closing.Count > 0;
    }

    private Ghost TileGhost(Point world)
    {
        var tile = _handTile!;
        var cells = BrushCells(world).ToList();
        var (lay, refused) = SortCells(tile, cells);
        var color = _prototypes?.TileColor(tile.Tile) is { } c ? Color.FromRgb(c.R, c.G, c.B) : Colors.Gray;
        return new Ghost([], false,
            Marks: refused.Select(r => new Rect(r.X, r.Y, 1, 1)).ToList(),
            Tiles: cells.Select(r => new Rect(r.X, r.Y, 1, 1)).ToList(), TileColor: color);
    }

    /// <summary>Lays the tile in hand under the brush; along a drag, on every cell the brush passed over since the last move.</summary>
    private void PlaceTiles(Point world, bool first)
    {
        var tile = _handTile!;
        var cells = new List<(int X, int Y)>();
        if (first) cells.AddRange(BrushCells(world));
        else
        {
            double dx = world.X - _tileLast.X, dy = world.Y - _tileLast.Y;
            int steps = Math.Max(1, (int)Math.Ceiling(Math.Max(Math.Abs(dx), Math.Abs(dy)) * 4));
            for (int i = 1; i <= steps; i++)
                cells.AddRange(BrushCells(new Point(_tileLast.X + dx * i / steps, _tileLast.Y + dy * i / steps)));
        }
        _tileLast = world;
        var (lay, refused) = SortCells(tile, cells);
        if (lay.Count > 0) _history!.Apply(new SetTiles(lay.Select(c => new BlueprintTile(tile.Tile, c.X, c.Y))));
        else if (first && refused.Count > 0) Message(WhyNot(tile, refused[0]));
    }

    private string WhyNot(TilePlacement tile, (int X, int Y) cell)
    {
        var under = TileUnder(cell.X, cell.Y);
        if (under is null)
            return tile.Invert // it needs a particular tile under it, as platform foundation needs empty space
                ? $"{tile.Tile} can't go on a planet's ground: for a platform, pick Space platform as the surface (toolbar)."
                : $"{tile.Tile} can't go on this ground.";
        if (!_prototypes!.CanBeCovered(under.Value.Name)) return $"{under.Value.Name} can't be covered by another tile.";
        if (tile.Tile == FoundationTile && tile.CanGoOn(under, _prototypes.CanBeCovered))
            return "That would leave a hole in the platform: the game allows no holes in its foundation.";
        return $"{tile.Tile} can't go on {under.Value.Name}.";
    }

    private void ReadTileNames(Format.Blueprint blueprint)
    {
        _tileNames = [];
        foreach (var t in blueprint.Tiles) _tileNames[(t.X, t.Y)] = t.Name;
    }
}
