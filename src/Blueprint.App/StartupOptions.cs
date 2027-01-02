namespace Blueprint.App;

/// <summary>
/// Command line:
///   Blueprint.App [blueprint.txt] [--install DIR] [--dump FILE]
///                 [--generate [N]] [--bench] [--bench-out FILE] [--exit] [--maximized] [--screenshot FILE.png] [--zoom PX_PER_TILE] [--center X,Y]
/// --dev shows the development commands (Generate 20k, Benchmark) on the menu bar.
/// --generate and --bench are for development: a random N-entity blueprint (default 20,000),
/// and a timed pan at several zooms. --exit closes the app once the benchmark is done.
/// --screenshot saves the canvas as a PNG once icons have loaded, then exits; --zoom sets its zoom
/// (WPF units a tile, at any zoom and not only its steps, centred on the blueprint, or on world tile X,Y with --center) instead of fitting the whole blueprint.
/// --import FILE --library DIR saves every blueprint string in FILE (separated by spaces or new
/// lines) into the library folder DIR, books as folders, reports what it made, and exits.
/// --open X,Y (with --screenshot) opens the window of the building at world tile X,Y and saves the whole app
/// view instead of the canvas; --panels opens its circuit and logistic panels too; --grid shows a vehicle's equipment grid.
/// --mod-building NAME (with --screenshot) opens the Mods folder's window of a building and saves the whole app view.
/// --hand NAME (with --screenshot) takes a building in hand; each --click X,Y clicks it at a world point, in order
/// (the blueprint is then also saved as JSON next to the PNG); --mouse X,Y leaves the cursor there, its ghost drawn;
/// --key G, R or ShiftR, between the clicks, presses that key with the hand (G the rail layer, R and Shift+R turning).
/// --turn turns the hand once (R) before the clicks.
/// --mouse X,Y without --hand (with --screenshot) leaves the cursor there with an empty hand; --key Copy copies the settings there.
/// </summary>
public sealed record StartupOptions
{
    public string? BlueprintFile { get; init; }
    public string? InstallPath { get; init; }
    public string? DumpPath { get; init; }
    public int? Generate { get; init; }
    public bool Bench { get; init; }
    public string? BenchOut { get; init; }
    public bool ExitAfterBench { get; init; }
    public bool Maximized { get; init; }
    public string? Screenshot { get; init; }
    public double? Zoom { get; init; }
    public System.Windows.Point? Center { get; init; }
    public string? Import { get; init; }
    public string? LibraryFolder { get; init; }
    public System.Windows.Point? Open { get; init; }
    public bool Panels { get; init; }
    /// <summary>With <see cref="Open"/> on a vehicle: shows its equipment grid (vehicles.md §9).</summary>
    public bool Grid { get; init; }
    /// <summary>Opens a planner string file's window before the screenshot (docs/upgrade-modules.md §8 step 3).</summary>
    public string? Planner { get; init; }
    /// <summary>"cyanotype" or "dark" for this run only, never saved (docs/theme.md §8): screenshots of each theme, and a way back.</summary>
    public string? Theme { get; init; }
    /// <summary>"cyanotype" or "dark": switched to after start, as View ▸ Theme does, before a screenshot; never saved.</summary>
    public string? SwitchTheme { get; init; }
    /// <summary>With --hand: a drag through these points (the first a click), as the mouse would make it.</summary>
    public IReadOnlyList<System.Windows.Point> Drag { get; init; } = [];
    /// <summary>Hide the library before a screenshot (docs/library-panel.md); never saved.</summary>
    public bool HideLibrary { get; init; }

    /// <summary>Dev: with --screenshot, save the whole window (library, toolbar and canvas), not only the canvas, and stay open 8 s after saving for a screen capture.</summary>
    public bool Window { get; init; }

    /// <summary>Dev: open the library with this item selected (a full path in it) in place of the last selection.</summary>
    public string? Select { get; init; }

