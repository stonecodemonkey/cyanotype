using System.IO;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Blueprint.Format;
using Blueprint.GameData;
using Blueprint.Render;

namespace Blueprint.App;

/// <summary>
/// The editor: a building in hand, drawn at the cursor; placing, rotating, the pipette (Q), undo,
/// and saving each change back to the library file a second after it is made.
/// </summary>
public partial class MainWindow
{
    /// <summary>How long after the last change the blueprint is written back to its file.</summary>
    private static readonly TimeSpan SaveDelay = TimeSpan.FromSeconds(1);

    private EditHistory? _history;
    private BlueprintFile? _editFile;   // the file the history's blueprint belongs to
    private string? _editPath;          // where it is saved; null for one not in the library
    private DispatcherTimer? _saveTimer;
    private string? _hand;              // the building in hand (an entity name), or null
    private int _handDirection;
    private bool _handMirror;           // flipped by H or V, for buildings that mirror
    private string _handQuality = "normal"; // the quality the building in hand is held at (the palette's, or Q's)
    private Point? _mouseWorld;         // the world point under the mouse, while it is over the canvas

    private void HookEditor()
    {
        SetPaletteOpen(_settings.ShowPalette);
        if (_options.Alt is { } alt) Canvas.AltMode = alt; // dev: this run only, not remembered
        else SetAltMode(_settings.AltMode);
        Canvas.WorldMouseMove += world =>
        {
            if ((_options.Hand is not null || _options.Mouse is not null) && _options.Screenshot is not null) return; // a dev shot: the cursor is where --mouse says
            _mouseWorld = world;
            UpdateGhost();
            ShowProblemUnder(world);
        };
        Canvas.MouseLeave += (_, _) =>
        {
            if ((_options.Hand is not null || _options.Mouse is not null) && _options.Screenshot is not null) return;
            _mouseWorld = null;
            UpdateGhost();
        };
        Canvas.Clicked += ClickedCanvas;
        Canvas.SizeChanged += (_, _) =>
        {
            KeepPaletteInside();
            KeepInside(BuildingWindow, BuildingOffset);
            KeepInside(PickerPanel, PickerOffset);
            KeepInside(SetupPanel, SetupOffset);
        };
        PreviewMouseDown += PickerClickOutside;
        PreviewMouseMove += (_, _) => MoveCursorItem();
        Canvas.PlaceRequested += (world, first) =>
        {
            if (SettingsOpen) return; // clicks on the canvas do nothing while a building's window is open (m4-design §2)
            if (first) CommitSetupText(); // typing in the setup panel is committed before the click's step (blueprint-setup §2)
            if (first) _history?.BeginGroup(); // a click and its drag are one step of undo, as in the game
            Place(world, first);
        };
        Canvas.PlaceEnded += EndGroup;
        HookMining();
        HookCopyPaste();
        HookSettingsPaste();
        _saveTimer = new DispatcherTimer(SaveDelay, DispatcherPriority.Background, (_, _) => SaveNow(), Dispatcher);
        _saveTimer.Stop();
        Closing += (_, _) =>
        {
            CommitPendingField(); // typing in a Fields box, then the app closed: kept, as a close of the window keeps it
            CommitSetupText();
            FlushSave();
        };
    }

    /// <summary>
    /// Closes a drag's group of edits: what it did becomes one step of undo, and the status bar
    /// says it all ("Placed 12 transport-belt") instead of the last building.
    /// </summary>
    private void EndGroup()
    {
        if (_history?.EndGroup() is { } group) Message(_editPath is null ? group.Description + " (not saved: this blueprint isn't in the library; copy it with Ctrl+C)" : group.Description);
        UpdateUndoButtons();
    }

    /// <summary>The toolbar's Undo and Redo: enabled when there is a step to take, named in the tooltip.</summary>
    private void UpdateUndoButtons()
    {
        var undo = _history?.NextUndo;
        var redo = _history?.NextRedo;
        UpdateBar();
    }

    /// <summary>Starts editing what is now on the canvas, saving the last one's changes first.</summary>
    private void StartEditing(Format.Blueprint blueprint)
    {
        if (_history?.Blueprint == blueprint) return; // drawn again (game data arrived), same edits
        CommitSetupText(); // the setup panel's typing belongs to the blueprint it was typed for
        if (_setup?.Kind == SetupKind.Blueprint) CloseSetup(commit: false);
        if (_newDraft is not null) CloseDraft(); // its box was over the blueprint being left
        if (ParamOpen) CloseParametrise(); // its rows belong to the blueprint it opened on
        _history?.EndGroup();
        FlushSave();
        _history = new EditHistory(blueprint);
        FollowDefaultIcons(_history);
        _history.Changed += OnEdited;
        CloseSettings();
        _editFile = _file;
        _editPath = _shownPath;
        UpdateUndoButtons();
        UpdateGhost();
    }

