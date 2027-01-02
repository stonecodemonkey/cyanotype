using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Blueprint.Format;
using Blueprint.GameData;
using Blueprint.Render;

namespace Blueprint.App;

/// <summary>
/// The game's copy and cut tools (Ctrl+C, Ctrl+X over the canvas): drag a box, and what is in it
/// goes into the hand as a blueprint, ready to place, and onto the clipboard as a string; the cut
/// tool takes the buildings away too. Tiles come only in a box with no buildings, as in the game. Ctrl+V over the canvas
/// puts the clipboard's blueprint in hand, from this app or the game. A blueprint in hand follows
/// the cursor, turns with R, flips with H and V, and places with a click (Shift: the rest, where
/// some can't go) or along a drag, as the game builds one.
/// </summary>
public partial class MainWindow
{
    private enum Tool { None, Copy, Cut, RedWire, GreenWire, CopperWire, Deconstruct, Upgrade, Blueprint }

    /// <summary>The tools that drag a box.</summary>
    private bool BoxTool => _tool is Tool.Copy or Tool.Cut or Tool.Deconstruct or Tool.Upgrade or Tool.Blueprint;

    private Tool _tool;
    private Rect? _selectBox;            // the tool's box while it is dragged
    private HeldBlueprint? _print;       // a blueprint in hand, or null
    private int _printTurns;             // bumped by each turn or flip, so the ghost is laid out again
    private object? _printGhostKey;      // what the last ghost was laid out for
    private Rect _printDragFrom;         // a drag with a blueprint: where its first copy went
    private int _printDragAxis, _printDragReach;

    private void HookCopyPaste()
    {
        Canvas.SelectionChanged += box =>
        {
            _selectBox = box;
            // The upgrade planner's box: green, yellow for a right drag (its reverse_select, downgrade), orange with Shift
            // (its alt_select, cancel upgrade), as the game's.
            if (_tool == Tool.Upgrade)
                Canvas.SelectionBorder = Canvas.SelectionReversed ? DowngradeBorder : Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? CancelUpgradeBorder : UpgradeBorder;
            // The blueprint tool's: blue, light blue with Shift (its alt_select, which skips the window).
            if (_tool == Tool.Blueprint) Canvas.SelectionBorder = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? BlueprintBypassBorder : BlueprintBorder;
            UpdateCursorBoxes();
        };
        Canvas.SelectionMade += SelectionDone;
        Canvas.SelectionDropped += () =>
        {
            _selectBox = null;
            UpdateCursorBoxes();
        };
    }

    /// <summary>Ctrl+C or Ctrl+X: the copy or cut tool in hand, in place of anything held.</summary>
    private void StartTool(bool cut)
    {
        if (_history is null)
        {
            Message("Open a blueprint first: the copy and cut tools take buildings from the one shown.");
            return;
        }
        Take(null);
        SetTool(cut ? Tool.Cut : Tool.Copy);
        Message(cut
            ? "Cut tool: drag a box over what to move; Escape or Q puts the tool away."
            : "Copy tool: drag a box over what to copy; Escape or Q puts the tool away.");
    }

    private void SetTool(Tool tool)
    {
        _tool = tool;
        if (tool is not (Tool.Deconstruct or Tool.Upgrade))
        {
            NoteUnsavedPlannerDropped();
            _heldPlanner = null;
        }
        if (tool != Tool.None && _cursorItem is not null) SetCursorItem(null); // a tool replaces a module in hand
        if (tool != Tool.None) DropCopied();
        _selectBox = null;
        _wireFrom = null;
        Canvas.SelectionTool = BoxTool;
        Canvas.ReverseSelection = tool == Tool.Upgrade; // only the upgrade planner has a reverse_select
        // The deconstruction planner's select.border_color (255, 24, 24); the copy and cut tools' white.
        Canvas.SelectionBorder = tool switch { Tool.Deconstruct => Color.FromRgb(255, 24, 24), Tool.Upgrade => UpgradeBorder, Tool.Blueprint => BlueprintBorder, _ => Colors.White };
        UpdateBar();
        ShowToolCursor();
        UpdateGhost();
    }