    /// <summary>Dev: open the palette before a screenshot (it is remembered, as E would).</summary>
    public bool Palette { get; init; }
    /// <summary>Close the blueprint before a screenshot (docs/library-panel.md).</summary>
    public bool CloseBlueprint { get; init; }
    /// <summary>With <see cref="Planner"/>: opens a pair's picker, "from:INDEX" or "to:INDEX"; ":N" after it also opens
    /// the picker of the settings box's Nth slot (0 the Entity filter; slots from 0).</summary>
    public string? PlannerPick { get; init; }
    /// <summary>A blueprint tool box "X1,Y1,X2,Y2" before the screenshot: "Set up new blueprint" (docs/blueprint-tool.md);
    /// with <see cref="ToolFilters"/>, the filters ticked or cleared first, then <see cref="ToolCreate"/> takes it in hand.</summary>
    public string? ToolBox { get; init; }
    /// <summary>With <see cref="ToolBox"/>: "trains,vehicles,-modules" ticks or (with -) clears filters by name.</summary>
    public string? ToolFilters { get; init; }
    /// <summary>With <see cref="ToolBox"/>: presses Create blueprint and writes the string beside the shot.</summary>
    public bool ToolCreate { get; init; }
    /// <summary>Opens the Parametrise window before the screenshot (blueprint-parameters §5).</summary>
    public bool Parametrise { get; init; }
    /// <summary>Pastes a blueprint string file as Ctrl+V does before the screenshot (blueprint-parameters §6).</summary>
    public string? Paste { get; init; }
    /// <summary>With <see cref="Paste"/>: the first slot's value, TYPE:NAME or TYPE:NAME:QUALITY.</summary>
    public string? Pick { get; init; }
    public string? ModBuilding { get; init; }
    /// <summary>Dev: shows the Generate and Bench buttons and the frame timings in the status bar.</summary>
    public bool Dev { get; init; }
    public string? Hand { get; init; }

    /// <summary>With <see cref="Open"/>: a module in hand, as NAME[:QUALITY], Ctrl+clicked on the building there before its window opens.</summary>
    public string? Module { get; init; }
    public IReadOnlyList<System.Windows.Point> Clicks { get; init; } = [];

    /// <summary>The clicks (a point) and keys (G, R, ShiftR: <c>--key</c>) in the order given, the cursor staying at the last click.</summary>
    public IReadOnlyList<object> Steps { get; init; } = [];
    public System.Windows.Point? Mouse { get; init; }
    public bool Turn { get; init; }

    /// <summary>Dev: alt mode on for this run only (not remembered), for --screenshot.</summary>
    public bool? Alt { get; init; }

    /// <summary>Dev: with --hand and --mouse, moves the cursor this many tiles east a tile at a time, timing each ghost (written beside the PNG).</summary>
    public int GhostBench { get; init; }

    /// <summary>Dev: the zoom, in pixels a tile, from which buildings are drawn in detail (--detail), to time others.</summary>
    public double? Detail { get; init; }

    /// <summary>Dev: with --ghost-bench, the cursor stays on its tile instead (--ghost-still), to time one building's hover.</summary>
    public bool GhostStill { get; init; }

    /// <summary>Dev: times edits on the blueprint opened and writes the report to this file (m5-plan D8 step 5b).</summary>
    public string? TimeEdits { get; init; }

    /// <summary>Dev: a normal start, writing when each of its steps ends to this file, then closing (<see cref="Dev.StartClock"/>).</summary>
    public string? TimeStart { get; init; }

    /// <summary>Dev: pans across the blueprint opened as a held arrow key does, at --zoom (default 32), and writes the frames' times to this file.</summary>
    public string? TimePan { get; init; }

    /// <summary>Dev: scrolls across the blueprint opened and writes what changes its look from step to step (<see cref="Dev.FlickerTest"/>).</summary>
    public string? Flicker { get; init; }

    /// <summary>Dev: with <see cref="TimeEdits"/>, stop after the first-use timings (what a fresh start makes slow).</summary>
    public bool FirstUse { get; init; }

    private static System.Windows.Point? Point(string? text) =>
        text?.Split(',') is [var x, var y] && double.TryParse(x, System.Globalization.CultureInfo.InvariantCulture, out double px)
            && double.TryParse(y, System.Globalization.CultureInfo.InvariantCulture, out double py) ? new System.Windows.Point(px, py) : null;