    /// <summary>
    /// A library file or folder moved (renamed, dragged elsewhere) or, with <paramref name="to"/>
    /// null, was deleted: the blueprint being edited follows it, or stops being saved.
    /// </summary>
    private void EditedFileMoved(string from, string? to)
    {
        if (_editPath is null) return;
        if (string.Equals(_editPath, from, StringComparison.OrdinalIgnoreCase)) _editPath = to;
        else if (_editPath.StartsWith(from + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            _editPath = to is null ? null : to + _editPath[from.Length..];
    }

    private bool _tilesChanged;   // the last edit laid or took tiles: draw them afresh

    private static bool TouchesTiles(IEdit edit) => edit is SetTiles or RemoveTiles or MoveAll || edit is CombinedEdit c && c.Edits.Any(TouchesTiles);

    private void OnEdited(IEdit edit)
    {
        if (ParamOpen) CloseParametrise(); // its rows were read from the blueprint as it was (§5)
        _tilesChanged = TouchesTiles(edit);
        if (_tilesChanged) _tileVersion++;
        if (!InfoOnly(edit)) Rebuild();
        else if (Canvas.Scene is { } scene) ShowCounts(_history!.Blueprint, scene); // label, description, icons: nothing drawn changes
        ShowHeaderName(_history!.Blueprint);
        ShowGridCell(_history.Blueprint);
        UpdateUndoButtons();
        RefreshSettings();
        RefreshSetup();
        if (_editPath is null) Message(edit.Description + " (not saved: this blueprint isn't in the library; copy it with Ctrl+C)");
        else
        {
            Message(edit.Description);
            _saveTimer!.Stop();
            _saveTimer.Start();
            if (TouchesLabel(edit)) FollowEditedLabel(); // the file takes the new name at once (blueprint-setup §3.1)
        }
    }

    /// <summary>Lays the blueprint out again after an edit, keeping the view and the tiles (edits don't touch tiles yet).</summary>
    private void Rebuild()
    {
        if (_history is null) return;
        if (_rebuildHeld)
        {
            _rebuildWanted = true;
            return;
        }
        var scene = Scene.Build(_history.Blueprint, _prototypes, _tilesChanged ? null : Canvas.Scene?.Tiles, _surface?.Platform);
        _tilesChanged = false;
        ShowScene(scene, _history.Blueprint);
        ShowCounts(_history.Blueprint, scene);
        UpdateGhost();
    }

    private bool _rebuildHeld, _rebuildWanted;

    /// <summary>
    /// Makes several edits and lays the blueprint out once, after the last. A line dragged while the view scrolls places
    /// several buildings a frame, and laying all of it out for each was 20 ms. Meanwhile the scene is the one before the
    /// first edit: nothing in <paramref name="edits"/> may read it.
    /// </summary>
    private void Together(Action edits)
    {
        _rebuildHeld = true;
        try { edits(); }
        finally
        {
            _rebuildHeld = false;
            if (_rebuildWanted)
            {
                _rebuildWanted = false;
                Rebuild();
            }
        }
    }

    /// <summary>Writes pending changes now (before showing another blueprint, moving a file, or closing).</summary>
    private void FlushSave()
    {
        if (_saveTimer?.IsEnabled != true) return;
        SaveNow();
    }

    private void SaveNow()
    {
        _saveTimer?.Stop();
        if (_history is not { IsDirty: true } || _editPath is null || _editFile is null) return;
        try
        {
            Library.Library.WriteAllTextSafely(_editPath, _editFile.Encode());
            _history.MarkSaved();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Message($"Couldn't save {Path.GetFileName(_editPath)}: {e.Message}");
        }
    }

    // ---- The hand ----

    /// <summary>Puts a building in hand (null empties it) at a quality, facing and mirrored as the last one was when it can.</summary>
    private void Take(string? entity, int direction = 0, bool mirror = false, string quality = "normal")
    {
        _handQuality = _prototypes?.Settings.Quality(quality) is not null ? quality : "normal";
        if (_cursorItem is not null) SetCursorItem(null); // one thing in hand: a building replaces a module
        DropCopied();
        _handTile = null;
        NoteUnsavedDropped();
        _print = null;
        _hand = entity;
        _railFrom = null;
        _railHeading = null;
        if (entity is not null || _tool != Tool.None) SetTool(Tool.None);
        var info = entity is not null ? _prototypes?.Find(entity) : null;
        _handDirection = info is not null ? Fit(direction, info.Directions) : 0;
        _handMirror = mirror && info is { Mirrors: true };
        UpdateGhost();
        if (entity is not null) Canvas.Focus();
    }

    /// <summary>The direction nearest to <paramref name="direction"/> that a building with that many steps can face.</summary>
    private static int Fit(int direction, int directions) => directions switch
    {
        16 => direction,
        8 => direction / 2 * 2,
        4 => direction / 4 * 4,
        2 => direction / 4 % 2 * 4,
        _ => 0,
    };

    /// <summary>The next direction a turn gives, as R (or Shift+R, <paramref name="back"/>) turns it in the game.</summary>
    private static int Turn(int direction, int directions, bool back) => directions switch
    {
        16 => (direction + (back ? 15 : 1)) % 16,
        8 => (direction + (back ? 14 : 2)) % 16,
        4 => (direction + (back ? 12 : 4)) % 16,
        2 => direction == 0 ? 4 : 0,
        _ => direction,
    };

    /// <summary>The building in hand as it would stand under the cursor, snapped to the grid; null with an empty hand.</summary>
    private BlueprintEntity? HandAt(Point world)
    {
        if (_hand is null || _prototypes?.Find(_hand) is not { } info) return null;
        if (RailInHand) return RailHandAt(world);
        if (info.Train is not null) return VehicleAt(world)?.Entity;
        if (info.Car is not null) return CarAt(world)?.Entity;
        var entity = new BlueprintEntity(new JsonObject
        {
            ["entity_number"] = 1,
            ["name"] = _hand,
            ["position"] = new JsonObject { ["x"] = 0, ["y"] = 0 },
        })
        { Direction = _handDirection, Mirror = _handMirror, Quality = _handQuality };
        PlacedDefaults.Apply(entity.Json, info.Type); // what the game writes on placing (the combinators, the speaker)
        (entity.X, entity.Y) = Placement.Snap(info, world.X, world.Y, _handDirection);
        Pair(entity, info);
        if (IsSignal(info)) ChooseSignalLayer(entity); // elevated track first, where the cursor is over it as drawn
        if (TakesTrackFacing(info)) FaceTrack(entity, info); // a signal or stop faces as the track where it stands says
        if (info.Type == "rail-support") SnapSupport(entity, world);
        if (info.Type == "rail-ramp") SnapRamp(entity, world);
        return entity;
    }

    /// <summary>
    /// An underground in hand pairs where it stands, as the game decides when it is placed: an
    /// underground belt becomes the exit of an entrance behind it (its <c>type</c>); a pipe to ground
    /// turns end for end to meet one (see <see cref="PairsWithPipeToGround"/>). Starts from the hand's direction.
    /// </summary>
    private void Pair(BlueprintEntity entity, EntityInfo info)
    {
        if (info.Underground is { } underground)
            entity.Json["type"] = PairsWithEntrance(entity, underground) is null ? "input" : "output";
        else if (info.UndergroundReach > 0)
        {
            entity.Direction = _handDirection;
            if (PairsWithPipeToGround(entity, info.UndergroundReach)) entity.Direction = (_handDirection + 8) % 16;
        }
    }

    /// <summary>
    /// Whether a pipe to ground in hand meets another as its other end, as the game turns it to: the
    /// nearest pipe to ground of the same kind on the line its open end faces, within reach, facing
    /// the same way as the hand (so its underground side points back at this one). This one then turns
    /// end for end to meet it. A nearest one facing the other way is already an other end: this one
    /// starts a new pair, as it is. (A pair is two facing apart: in the game's capture, a vertical
    /// pair is north on top and south below.)
    /// </summary>
    private bool PairsWithPipeToGround(BlueprintEntity entity, int reach)
    {
        if (_history is null || Canvas.Scene is not { } scene) return false;
        int way = SpriteReader.Direction4(entity.Direction);
        var (sx, sy) = Steps[way];
        for (int k = 1; k <= reach; k++)
        {
            int i = scene.ItemAt(new Point(entity.X + sx * k, entity.Y + sy * k));
            if (i < 0 || i >= _history.Blueprint.Entities.Count) continue;
            var other = _history.Blueprint.Entities[i];
            if (other.Name != entity.Name || Math.Abs(other.X - entity.X - sx * k) > 0.01 || Math.Abs(other.Y - entity.Y - sy * k) > 0.01) continue;
            int otherWay = SpriteReader.Direction4(other.Direction);
            if (otherWay == way) return true;
            if (otherWay == (way + 2) % 4) return false;
        }
        return false;
    }

    private static readonly (int X, int Y)[] Steps = [(0, -1), (1, 0), (0, 1), (-1, 0)];

    /// <summary>
    /// As the game decides when an underground is placed: the nearest underground of the same
    /// kind facing the same way behind it, within reach, if that one is an entrance (the new one
    /// becomes its exit); null when there is none, or the nearest is an exit (the new one is an entrance).
    /// </summary>
    private BlueprintEntity? PairsWithEntrance(BlueprintEntity entity, UndergroundArt underground) =>
        NearestUnderground(entity, underground, backward: true) is { } found && !Scene.IsExit(found) ? found : null;

    /// <summary>The nearest underground of the same kind, facing the same way, ahead of (or behind) one, within reach.</summary>
    private BlueprintEntity? NearestUnderground(BlueprintEntity entity, UndergroundArt underground, bool backward)
    {
        if (_history is null || Canvas.Scene is not { } scene) return null;
        int way = BeltShapes.Way(entity.Direction);
        var (sx, sy) = Steps[backward ? (way + 2) % 4 : way];
        int x = (int)Math.Floor(entity.X), y = (int)Math.Floor(entity.Y);
        for (int k = 1; k <= underground.MaxDistance; k++)
        {
            if (!scene.Conveyors.TryGetValue((x + sx * k, y + sy * k), out var c) || c.Way != way) continue;
            if (c.Kind is not (ConveyorKind.UndergroundIn or ConveyorKind.UndergroundOut)) continue;
            if (c.Index < 0 || c.Index >= _history.Blueprint.Entities.Count) continue;
            var other = _history.Blueprint.Entities[c.Index];
            if (other.Name == entity.Name) return other;
        }
        return null;
    }

    /// <summary>The other end of an underground's pair, or null: an entrance's exit ahead, an exit's entrance behind.</summary>
    private BlueprintEntity? PartnerOf(BlueprintEntity entity, UndergroundArt underground)
    {
        bool exit = Scene.IsExit(entity);
        return NearestUnderground(entity, underground, backward: exit) is { } other && Scene.IsExit(other) != exit ? other : null;
    }

    private static Box BoxOf(EntityInfo info, BlueprintEntity entity) =>
        Placement.Facing(info.CollisionBox, entity.Direction);

    private static Rect FootprintOf(EntityInfo info, BlueprintEntity entity)
    {
        var box = BoxOf(info, entity);
        return new Rect(entity.X + box.Left, entity.Y + box.Top, box.Width, box.Height);
    }

    /// <summary>The hand at the cursor, and the cursor boxes that go with it.</summary>
    private void UpdateGhost()
    {
        KeepBuildWithHand();
        SyncUnsavedHand();
        UpdateHandGhost();
        UpdateRailLayerText();
        UpdateCursorBoxes();
    }

    /// <summary>
    /// What is in hand isn't drawn while the view moves (the user, 2027-01-01): it can't be aimed then, and buildings it
    /// would change make the whole view be drawn each frame. But for track being planned, whose path is followed as the
    /// view goes, and a mouse button at work.
    /// </summary>
    private bool HandHidden => Canvas.Panning && !Canvas.ButtonBusy && !RailPlanning;

    private void UpdateHandGhost()
    {
        if (HandHidden)
        {
            if (Canvas.Ghost is not null) Canvas.Ghost = null;
            return;
        }
        if (WireInHand)
        {
            Canvas.Ghost = WireGhost();
            return;
        }
        if (_handTile is not null)
        {
            Canvas.Ghost = _history is not null && _mouseWorld is { } at ? TileGhost(at) : null;
            return;
        }
        if (_print is not null)
        {
            Canvas.Ghost = _history is not null && _mouseWorld is { } at ? PrintGhost(at) : null;
            return;
        }
        if (RailInHand)
        {
            Canvas.Ghost = _mouseWorld is { } point ? RailGhost(point) : null;
            return;
        }
        if (VehicleInHand is not null)
        {
            Canvas.Ghost = _mouseWorld is { } point ? VehicleGhost(point) : null;
            return;
        }
        if (CarInHand is not null)
        {
            Canvas.Ghost = _mouseWorld is { } point ? CarGhost(point) : null;
            return;
        }
        if (_history is null || _mouseWorld is not { } world || HandAt(world) is not { } entity)
        {
            if (Canvas.Ghost is not null) Canvas.Ghost = null;
            return;
        }
        var info = _prototypes!.Find(entity.Name)!;
        bool platform = _surface?.Platform ?? Scene.OnPlatform(_history.Blueprint, _prototypes);
        var check = CheckPlacement(info, entity, replace: true, clear: SuperForceBuild);
        var ghost = Scene.GhostOf([entity], _prototypes, platform, check.Verdict == Verdict.Refused, _history.Blueprint, Canvas.Scene);
        Canvas.Ghost = ghost
            with
            {
                // What it would replace, or remove from its way, goes from under it.
                Replaced = check.Replaces >= 0 || check.Clears is not null
                    ? new HashSet<int>([.. ghost.Replaced ?? new HashSet<int>(), .. check.Clears ?? [], .. check.Replaces >= 0 ? [check.Replaces] : Array.Empty<int>()])
                    : ghost.Replaced,
                // Foundation that force build would lay shows as the game shows it: red boxes on those cells, nothing more.
                Warning = check.Verdict == Verdict.NotBuildableYet && check.Missing is null,
                Marks = check.Marks?.Select(b => new Rect(b.Left, b.Top, b.Width, b.Height)).ToList(),
                // A pole: the area it powers at its quality, and the wires it would take where it can go (none out of reach).
                Supply = PoleOf(entity)?.Info is { SupplyArea: > 0 } pole
                    ? new Rect(entity.X - pole.SupplyArea, entity.Y - pole.SupplyArea, 2 * pole.SupplyArea, 2 * pole.SupplyArea)
                    : null,
                Wires = info.Pole is not null && check.Verdict != Verdict.Refused ? GhostWires(entity, check.Clears) : null,
                PlacedSupply = info.Pole is not null ? PlacedSupply() : null,
                // A signal or stop: the track's blocks and the free spots, as the game shows them.
                Overlay = TakesTrackFacing(info) ? TrackOverlay(info, entity) : null,
            };
    }

    /// <summary>Places the building in hand at a world point (a click, or each new spot along a drag).</summary>
    private void Place(Point world, bool first)
    {
        if (_history is null)
        {
            ShowLibraryIfHidden(); // docs/library-panel.md §1
            Message("Open a blueprint first, or make one (right-click the library, New blueprint).");
            return;
        }
        if (_handTile is not null)
        {
            PlaceTiles(world, first);
            return;
        }
        if (_print is not null)
        {
            if (BuildOpen) Message("Choose its values, then the check (blueprint parameters).");
            else PlacePrintAt(world, first);
            return;
        }
        if (RailInHand)
        {
            PlaceRail(world, first);
            return;
        }
        if (VehicleInHand is not null)
        {
            PlaceVehicle(world, first);
            return;
        }
        if (CarInHand is not null)
        {
            PlaceCar(world, first);
            return;
        }
        if (HandAt(world) is not { } entity) return;
        var info = _prototypes!.Find(entity.Name)!;
        // A pole's reach is at the quality it is held at.
        if (!first && PoleOf(entity)?.Info is { } pole)
        {
            DragPole(world, info, pole);
            return;
        }
        if (first && StartDragOnPole(world, entity)) return;
        if (first)
        {
            _dragPreviousPole = null;
            _dragCarriesCircuit = false;
            _dragFrom = new Point(entity.X, entity.Y);
            _dragAxis = 0;
            _dragReach = 0;
            _dragPairFrom = 0;
            if (PoleOf(entity)?.Info is { } held) StartPoleDrag(world, new Point(entity.X, entity.Y), held.Reach);
            var check = CheckPlacement(info, entity, replace: true, clear: SuperForceBuild);
            if (check.Verdict == Verdict.Refused || check.Missing is not null && !ForceBuild)
            {
                Message(check.Why!);
                return;
            }
            Build(entity, check);
            if (check.Missing is null && check.Why is { } why) Message(why); // placed, but the game won't build it yet
            return;
        }
        // A drag builds along one line, as in the game: the first move away from the first
        // building picks the row or the column, and moving off it builds nothing new. Every
        // spot along the line is filled, however fast the mouse moves.
        var box = BoxOf(info, entity);
        double dx = entity.X - _dragFrom.X, dy = entity.Y - _dragFrom.Y;
        if (_dragAxis == 0)
        {
            if (dx == 0 && dy == 0) return;
            _dragAxis = Math.Abs(dx) >= Math.Abs(dy) ? 1 : 2;
        }
        double step = _dragAxis == 1 ? Scene.Footprint(box.Width) : Scene.Footprint(box.Height);
        int reach = (int)Math.Round((_dragAxis == 1 ? dx : dy) / step);
        if (reach == _dragReach) return;
        int by = reach > _dragReach ? 1 : -1;
        // Undergrounds go in pairs at full reach: the exit as far from its entrance as the pair can span,
        // the next entrance on the spot after it; nothing between.
        int span = info.Underground?.MaxDistance ?? info.UndergroundReach;
        BlueprintEntity At(int j) => new((JsonObject)entity.Json.DeepClone())
        {
            X = _dragAxis == 1 ? _dragFrom.X + j * step : _dragFrom.X,
            Y = _dragAxis == 2 ? _dragFrom.Y + j * step : _dragFrom.Y,
        };
        // Side by side, they don't get in each other's way: all are checked, then placed together. Not so undergrounds, which
        // pair with the one before, what stands by track, and what is removed or laid for one, which the next may share.
        if (span == 0 && !TakesTrackFacing(info))
        {
            var line = new List<(BlueprintEntity At, PlacementCheck Check, BlueprintEntity? Old)>();
            for (int j = _dragReach + by; j != reach + by; j += by)
            {
                var at = At(j);
                var check = CheckPlacement(info, at, replace: true, clear: SuperForceBuild);
                if (check.Verdict == Verdict.Refused || check.Missing is not null && !ForceBuild) continue; // what can't go is skipped quietly
                line.Add((at, check, Replaced(check)));
            }
            if (line.All(l => l.Check is { Clears: null, Missing: null }))
            {
                Together(() =>
                {
                    foreach (var (at, check, old) in line) Build(at, check, old);
                });
                _dragReach = reach;
                return;
            }
        }
        for (int j = _dragReach + by; j != reach + by; j += by)
        {
            if (span > 0)
            {
                int apart = Math.Abs(j - _dragPairFrom);
                if (apart < span || apart > span + 1) continue;
                if (apart == span + 1) _dragPairFrom = j;
            }
            var at = At(j);
            Pair(at, info); // where it stands, among those the drag has placed so far
            if (TakesTrackFacing(info)) FaceTrack(at, info);
            var check = CheckPlacement(info, at, replace: true, clear: SuperForceBuild);
            if (check.Verdict != Verdict.Refused && (check.Missing is null || ForceBuild)) // what can't go is skipped quietly
                Build(at, check);
        }
        _dragReach = reach;
    }

    /// <summary>Shift held: the game's force build, which lays foundation where a building needs it.</summary>
    private static bool ForceBuild => (Keyboard.Modifiers & ModifierKeys.Shift) != 0;

    /// <summary>
    /// Ctrl+Shift held: the game's super-forced build, which also removes what's in the way, where the
    /// building could go once it is (in the game, it marks them for deconstruction).
    /// </summary>
    private static bool SuperForceBuild => (Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Shift)) == (ModifierKeys.Control | ModifierKeys.Shift);

    /// <summary>
    /// Adds a building; with foundation missing under it (force build), the foundation too; a pole
    /// with the copper wires it takes, as the game wires it. One step of undo.
    /// </summary>
    private void Build(BlueprintEntity entity, PlacementCheck check) => Build(entity, check, Replaced(check));

    /// <summary>The building a check says would be replaced. By its index, which the next edit may change.</summary>
    private BlueprintEntity? Replaced(PlacementCheck check) =>
        check.Replaces >= 0 && check.Replaces < _history!.Blueprint.Entities.Count ? _history.Blueprint.Entities[check.Replaces] : null;

    private void Build(BlueprintEntity entity, PlacementCheck check, BlueprintEntity? old)
    {
        if (check.Missing is { Count: > 0 } needed && FoundationTile is not null && ClosesHole(needed))
        {
            Message($"The foundation under {entity.Name} would leave a hole in the platform: the game allows no holes.");
            return;
        }
        var blueprint = _history!.Blueprint;
        var oldType = old is null ? null : _prototypes!.Find(old.Name)?.Type;
        var newType = _prototypes!.Find(entity.Name)?.Type;
        // A rail signal and a chain signal replace each other keeping what they share and their wires (m5-plan C8 item 15).
        bool sameType = old is not null && (oldType == newType || oldType is "rail-signal" or "rail-chain-signal" && newType is "rail-signal" or "rail-chain-signal");
        if (old is not null && sameType)
        {
            // Replacing one of its own type (a chest, a belt, a pole) keeps its settings and wires, as the game does.
            entity = new BlueprintEntity((JsonObject)entity.Json.DeepClone());
            foreach (var (key, value) in old.Json)
                if (!entity.Json.ContainsKey(key) && key is not ("entity_number" or "name" or "position" or "direction" or "mirror" or "quality" or "type"))
                    entity.Json[key] = value?.DeepClone();
            if (oldType != newType && newType is not null) SettingsPaste.FitSignalKind(entity.Json, newType);
        }
        var add = new AddEntities(blueprint, new Fragment([entity.Json], []));
        var edits = new List<IEdit>();
        // Replacing one of its own type keeps its route plan (a hub's schedules), under the new number.
        if (old is not null && sameType) edits.Add(new RenumberSchedules(old.EntityNumber, new BlueprintEntity(add.Added[0]).EntityNumber));
        if (old is not null) edits.Add(new RemoveEntities([old]));
        var cleared = check.Clears?.Where(i => i < blueprint.Entities.Count).Select(i => blueprint.Entities[i]).ToList();
        if (cleared is { Count: > 0 }) edits.Add(new RemoveEntities(cleared));
        edits.Add(add);
        string description = old is not null ? $"Replaced {old.Name} with {entity.Name}"
            : cleared is { Count: > 0 } ? $"{add.Description}, removing {(cleared.Count == 1 ? cleared[0].Name : $"{cleared.Count} buildings")} in the way"
            : add.Description;
        if (check.Missing is { Count: > 0 } cells && FoundationTile is { } tile)
        {
            edits.Add(new SetTiles(cells.Select(c => new BlueprintTile(tile, c.X, c.Y))));
            description += $" with {cells.Count} foundation";
        }
        int number = new BlueprintEntity(add.Added[0]).EntityNumber;
        if (old is not null)
        {
            if (sameType && blueprint.Wires.Where(w => w.Entity1 == old.EntityNumber || w.Entity2 == old.EntityNumber).ToList() is { Count: > 0 } kept)
                edits.Add(new AddWires(kept.Select(w => w with
                {
                    Entity1 = w.Entity1 == old.EntityNumber ? number : w.Entity1,
                    Entity2 = w.Entity2 == old.EntityNumber ? number : w.Entity2,
                })));
        }
        else if (WiresForPlaced(entity, number, cleared?.Select(c => c.EntityNumber).ToHashSet()) is { } wires)
        {
            edits.Add(wires);
            description += ", with its wires";
        }
        if (PoleOf(entity) is not null) _dragPreviousPole = number;
        _history.Apply(edits.Count == 1 ? add : new CombinedEdit(description, [.. edits]));
        if (old is not null || cleared is { Count: > 0 }) Message(description + ".");
    }

    private Point _dragFrom;    // where the drag's first building stands
    private int _dragAxis;      // 0 until the drag moves; then 1 along a row, 2 down a column
    private int _dragReach;     // how many buildings along the line the drag has reached (minus: the other way)
    private int _dragPairFrom;  // undergrounds: the spot along the line of the last entrance the drag placed

    // ---- Keys ----

    /// <summary>The editor's keys, as the game binds them. True when handled.</summary>
    private bool EditorKey(KeyEventArgs e)
    {
        var modifiers = Keyboard.Modifiers;
        if (LibrarySearchEscape(e)) return true; // the library's search box (docs/library-search.md §2.2)
        // Esc in the palette's search box closes the search first; a second Esc acts as usual (m4-design §3).
        if (e.Key == Key.Escape && SearchOpen && Keyboard.FocusedElement == PaletteSearch)
        {
            CloseSearch();
            return true;
        }
        // A picker over a building's window: Esc in its search box closes the search; else Esc or E closes the picker.
        if (PickerOpen && e.Key == Key.Escape && ClosePickerSearch()) return true;
        if (PickerOpen && e.Key is Key.Escape or Key.E && Keyboard.FocusedElement is not TextBox && modifiers == ModifierKeys.None)
        {
            ClosePicker();
            return true;
        }
        // Q over a picker's slot acts as a click (§4.2); over the rest of the picker it does nothing.
        if (PickerOpen && e.Key == Key.Q && Keyboard.FocusedElement is not TextBox && modifiers == ModifierKeys.None && PickerPanel.IsMouseOver)
        {
            _picker?.ClickUnderMouse();
            return true;
        }
        // The Parametrise window: Esc closes it without applying (§5.1); other keys go to its boxes, and nothing reaches the editor.
        if (ParamOpen && !PickerOpen)
        {
            if (e.Key == Key.Escape && modifiers == ModifierKeys.None)
            {
                CloseParametrise();
                return true;
            }
            return Keyboard.FocusedElement is not TextBox;
        }
        // The parametrised build: Esc is its × (§6.1); R, H and V still turn and flip the blueprint in hand.
        if (BuildOpen && !PickerOpen && e.Key == Key.Escape && modifiers == ModifierKeys.None)
        {
            BuildClose_Click(this, new RoutedEventArgs());
            return true;
        }
        if (SettingsOpen && e.Key == Key.Escape && Keyboard.FocusedElement == BuildingSearchBox && CloseBuildingSearch()) return true;
        if (Keyboard.FocusedElement is TextBox) return false;
        // "Set up new blueprint": Esc closes it and gives the tool back; the canvas takes no other key meanwhile (blueprint-tool §4.1).
        if (DraftOpen)
        {
            if (e.Key == Key.Escape) CloseDraft(keepTool: true);
            return true;
        }
        if (MoveHandGrid(e)) return true;
        // Esc with an empty hand closes the setup panel (over a planner's window too), as the game's windows close.
        if (SetupOpen && e.Key == Key.Escape && modifiers == ModifierKeys.None && !(HandFull || _tool != Tool.None || _cursorItem is not null || _copied is not null))
        {
            CloseSetup(commit: _setup?.Kind != SetupKind.Planner);
            return true;
        }
        if (SettingsOpen && modifiers == ModifierKeys.None)
        {
            // Esc empties the cursor first, then the hand; then it closes the window, as E does (m4-design §2, §4.9).
            if (e.Key == Key.Escape && (_cursorItem is not null || _copied is not null || HandFull))
            {
                Take(null);
                SetCursorItem(null);
                return true;
            }
            if (e.Key is Key.Escape or Key.E)
            {
                // Esc in a vehicle's equipment grid goes back to the vehicle's window (vehicles.md §8.5).
                if (e.Key == Key.Escape && LeaveGridView()) return true;
                CloseSettings();
                Canvas.Focus();
                return true;
            }
            // Q over Ghost cursor selection acts as a click (§4.9); anywhere else it empties the cursor, as the
            // game's Q does with something in hand (the user, 2026-12-22), and otherwise does nothing.
            if (e.Key == Key.Q)
            {
                if (BuildingWindow.IsMouseOver && _windowGrid?.EntryUnderMouse() is { } entry)
                {
                    if (BuildingColumns.Children.Count > 1) GhostCursorClick(entry.Name, _windowGrid.Quality);
                    else _windowGrid.ClickUnderMouse(); // the "Select a recipe" window: Q selects
                }
                else if (_cursorItem is not null || _copied is not null || HandFull)
                {
                    Take(null);
                    SetCursorItem(null);
                }
                return true;
            }
        }
        if (e.Key == Key.E && modifiers == ModifierKeys.None)
        {
            SetPaletteOpen(!PaletteOpen);
            return true;
        }
        if (modifiers == ModifierKeys.Control && e.Key == Key.Z) return Undo();
        if (modifiers == ModifierKeys.Control && e.Key == Key.Y || modifiers == (ModifierKeys.Control | ModifierKeys.Shift) && e.Key == Key.Z)
            return Redo();
        // Esc or Q while planning rail stops planning; the planner stays in hand (m5-plan §4 A3).
        if (e.Key is Key.Escape or Key.Q && modifiers == ModifierKeys.None && RailPlanning)
        {
            if (e.Key == Key.Escape && _railHeading is not null) // Esc ends a turned end first (A3)
            {
                _railHeading = null;
                UpdateGhost();
                return true;
            }
            StopRailPlan();
            return true;
        }
        if (e.Key == Key.Escape && (HandFull || _tool != Tool.None || _cursorItem is not null || _copied is not null))
        {
            Take(null);
            return true;
        }
        // Esc with an empty hand closes the palette, as it closes the game's windows.
        if (e.Key == Key.Escape && PaletteOpen && modifiers == ModifierKeys.None)
        {
            SetPaletteOpen(false);
            Canvas.Focus();
            return true;
        }
        // Over the palette, Q selects the slot under the mouse; R, H and V do nothing (m4-design §3).
        if (e.Key == Key.Q && modifiers == ModifierKeys.None && SelectSlotUnderMouse()) return true;
        if (!Canvas.IsMouseOver || PalettePanel.IsMouseOver || BuildingWindow.IsMouseOver || PickerPanel.IsMouseOver) return false;
        // Over the canvas, Ctrl+C and Ctrl+X take the copy and cut tools and Ctrl+V pastes into the hand;
        // over the library they copy and paste its items (the window's commands).
        if (modifiers == ModifierKeys.Control && e.Key is Key.C or Key.X)
        {
            StartTool(cut: e.Key == Key.X);
            return true;
        }
        if (modifiers == ModifierKeys.Control && e.Key == Key.V)
        {
            PasteIntoHand();
            return true;
        }
        // G with rail in hand switches the rail layer, as the game's G does (D4).
        if (e.Key == Key.G && modifiers == ModifierKeys.None && RailInHand)
        {
            SwitchRailLayer();
            return true;
        }
        if (e.Key == Key.R && modifiers is ModifierKeys.None or ModifierKeys.Shift)
        {
            Rotate(back: modifiers == ModifierKeys.Shift);
            return true;
        }
        if (e.Key is Key.H or Key.V && modifiers == ModifierKeys.None)
        {
            Flip(horizontal: e.Key == Key.H);
            return true;
        }
        if (_handTile is not null && modifiers == ModifierKeys.None && e.Key is Key.Add or Key.Subtract or Key.OemPlus or Key.OemMinus)
        {
            ChangeBrush(e.Key is Key.Add or Key.OemPlus ? 1 : -1);
            return true;
        }
        if (e.Key == Key.Q && modifiers == ModifierKeys.None)
        {
            if (_cursorItem is not null || _copied is not null) Take(null); // Q empties a module or copied settings from the cursor
            else Pipette();
            return true;
        }
        return false;
    }

    private bool Undo()
    {
        if (DraftOpen) return true; // undo waits until "Set up new blueprint" closes (blueprint-tool §4.1)
        CommitSetupText(); // a toolbar click raises no LostFocus (blueprint-setup §2)
        if (SettingsOpen && _plannerView is { } planner) // a planner's window: its own undo
        {
            if (planner.History.Undo() is { } done) Message("Undone: " + done.Description);
            return true;
        }
        if (_history?.Undo() is { } edit) Message("Undone: " + edit.Description);
        return _history is not null;
    }

    private bool Redo()
    {
        if (DraftOpen) return true;
        CommitSetupText();
        if (SettingsOpen && _plannerView is { } planner)
        {
            if (planner.History.Redo() is { } done) Message("Redone: " + done.Description);
            return true;
        }
        if (_history?.Redo() is { } edit) Message("Redone: " + edit.Description);
        return _history is not null;
    }

    /// <summary>R turns the building in hand, or else the one under the cursor; Shift+R the other way.</summary>
    private void Rotate(bool back)
    {
        if (_prototypes is null || _handTile is not null) return;
        if (_print is not null)
        {
            RotatePrint(back);
            return;
        }
        if (RailPlanning)
        {
            TurnRailEnd(back);
            return;
        }
        if (RailInHand)
        {
            TurnRailHand(back);
            return;
        }
        if (VehicleInHand is not null)
        {
            TurnVehicleHand();
            return;
        }
        if (_hand is not null)
        {
            if (_prototypes.Find(_hand) is { } held)
            {
                if (TakesTrackFacing(held)) return; // R does nothing with a signal or stop in hand: the track sets its facing (C8 items 5, 8)
                _handDirection = held.Type == "rail-ramp"
                    ? (_handDirection / 4 * 4 + (back ? 12 : 4)) % 16 // a ramp turns through 0, 4, 8 and 12 (D4)
                    : Turn(_handDirection, held.Directions, back);
            }
            UpdateGhost();
            return;
        }
        if (_history is null || _mouseWorld is not { } world || Canvas.Scene is not { } scene) return;
        int index = scene.ItemAt(world);
        if (index < 0 || index >= _history.Blueprint.Entities.Count) return;
        var entity = _history.Blueprint.Entities[index];
        if (_prototypes.Find(entity.Name) is not { } info) return;
        if (info.Train is not null)
        {
            if (entity.Orientation is { } orientation) TurnPlacedVehicle(entity, orientation);
            return;
        }
        if (info.Car is not null) return; // a placed car, tank or spidertron doesn't turn
        // As the game turns a placed building: some not at all, a long one only end for end.
        int to;
        switch (info.PlacedTurn)
        {
            case PlacedTurn.None:
                if (info.Directions > 0) Message($"{entity.Name} can't turn once placed (nor in the game): pick it up and place it turned.");
                return;
            case PlacedTurn.NeedsRecipe when entity.Json["recipe"] is null:
                Message($"{entity.Name} turns once placed only with a fluid recipe, as in the game.");
                return;
            case PlacedTurn.Flip when info.Underground is { } underground:
            {
                // As the game does: the pair turns end for end together, entrance and exit trading places.
                var pair = PartnerOf(entity, underground) is { } partner ? new[] { entity, partner } : [entity];
                _history.Apply(new ChangeEntities($"Turned {entity.Name}", pair, e =>
                {
                    e.Direction = (e.Direction + 8) % 16;
                    e.Json["type"] = Scene.IsExit(e) ? "input" : "output";
                }));
                return;
            }
            case PlacedTurn.Flip:
                to = (entity.Direction + 8) % 16;
                break;
            default:
                to = Turn(entity.Direction, info.Directions, back);
                break;
        }
        if (to == entity.Direction) return;
        _history.Apply(new ChangeEntities($"Turned {entity.Name}", [entity], e => e.Direction = to));
    }

    /// <summary>
    /// Q: takes a building like the one under the cursor, at its quality (the palette's quality row
    /// follows); with something in hand, empties the hand.
    /// </summary>
    private void Pipette()
    {
        if (HandFull || _tool != Tool.None)
        {
            Take(null);
            return;
        }
        if (_history is null || _mouseWorld is not { } world || Canvas.Scene is not { } scene) return;
        int index = scene.ItemAt(world);
        if (index < 0 || index >= _history.Blueprint.Entities.Count)
        {
            // Over a tile (foundation, concrete, ...): its brush, as the game's pipette takes the tile.
            var cell = ((int)Math.Floor(world.X), (int)Math.Floor(world.Y));
            if (_tileNames.TryGetValue(cell, out var tileName))
            {
                var placement = _prototypes?.Palette.SelectMany(g => g.Rows).SelectMany(r => r)
                    .FirstOrDefault(item => item.Tile?.Tile == tileName)?.Tile;
                if (placement is not null) TakeTile(placement);
                else Message($"{tileName} can't be laid from the palette.");
            }
            return;
        }
        var entity = _history.Blueprint.Entities[index];
        // Track of either layer gives the rail planner, as its item is the rail (an elevated piece has no item of its own).
        if (RailPieceOf(entity) is { } piece && piece.Shape != RailShape.Ramp)
        {
            Take(StraightRail, piece.Direction);
            return;
        }
        if (_prototypes?.Find(entity.Name) is not { Placeable: true })
        {
            Message($"{entity.Name} can't be built from the palette.");
            return;
        }
        Take(entity.Name, entity.Direction, entity.Mirror, entity.Quality); // at its quality (m4-design §3)
        if (entity.Orientation is { } facing) _handFacing = facing; // a vehicle: facing as it does
        if (_prototypes?.Find(entity.Name)?.Car is { Spider: false }) _handDirection = (int)Math.Round((entity.Orientation ?? 0) * 4) % 4 * 4;
    }

    /// <summary>
    /// H flips the building in hand left to right, V top to bottom, or else the one under the cursor,
    /// as the game does (see <see cref="Flipping.Flip"/>). Placed, a building flips only as far as it
    /// can turn where it stands; an underground's pair flips with it, entrance and exit trading places.
    /// </summary>
    private void Flip(bool horizontal)
    {
        if (_prototypes is null || _handTile is not null) return;
        if (_print is not null)
        {
            FlipPrint(horizontal);
            return;
        }
        if (VehicleInHand is not null)
        {
            FlipVehicleHand(horizontal);
            return;
        }
        if (CarInHand is not null) return; // from its item a car or tank flips not at all, as in the game (docs/vehicles.md §3)
        if (_hand is not null)
        {
            if (_prototypes.Find(_hand) is not { } held) return;
            // In hand nothing has a recipe yet, and nothing stops it turning, so it flips as one with a recipe.
            (_handDirection, _handMirror) = Flipping.Flip(held, _handDirection, _handMirror, hasRecipe: true, horizontal);
            if (held.Mirrors) Message(_handMirror ? $"{_hand} mirrored." : $"{_hand} not mirrored.");
            UpdateGhost();
            return;
        }
        if (_history is null || _mouseWorld is not { } world || Canvas.Scene is not { } scene) return;
        int index = scene.ItemAt(world);
        if (index < 0 || index >= _history.Blueprint.Entities.Count) return;
        var entity = _history.Blueprint.Entities[index];
        if (_prototypes.Find(entity.Name) is not { } info || info.Train is not null || info.Car is not null) return; // a placed vehicle doesn't flip
        bool hasRecipe = entity.Json["recipe"] is not null;
        var (to, mirror) = Flipping.Flip(info, entity.Direction, entity.Mirror, hasRecipe, horizontal);
        if (to == entity.Direction && mirror == entity.Mirror)
        {
            if (info.PlacedTurn == PlacedTurn.NeedsRecipe && !hasRecipe && (info.Directions > 0 || info.Mirrors))
                Message($"{entity.Name} flips once placed only with a fluid recipe, as in the game.");
            return;
        }
        if (info.PlacedTurn == PlacedTurn.None && to != entity.Direction)
        {
            Message($"{entity.Name} can't flip that way once placed (nor in the game): pick it up and place it flipped.");
            return;
        }
        if (info.Underground is { } underground && to != entity.Direction)
        {
            var pair = PartnerOf(entity, underground) is { } partner ? new[] { entity, partner } : [entity];
            _history.Apply(new ChangeEntities($"Flipped {entity.Name}", pair, e =>
            {
                e.Direction = (e.Direction + 8) % 16;
                e.Json["type"] = Scene.IsExit(e) ? "input" : "output";
            }));
            return;
        }
        _history.Apply(new ChangeEntities($"Flipped {entity.Name}", [entity], e =>
        {
            e.Direction = to;
            e.Mirror = mirror;
        }));
    }
}