    /// <summary>What a tool's box takes: buildings whose selection box it touches, tiles whose cell it overlaps.</summary>
    private (List<BlueprintEntity> Entities, List<BlueprintTile> Tiles) InBox(Rect box)
    {
        var entities = new List<BlueprintEntity>();
        var tiles = new List<BlueprintTile>();
        if (_history is null || Canvas.Scene is not { } scene) return (entities, tiles);
        var blueprint = _history.Blueprint;
        for (int i = 0; i < scene.Items.Length && i < blueprint.Entities.Count; i++)
            if (scene.Items[i].Select.IntersectsWith(box)) entities.Add(blueprint.Entities[i]);
        foreach (var t in blueprint.Tiles)
            if (t.X < box.Right && t.X + 1 > box.Left && t.Y < box.Bottom && t.Y + 1 > box.Top) tiles.Add(t);
        return (entities, tiles);
    }

    private void SelectionDone(Rect box)
    {
        _selectBox = null;
        if (_history is null && _tool is Tool.Deconstruct or Tool.Upgrade)
            Message("Open a blueprint first: the planner works on the one shown.");
        if (_history is null || !BoxTool) return;
        if (_tool == Tool.Deconstruct)
        {
            Deconstruct(box);
            return;
        }
        if (_tool == Tool.Upgrade)
        {
            if (!Canvas.SelectionReversed && Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
            {
                // Shift+drag is the game's cancel upgrade (alt_select): a blueprint holds no upgrade orders to cancel.
                UpdateCursorBoxes();
                Message("Shift+drag cancels upgrade orders in the game; a blueprint has none. A right drag downgrades.");
                return;
            }
            UpgradeBox(box, down: Canvas.SelectionReversed);
            return;
        }
        if (_tool == Tool.Blueprint)
        {
            BlueprintBox(box);
            return;
        }
        bool cut = _tool == Tool.Cut;
        var (entities, tiles) = InBox(box);
        // The game's copy and cut take the tiles only when there are no buildings in the box (checked by the user).
        if (entities.Count > 0) tiles = [];
        if (entities.Count == 0 && tiles.Count == 0)
        {
            UpdateCursorBoxes();
            Message(cut ? "Nothing there to cut." : "Nothing there to copy.");
            return;
        }
        var held = HeldBlueprint.Copy(_history.Blueprint, entities, tiles);
        if (cut && entities.Count > 0)
            _history.Apply(new CombinedEdit(entities.Count == 1 ? $"Cut {entities[0].Name}" : $"Cut {entities.Count} buildings",
                new RemoveEntities(entities)));
        bool copied = ToClipboard(held.Encode(DefaultIconsOf(held.Entities.Select(e => e.Json), held.Tiles)));
        TakePrint(held);
        Message($"{(cut ? "Cut" : "Copied")} {Count(entities.Count, tiles.Count)}: in hand to place (R turns, H and V flip, Q puts it away)"
                + (copied ? ", and on the clipboard as a blueprint string." : "; the clipboard was busy, so it isn't there."));
    }

    private static string Count(int buildings, int tiles) =>
        string.Join(" and ", new[]
        {
            buildings > 0 ? (buildings == 1 ? "1 building" : $"{buildings:N0} buildings") : null,
            tiles > 0 ? (tiles == 1 ? "1 tile" : $"{tiles:N0} tiles") : null,
        }.Where(s => s is not null));

    private bool ToClipboard(string text)
    {
        try
        {
            Clipboard.SetText(text);
            return true;
        }
        catch (System.Runtime.InteropServices.COMException)
        {
            return false;
        }
    }

    /// <summary>Ctrl+V over the canvas: the clipboard's blueprint in hand (a book's active blueprint); <paramref name="given"/> in its place for --paste.</summary>
    private void PasteIntoHand(string? given = null)
    {
        string text;
        try
        {
            text = given ?? Clipboard.GetText();
        }
        catch (System.Runtime.InteropServices.COMException)
        {
            Message("The clipboard is busy; try again.");
            return;
        }
        BlueprintFile file;
        try
        {
            file = BlueprintFile.Decode(text.Trim());
        }
        catch (Exception e) when (e is FormatException or System.Text.Json.JsonException)
        {
            Message("The clipboard holds no blueprint string. Copy one in the game (Export string) or with Ctrl+C here.");
            return;
        }
        if (PastedPlanner(file.Root) is { } planner)
        {
            TakeUnsavedPlanner(planner); // docs/small-functions.md §2
            return;
        }
        if (_history is null)
        {
            ShowLibraryIfHidden(); // docs/library-panel.md §1
            Message("Open a blueprint first, or make one (right-click the library, New blueprint), to paste into.");
            return;
        }
        if (ActiveBlueprint(file) is not { } blueprint)
        {
            Message("That string has no blueprint in it (an empty book).");
            return;
        }
        var held = HeldBlueprint.Of(blueprint);
        if (held.IsEmpty)
        {
            Message("That blueprint is empty.");
            return;
        }
        held.SetGrid(BlueprintSetup.Grid(blueprint.Json)); // blueprint-setup §4.3
        if (TakeParametrised(blueprint, held)) return; // blueprint-parameters §6.1
        TakePrint(held);
        string grid = held.Grid is { } g ? $", on a {g.Width}×{g.Height} grid{(g.Absolute ? " (absolute: Ctrl+arrows move it)" : "")}" : "";
        Message($"{blueprint.Label ?? "Blueprint"} in hand ({Count(held.Entities.Count, held.Tiles.Count)}{grid}): click to place, R turns, H and V flip, Q puts it away.");
    }

    /// <summary>A blueprint string's blueprint: itself, or a book's active one (else its first).</summary>
    private static Format.Blueprint? ActiveBlueprint(BlueprintFile file)
    {
        if (file.Root["blueprint"] is JsonObject plain) return new Format.Blueprint(plain);
        for (var book = file.Root["blueprint_book"] as JsonObject; book is not null;)
        {
            int active = book["active_index"] is JsonValue v && v.TryGetValue(out int a) ? a : 0;
            var slot = (book["blueprints"] as JsonArray)?.OfType<JsonObject>()
                .FirstOrDefault(c => c["index"] is JsonValue i && i.TryGetValue(out int n) && n == active);
            if (slot?["blueprint"] is JsonObject chosen) return new Format.Blueprint(chosen);
            if (slot?["blueprint_book"] is JsonObject inner)
            {
                book = inner;
                continue;
            }
            break;
        }
        return file.Blueprints.Count > 0 ? file.Blueprints[0].Blueprint : null;
    }

    private void TakePrint(HeldBlueprint held)
    {
        if (!ReferenceEquals(held, _print)) NoteUnsavedDropped();
        _hand = null;
        _handTile = null;
        if (_cursorItem is not null) SetCursorItem(null);
        _print = held;
        _printTurns++;
        SetTool(Tool.None);
        UpdateGhost();
        Canvas.Focus();
    }

    // ---- Where a blueprint in hand stands ----

    /// <summary>Everything in hand's outline, in whole tiles: the buildings' footprints and the tiles.</summary>
    private Rect PrintBounds() => ContentsBounds(_print!.Entities, _print.Tiles) ?? new Rect(0, 0, 1, 1);

    /// <summary>The outline of buildings and tiles in whole tiles (footprints and tiles), or null for none.</summary>
    private Rect? ContentsBounds(IEnumerable<BlueprintEntity> entities, IEnumerable<BlueprintTile> tiles)
    {
        double left = double.MaxValue, top = double.MaxValue, right = double.MinValue, bottom = double.MinValue;
        foreach (var e in entities)
        {
            var info = _prototypes?.Find(e.Name);
            var r = info is not null ? FootprintOf(info, e) : new Rect(e.X - 0.5, e.Y - 0.5, 1, 1);
            left = Math.Min(left, r.Left); top = Math.Min(top, r.Top);
            right = Math.Max(right, r.Right); bottom = Math.Max(bottom, r.Bottom);
        }
        foreach (var t in tiles)
        {
            left = Math.Min(left, t.X); top = Math.Min(top, t.Y);
            right = Math.Max(right, t.X + 1); bottom = Math.Max(bottom, t.Y + 1);
        }
        if (left > right) return null;
        left = Math.Floor(left + 0.01); top = Math.Floor(top + 0.01);
        return new Rect(left, top, Math.Max(1, Math.Ceiling(right - 0.01) - left), Math.Max(1, Math.Ceiling(bottom - 0.01) - top));
    }

    /// <summary>Whether the blueprint in hand holds only cars, tanks and spidertrons (no tiles).</summary>
    private bool PrintIsCars() =>
        _print is { } p && p.Entities.Count > 0 && p.Tiles.Count == 0 && p.Entities.All(e => _prototypes?.Find(e.Name)?.Car is not null);

    /// <summary>The grid a blueprint in hand moves by: two tiles when it holds rails (or a cargo landing pad), else one.</summary>
    private int PrintGrid => _print!.Entities.Any(e => _prototypes?.Find(e.Name) is { PasteGrid: 2 }) ? 2 : 1;

    /// <summary>Moves the blueprint in hand so its outline is centred on the cursor, snapped to its grid.</summary>
    private void SnapPrint(Point world)
    {
        if (_print!.Grid is { Absolute: true } absolute)
        {
            SnapPrintAbsolute(world, absolute);
            return;
        }
        if (PrintIsCars())
        {
            // Vehicles alone land at the cursor to the game's 1/256 of a tile (the export run: one car lands on it).
            var es = _print!.Entities;
            double mx = (es.Min(e => e.X) + es.Max(e => e.X)) / 2, my = (es.Min(e => e.Y) + es.Max(e => e.Y)) / 2;
            _print.MoveExact(ToFixed(world.X) - mx, ToFixed(world.Y) - my);
            return;
        }
        var bounds = PrintBounds();
        int grid = PrintGrid;
        int dx = (int)Math.Round((world.X - bounds.Width / 2 - bounds.Left) / grid) * grid;
        int dy = (int)Math.Round((world.Y - bounds.Height / 2 - bounds.Top) / grid) * grid;
        _print!.Move(dx, dy);
    }

    /// <summary>
    /// An absolute grid (blueprint-setup §4.3): the cell's corner onto offset + k × size, the cell under the cursor.
    /// With rails, a tile further in an axis where that would put them off their grid, as the game moves it.
    /// </summary>
    private void SnapPrintAbsolute(Point world, GridSettings grid)
    {
        var (x, y, w, h) = _print!.Cell;
        int dx = grid.OffsetX + (int)Math.Floor((world.X - grid.OffsetX) / w) * w - x;
        int dy = grid.OffsetY + (int)Math.Floor((world.Y - grid.OffsetY) / h) * h - y;
        if (PrintGrid == 2)
        {
            if (_print.Entities.Select(RailPieceOf).OfType<RailPiece>().Select(p => (Piece: p, Data: Rails.Data(p.Shape, p.Direction)))
                    .FirstOrDefault(r => r.Data is not null) is { Data: { } d } rail)
            {
                if (BlueprintSetup.Mod((int)Math.Round(rail.Piece.X) + dx, 2) != d.ParityX) dx++;
                if (BlueprintSetup.Mod((int)Math.Round(rail.Piece.Y) + dy, 2) != d.ParityY) dy++;
            }
            else
            {
                dx += BlueprintSetup.Mod(dx, 2);
                dy += BlueprintSetup.Mod(dy, 2);
            }
        }
        _print.Move(dx, dy);
    }

    /// <summary>The tile corner a blueprint in hand turns and flips about: its middle, on even tiles (rails keep their grid).</summary>
    private (int X, int Y) PrintPivot()
    {
        var b = PrintBounds();
        return (2 * (int)Math.Round((b.Left + b.Right) / 4), 2 * (int)Math.Round((b.Top + b.Bottom) / 4));
    }

    private void RotatePrint(bool back)
    {
        var (cx, cy) = PrintPivot();
        _print!.Rotate(cx, cy, clockwise: !back, e => Flipping.TurnInBlueprint(_prototypes?.Find(e.Name), e.Direction, !back));
        _printTurns++;
        UpdateGhost();
    }

    /// <summary>H and V on a blueprint in hand, as the game flips one; refused, as in the game, when it holds a building that forbids it.</summary>
    private void FlipPrint(bool horizontal)
    {
        if (_print!.Entities.Select(e => _prototypes?.Find(e.Name)).FirstOrDefault(i => i is { Flips: false }) is { } stops)
        {
            Message($"This blueprint can't be flipped: it holds a {stops.Name} (nor in the game).");
            return;
        }
        var (cx, cy) = PrintPivot();
        _print.Flip(cx, cy, horizontal, e => _prototypes?.Find(e.Name) is { } info
            ? Flipping.Flip(info, e.Direction, e.Mirror, e.Json["recipe"] is not null, horizontal)
            : (horizontal ? (16 - e.Direction) % 16 : (24 - e.Direction) % 16, e.Mirror));
        _printTurns++;
        UpdateGhost();
    }

    // ---- Checking and placing it ----

    /// <summary>What placing the blueprint in hand where it stands would do.</summary>
    private sealed record PrintCheck(List<BlueprintEntity> Build, List<(BlueprintEntity From, BlueprintEntity To)> Same, List<(int Index, string Why)> Refused,
        HashSet<(int X, int Y)> Missing, List<int> Waiting, HashSet<int> Clears);

    private PrintCheck CheckPrint()
    {
        var held = _print!;
        var blueprint = _history!.Blueprint;
        var there = new Dictionary<(string, double, double, int), BlueprintEntity>();
        foreach (var e in blueprint.Entities) there.TryAdd((e.Name, e.X, e.Y, e.Direction), e);
        var build = new List<BlueprintEntity>();
        var refused = new List<(int, string)>();
        var waiting = new List<int>();
        var missing = new HashSet<(int X, int Y)>();
        var clears = new HashSet<int>();
        bool clear = SuperForceBuild;
        var same = new List<(BlueprintEntity, BlueprintEntity)>();
        TrainTrack? track = null;
        for (int k = 0; k < held.Entities.Count; k++)
        {
            var e = held.Entities[k];
            // The same building already there, the same way round: the game leaves it be, and pastes the blueprint's settings onto it.
            if (there.TryGetValue((e.Name, e.X, e.Y, e.Direction), out var existing))
            {
                same.Add((e, existing));
                continue;
            }
            if (_prototypes?.Find(e.Name) is { } info)
            {
                // A vehicle goes only on track (there already or pasted with it), clear of other vehicles (m5-plan §5 B4).
                var check = info.Train is { } train && e.Orientation is not null
                    ? CheckPastedVehicle(info, train, e, ref track)
                    : info.Car is { } car ? CheckCar(info, car, e)
                    : CheckPlacement(info, e, clear: clear);
                if (check.Verdict == Verdict.Refused)
                {
                    refused.Add((k, check.Why ?? "it can't go there"));
                    continue;
                }
                if (check.Clears is { } gone) clears.UnionWith(gone);
                if (check.Missing is { } cells) missing.UnionWith(cells);
                else if (check.Verdict == Verdict.NotBuildableYet) waiting.Add(k);
            }
            build.Add(e);
        }
        // Foundation the blueprint brings with it covers what it needs.
        if (FoundationTile is { } foundation)
            missing.ExceptWith(held.Tiles.Where(t => t.Name == foundation).Select(t => (t.X, t.Y)));
        return new PrintCheck(build, same, refused, missing, waiting, clears);
    }

    private Ghost PrintGhost(Point world)
    {
        SnapPrint(world);
        var key = (PrintBounds().TopLeft, _printTurns, Canvas.Scene, ForceBuild, SuperForceBuild, _history!.Blueprint);
        if (Canvas.Ghost is { } last && Equals(_printGhostKey, key)) return last;
        _printGhostKey = key;
        var held = _print!;
        var check = CheckPrint();
        bool platform = _surface?.Platform ?? Scene.OnPlatform(_history.Blueprint, _prototypes);
        var ghost = Scene.GhostOf(held.Entities, _prototypes, platform, blocked: false, _history.Blueprint, Canvas.Scene);
        var parts = ghost.Parts.ToList();
        var refused = check.Refused.Select(r => r.Index).ToHashSet();
        var waiting = check.Waiting.ToHashSet();
        for (int k = 0; k < held.Entities.Count && k < parts.Count; k++)
            if (refused.Contains(k) || waiting.Contains(k))
                parts[k] = parts[k] with { Blocked = refused.Contains(k), Warning = waiting.Contains(k) };
        var color = held.Tiles.Count > 0 && _prototypes?.TileColor(held.Tiles[0].Name) is { } c ? Color.FromRgb(c.R, c.G, c.B) : Colors.Gray;
        return ghost with
        {
            Parts = parts,
            Marks = check.Missing.Select(m => new Rect(m.X, m.Y, 1, 1)).ToList(),
            Tiles = held.Tiles.Select(t => new Rect(t.X, t.Y, 1, 1)).ToList(),
            // What super-forced build would remove from its way goes from under it.
            Replaced = check.Clears.Count > 0 ? new HashSet<int>([.. ghost.Replaced ?? new HashSet<int>(), .. check.Clears]) : ghost.Replaced,
            TileColor = color,
        };
    }

    /// <summary>
    /// Places the blueprint in hand where it stands, as the game builds one: buildings already there
    /// the same way round are left be; with any in the way (or foundation missing) nothing is built,
    /// unless Shift is held (the game's force build), which builds the rest and lays the missing
    /// foundation; Ctrl+Shift (super-forced) also removes what's in the way of those that could go
    /// once it is. The blueprint's tiles go down where each may. One step of undo.
    /// <paramref name="quiet"/>: along a drag, where a copy that can't go is skipped without a word.
    /// </summary>
    private bool PlacePrint(bool quiet)
    {
        var held = _print!;
        var blueprint = _history!.Blueprint;
        var check = CheckPrint();
        if (check.Refused.Count > 0 && !ForceBuild)
        {
            if (!quiet)
                Message($"{(check.Refused.Count == 1 ? "1 building" : $"{check.Refused.Count:N0} buildings")} can't go here " +
                        $"({check.Refused[0].Why.TrimEnd('.')}): Shift+click builds the rest, as in the game.");
            return false;
        }
        if (check.Missing.Count > 0 && !ForceBuild)
        {
            if (!quiet) Message($"Foundation is missing under the blueprint ({check.Missing.Count:N0} cells): Shift+click lays it, as in the game.");
            return false;
        }
        // Its parameters merge into the blueprint's, renumbered where they would clash (blueprint-parameters §7).
        var merge = ParameterMerge.Plan(blueprint.Json, held.Parameters, held.Entities.Select(e => e.Json), held.Schedules, out string? refusal);
        if (refusal is not null)
        {
            if (!quiet) Message(refusal);
            return false;
        }
        JsonObject Placed(JsonObject json) => merge is { Renumbers: true } ? merge.Place(json, entity: true) : json;
        var schedules = merge is { Renumbers: true } ? held.Schedules.Select(s => merge.Place(s, entity: false)).ToList() : held.Schedules;
        var edits = new List<IEdit>();
        if (check.Clears.Count > 0)
            edits.Add(new RemoveEntities(check.Clears.Where(i => i < blueprint.Entities.Count).Select(i => blueprint.Entities[i]).ToList()));
        if (check.Build.Count > 0)
        {
            var add = new AddEntities(blueprint, new Fragment(check.Build.Select(e => Placed(e.Json)).ToList(), held.Wires, schedules, held.Stock));
            edits.Add(add);
            var gone = check.Clears.Where(i => i < blueprint.Entities.Count).Select(i => blueprint.Entities[i].EntityNumber).ToHashSet();
            if (PastedPoleWires(check.Build, add, gone) is { } wires) edits.Add(wires);
        }
        // The blueprint's settings onto the same buildings already there, as the game pastes them (the user, 2026-12-23:
        // set up the first of a row, Ctrl+C it, and click it onto each of the others).
        string planet = Planet;
        var updates = check.Same
            .Where(p => _prototypes?.Find(p.From.Name) is not null)
            .Select(p => (p.To.Name, Edit: new ChangeEntities("Settings", [p.To], e =>
            {
                var info = _prototypes!.Find(e.Name)!;
                PasteOnto(Placed(p.From.Json), _prototypes.Find(p.From.Name)!, e, info, planet);
                // Unlike Shift+click, a blueprint brings its modules too (checked by the user in game, 2026-12-23).
                int inventory = AltIcons.ModuleInventory(info.Type);
                var modules = p.From.Slots(inventory);
                foreach (int slot in e.Slots(inventory).Keys.ToList()) e.SetSlot(inventory, slot, null);
                foreach (var (slot, module) in modules) e.SetSlot(inventory, slot, module.Name, module.Quality);
            })))
            .Where(u => !u.Edit.IsEmpty).ToList();
        edits.AddRange(updates.Select(u => u.Edit));
        int laid = 0;
        var byTile = held.Tiles.GroupBy(t => t.Name).ToDictionary(g => g.Key, g => g.Select(t => (t.X, t.Y)).ToList());
        if (check.Missing.Count > 0 && FoundationTile is { } foundation)
        {
            if (!byTile.TryGetValue(foundation, out var cells)) byTile[foundation] = cells = [];
            cells.AddRange(check.Missing);
        }
        foreach (var (name, cells) in byTile)
        {
            if (TilePlacementOf(name) is not { } placement) continue; // a tile no item lays
            var (lay, _) = SortCells(placement, cells);
            if (lay.Count == 0) continue;
            edits.Add(new SetTiles(lay.Select(c => new BlueprintTile(name, c.X, c.Y))));
            laid += lay.Count;
        }
        if (edits.Count == 0)
        {
            if (!quiet) Message(check.Same.Count > 0 ? "All of it is there already, set up the same." : "Nothing in it can go here.");
            return false;
        }
        if (merge?.Rows is { } rows) edits.Add(new SetKeys("Parameters", [("parameters", rows)]));
        string description = check.Build.Count == 0 && laid == 0
            ? $"Pasted settings onto {(updates.Count == 1 ? Pretty(updates[0].Name) : $"{updates.Count:N0} buildings")}"
            : "Placed " + Count(check.Build.Count, laid) + (updates.Count > 0 ? $", and pasted settings onto {updates.Count:N0} already there" : "");
        if (check.Clears.Count > 0) description += $", removing {check.Clears.Count:N0} in the way";
        if (check.Refused.Count > 0) description += $" ({check.Refused.Count:N0} in the way left out)";
        _history.Apply(new CombinedEdit(description, [.. edits])); // the status bar shows its description
        if (!quiet && check.Waiting.Count > 0)
            Message($"{description}: {check.Waiting.Count:N0} of them the game won't build yet (off the foundation).");
        return true;
    }

    /// <summary>A click (or a drag's first spot) with a blueprint in hand; along a drag, a copy at each blueprint's length along one line, as the game lays them.</summary>
    private void PlacePrintAt(Point world, bool first)
    {
        SnapPrint(world);
        var bounds = PrintBounds();
        if (first)
        {
            _printDragFrom = bounds;
            _printDragAxis = 0;
            _printDragReach = 0;
            PlacePrint(quiet: false);
            return;
        }
        double dx = bounds.Left - _printDragFrom.Left, dy = bounds.Top - _printDragFrom.Top;
        if (_printDragAxis == 0)
        {
            if (dx == 0 && dy == 0) return;
            _printDragAxis = Math.Abs(dx) >= Math.Abs(dy) ? 1 : 2;
        }
        int grid = PrintGrid;
        // A gridded blueprint goes a cell apart, not its own length apart (blueprint-setup §4.3).
        double length = _print!.Grid is not null ? (_printDragAxis == 1 ? _print.Cell.Width : _print.Cell.Height)
            : _printDragAxis == 1 ? _printDragFrom.Width : _printDragFrom.Height;
        int step = (int)(Math.Ceiling(length / grid) * grid);
        int reach = (int)Math.Round((_printDragAxis == 1 ? dx : dy) / step);
        if (reach == _printDragReach) return;
        int by = reach > _printDragReach ? 1 : -1;
        for (int j = _printDragReach + by; j != reach + by; j += by)
        {
            var now = PrintBounds();
            int tx = (int)(_printDragFrom.Left + (_printDragAxis == 1 ? j * step : 0) - now.Left);
            int ty = (int)(_printDragFrom.Top + (_printDragAxis == 2 ? j * step : 0) - now.Top);
            _print!.Move(tx, ty);
            PlacePrint(quiet: true);
        }
        _printDragReach = reach;
        SnapPrint(world);
        UpdateGhost();
    }

    /// <summary>
    /// The copper wires pasted poles take to the poles already there, as the game wires a blueprint's
    /// poles when they are built (checked by the user): each pasted pole in turn, as a placed pole
    /// connects (<see cref="PoleWiring.Connect"/>), its own wires from the blueprint counting towards
    /// its limit. Pasted poles aren't wired to each other: the blueprint's own wires say how they join.
    /// </summary>
    private AddWires? PastedPoleWires(List<BlueprintEntity> built, AddEntities add, IReadOnlySet<int>? gone = null)
    {
        var before = Poles(gone);
        if (before.Count == 0) return null;
        var copper = CopperWires(gone);
        var numbers = new Dictionary<int, int>();
        for (int k = 0; k < built.Count && k < add.Added.Count; k++)
            numbers[built[k].EntityNumber] = new BlueprintEntity(add.Added[k]).EntityNumber;
        foreach (var w in _print!.Wires)
            if (w.Connector1 == PoleWiring.Copper && w.Connector2 == PoleWiring.Copper
                && numbers.TryGetValue(w.Entity1, out int a) && numbers.TryGetValue(w.Entity2, out int b))
                copper.Add(PoleWiring.Pair(a, b));
        var wires = new List<BlueprintWire>();
        foreach (var json in add.Added)
        {
            if (PoleOf(new BlueprintEntity(json)) is not { } pole) continue;
            int room = pole.Info.AutoConnect - copper.Count(p => p.A == pole.Id || p.B == pole.Id);
            if (room <= 0) continue;
            foreach (int other in PoleWiring.Connect(pole, before, copper).Take(room))
            {
                wires.Add(CopperWire(pole.Id, other));
                copper.Add(PoleWiring.Pair(pole.Id, other));
            }
        }
        return wires.Count > 0 ? new AddWires(wires) : null;
    }

    private Dictionary<string, TilePlacement?>? _tilePlacements;

    /// <summary>How the palette's item lays a tile (concrete, foundation, ...); null for a tile no item lays.</summary>
    private TilePlacement? TilePlacementOf(string tile)
    {
        if (_prototypes is null) return null;
        _tilePlacements ??= [];
        if (_tilePlacements.TryGetValue(tile, out var known)) return known;
        var found = _prototypes.Palette.SelectMany(g => g.Rows).SelectMany(r => r).FirstOrDefault(i => i.Tile?.Tile == tile)?.Tile;
        _tilePlacements[tile] = found;
        return found;
    }
}