    public static StartupOptions Parse(string[] args)
    {
        var o = new StartupOptions();
        for (int i = 0; i < args.Length; i++)
        {
            string? Next() => i + 1 < args.Length ? args[++i] : null;
            switch (args[i])
            {
                case "--install": o = o with { InstallPath = Next() }; break;
                case "--dump": o = o with { DumpPath = Next() }; break;
                case "--bench": o = o with { Bench = true }; break;
                case "--bench-out": o = o with { BenchOut = Next() }; break;
                case "--exit": o = o with { ExitAfterBench = true }; break;
                case "--maximized": o = o with { Maximized = true }; break;
                case "--screenshot": o = o with { Screenshot = Next() }; break;
                case "--import": o = o with { Import = Next() }; break;
                case "--open": o = o with { Open = Point(Next()) }; break;
                case "--panels": o = o with { Panels = true }; break;
                case "--grid": o = o with { Grid = true }; break;
                case "--planner": o = o with { Planner = Next() }; break;
                case "--theme": o = o with { Theme = Next() }; break;
                case "--switch-theme": o = o with { SwitchTheme = Next() }; break;
                case "--drag": o = o with { Drag = (Next() ?? "").Split(';').Select(Point).OfType<System.Windows.Point>().ToList() }; break;
                case "--hide-library": o = o with { HideLibrary = true }; break;
                case "--window": o = o with { Window = true }; break;
                case "--select": o = o with { Select = Next() }; break;
                case "--palette": o = o with { Palette = true }; break;
                case "--close-blueprint": o = o with { CloseBlueprint = true }; break;
                case "--tool-box": o = o with { ToolBox = Next() }; break;
                case "--tool-filters": o = o with { ToolFilters = Next() }; break;
                case "--tool-create": o = o with { ToolCreate = true }; break;
                case "--planner-pick": o = o with { PlannerPick = Next() }; break;
                case "--parametrise": o = o with { Parametrise = true }; break;
                case "--paste": o = o with { Paste = Next() }; break;
                case "--pick": o = o with { Pick = Next() }; break;
                case "--mod-building": o = o with { ModBuilding = Next() }; break;
                case "--dev": o = o with { Dev = true }; break;
                case "--module": o = o with { Module = Next() }; break;
                case "--hand": o = o with { Hand = Next() }; break;
                case "--click": if (Point(Next()) is { } click) o = o with { Clicks = [.. o.Clicks, click], Steps = [.. o.Steps, click] }; break;
                case "--key": if (Next() is { } key) o = o with { Steps = [.. o.Steps, key] }; break;
                case "--mouse": o = o with { Mouse = Point(Next()) }; break;
                case "--turn": o = o with { Turn = true }; break;
                case "--alt": o = o with { Alt = true }; break;
                case "--no-alt": o = o with { Alt = false }; break;
                case "--time-edits": o = o with { TimeEdits = Next() }; break;
                case "--time-start": o = o with { TimeStart = Next() }; break;
                case "--flicker": o = o with { Flicker = Next() }; break;
                case "--time-pan": o = o with { TimePan = Next() }; break;
                case "--first-use": o = o with { FirstUse = true }; break;
                case "--ghost-bench": o = o with { GhostBench = int.TryParse(Next(), out int steps) ? steps : 0 }; break;
                case "--detail": o = o with { Detail = double.TryParse(Next(), System.Globalization.CultureInfo.InvariantCulture, out double least) ? least : null }; break;
                case "--ghost-still": o = o with { GhostStill = true }; break;
                case "--library": o = o with { LibraryFolder = Next() }; break;
                case "--center":
                    var xy = Next()?.Split(',');
                    if (xy is [var cx, var cy] && double.TryParse(cx, System.Globalization.CultureInfo.InvariantCulture, out double px)
                        && double.TryParse(cy, System.Globalization.CultureInfo.InvariantCulture, out double py))
                        o = o with { Center = new System.Windows.Point(px, py) };
                    break;
                case "--zoom": o = o with { Zoom = double.TryParse(Next(), System.Globalization.CultureInfo.InvariantCulture, out double z) ? z : null }; break;
                case "--generate":
                    int count = 20000;
                    if (i + 1 < args.Length && int.TryParse(args[i + 1], out int n))
                    {
                        count = n;
                        i++;
                    }
                    o = o with { Generate = count };
                    break;
                default:
                    if (!args[i].StartsWith("--", StringComparison.Ordinal)) o = o with { BlueprintFile = args[i] };
                    break;
            }
        }
        return o;
    }
}
