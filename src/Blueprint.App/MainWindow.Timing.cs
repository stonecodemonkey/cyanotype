using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Blueprint.Library;
using Blueprint.Render;

namespace Blueprint.App;

/// <summary>
/// Dev (<c>--time-edits FILE</c>, m5-plan D8 step 5b): times the work an edit does on the UI thread on the blueprint
/// opened (the edit, the scene laid out again, the view drawn), each several times, and writes the report to FILE.
/// "First" is the first of the times: code not used before in the run is compiled then. The first-use section comes
/// before anything else, so its firsts are what a user meets after a fresh start; <c>--first-use</c> stops after it.
/// With <c>--library DIR</c> it times the library's search and switching blueprints too. The edits are never saved:
/// the blueprint they are made on is opened from outside the library.
/// </summary>
public partial class MainWindow
{
    private const int TimingRepeats = 7;

    private async Task TimeEditsAsync(string report)
    {
        var lines = new List<string>();
        if (_history is null || Canvas.Scene is not { } first || _options.BlueprintFile is not { } file)
        {
            File.WriteAllText(report, "No blueprint open.");
            Close();
            return;
        }
        if (_options.LibraryFolder is { } library) await SetLibraryFolderAsync(library, null);
        await Task.Delay(2500); // sprites load in the background
        var bounds = first.Bounds;
        Canvas.CenterOn(new Point(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2), 16);
        lines.Add($"{Path.GetFileName(file)}: {_history.Blueprint.Entities.Count:N0} entities, view {Canvas.ActualWidth:F0} x {Canvas.ActualHeight:F0}");

        void Time(string what, Action setUp, Action act, Action? after = null)
        {
            var ms = new List<double>();
            double collecting = 0; // the garbage collector's pauses within the first
            for (int k = 0; k < TimingRepeats; k++)
            {
                setUp();
                var paused = GC.GetTotalPauseDuration();
                var watch = Stopwatch.StartNew();
                act();
                ms.Add(watch.Elapsed.TotalMilliseconds);
                if (k == 0) collecting = (GC.GetTotalPauseDuration() - paused).TotalMilliseconds;
                after?.Invoke();
            }
            Report(what, ms, collecting);
        }
        void Report(string what, List<double> ms, double collecting = 0)
        {
            double firstTime = ms[0];
            ms.Sort();
            lines.Add($"{what,-34} first {firstTime,7:F1} ms   median {ms[ms.Count / 2],7:F1} ms   max {ms[^1],7:F1} ms"
                      + (collecting >= 0.05 ? $"   (garbage collection in the first {collecting:F1} ms)" : ""));
        }
        // What the action left for WPF to do (styles, layout, the drawing handed over), done now and so timed with it.
        void Settle() => Dispatcher.Invoke(() => { }, DispatcherPriority.Loaded);
        void Draw()
        {
            var target = new RenderTargetBitmap((int)Canvas.ActualWidth, (int)Canvas.ActualHeight, 96, 96, PixelFormats.Pbgra32);
            target.Render(Canvas);
        }

        string text = File.ReadAllText(file);
        double right = bounds.Right + 4, middle = Math.Floor(bounds.Y + bounds.Height / 2) + 0.5;
        await TimeFirstUseAsync();
        if (_options.FirstUse)
        {
            File.WriteAllLines(report, lines);
            Close();
            return;
        }

        async Task TimeFirstUseAsync()
        {
            lines.Add("First use:");
            // A belt on open ground, or on a platform's first free foundation; the first try that places is the one timed.
            var spots = _history.Blueprint.Tiles.Select(t => new Point(t.X + 0.5, t.Y + 0.5)).Where(p => Canvas.Scene!.ItemAt(p) < 0)
                .Prepend(new Point(Math.Floor(right) + 0.5, middle)).Skip(_history.Blueprint.Tiles.Any() ? 1 : 0).Take(50).ToList();
            Take("transport-belt");
            Settle();
            int refused = 0;
            foreach (var p in spots)
            {
                int before = _history.Blueprint.Entities.Count;
                _mouseWorld = p;
                var watch = Stopwatch.StartNew();
                Place(p, first: true);
                Settle();
                double placed = watch.Elapsed.TotalMilliseconds;
                if (_history.Blueprint.Entities.Count == before)
                {
                    refused++;
                    continue;
                }
                var belt = new List<double> { placed };
                for (int k = 1; k < TimingRepeats; k++)
                {
                    Undo();
                    Settle();
                    watch.Restart();
                    Place(p, first: true);
                    Settle();
                    belt.Add(watch.Elapsed.TotalMilliseconds);
                }
                Undo();
                Report("belt placed", belt);
                break;
            }
            if (refused > 0) lines.Add($"   ({refused} spots refused a belt before it, so its first is warmed a little)");
            Take(null);
            Settle();

            var box = new Rect(bounds.X, bounds.Y, bounds.Width / 2, bounds.Height / 2);
            Time("copy of a quarter (box)", () => { SetTool(Tool.Copy); Settle(); }, () => { SelectionDone(box); Settle(); });
            Take(null);

            SetPaletteOpen(false);
            Settle();
            Time("palette opened", () => { }, () => { SetPaletteOpen(true); Settle(); }, () => { SetPaletteOpen(false); Settle(); });

            string[][] kinds =
            [
                ["assembling-machine-1", "assembling-machine-2", "assembling-machine-3", "crusher", "chemical-plant", "foundry", "electromagnetic-plant"],
                ["inserter", "fast-inserter", "bulk-inserter", "stack-inserter"],
            ];
            foreach (string[] names in kinds)
                if (_history.Blueprint.Entities.FirstOrDefault(e => names.Contains(e.Name)) is { } building)
                    Time($"window of {building.Name}", () => { }, () => { OpenSettings(building); Settle(); }, () => { CloseSettings(); Settle(); });

            if (_options.LibraryFolder is null) return;
            Time("library searched", () => { OpenLibrarySearch(); Settle(); }, () => { LibrarySearchBox.Text = "belt"; Settle(); },
                () => { CloseLibrarySearch(); Settle(); });

            var files = AllNodes.Where(n => n is { Kind: ItemKind.Blueprint, IsVirtual: false, IsSaveRow: false } && File.Exists(n.Path))
                .OrderByDescending(n => new FileInfo(n.Path).Length).Take(2).ToList();
            if (files.Count == 2)
            {
                var ms = new List<double>();
                for (int k = 0; k < TimingRepeats; k++)
                {
                    if (k > 0) await ShowNodeAsync(files[1]);
                    Settle();
                    var watch = Stopwatch.StartNew();
                    await ShowNodeAsync(files[0]);
                    Settle();
                    ms.Add(watch.Elapsed.TotalMilliseconds);
                }
                Report($"blueprint switched ({_history!.Blueprint.Entities.Count:N0})", ms);
            }
            // Back to the blueprint from outside the library, before any more edits: those of a library file would be saved.
            Open(text, Path.GetFileName(file));
            Canvas.CenterOn(new Point(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2), 16);
        }

        var spot = new Point(Math.Floor(right) + 0.5, middle);
        // a spot a belt can go, with room for a drag of one more (on a platform, on its foundation)
        Take("transport-belt");
        foreach (var t in _history.Blueprint.Tiles)
        {
            var p = new Point(t.X + 0.5, t.Y + 0.5);
            if (Canvas.Scene!.ItemAt(p) >= 0 || Canvas.Scene.ItemAt(new Point(p.X, p.Y + 1)) >= 0) continue;
            int before = _history.Blueprint.Entities.Count;
            _mouseWorld = p;
            Place(p, first: true);
            if (_history.Blueprint.Entities.Count == before) continue;
            Undo();
            spot = p;
            break;
        }
        Take(null);
        lines.Add($"belt spot {spot}");

        Time("scene laid out (Scene.Build)", () => { }, () => Scene.Build(_history.Blueprint, _prototypes, Canvas.Scene?.Tiles, _surface?.Platform));
        {
            var stages = new Dictionary<string, List<double>>();
            var clock = new Stopwatch();
            Scene.Mark = stage => { (stages.TryGetValue(stage, out var l) ? l : stages[stage] = []).Add(clock.Elapsed.TotalMilliseconds); clock.Restart(); };
            for (int k = 0; k < TimingRepeats; k++)
            {
                clock.Restart();
                var built = Scene.Build(_history.Blueprint, _prototypes, Canvas.Scene?.Tiles, _surface?.Platform);
                Scene.Mark("constructor (index)");
            }
            Scene.Mark = null;
            foreach (var (stage, ms) in stages) { ms.Sort(); lines.Add($"   {stage,-31} median {ms[ms.Count / 2],7:F1} ms"); }
        }
        {
            // what an edit does after the scene: Rebuild's other steps and OnEdited's
            var ms = new List<double>();
            var parts = new Dictionary<string, List<double>>();
            void Part(string name, Action a) { var w = Stopwatch.StartNew(); a(); (parts.TryGetValue(name, out var l) ? l : parts[name] = []).Add(w.Elapsed.TotalMilliseconds); }
            for (int k = 0; k < TimingRepeats; k++)
            {
                Scene? scene = null;
                Part("Scene.Build", () => scene = Scene.Build(_history.Blueprint, _prototypes, Canvas.Scene?.Tiles, _surface?.Platform));
                Part("ShowScene", () => ShowScene(scene, _history.Blueprint)); // the overextended pipelines with it, and what of it is theirs:
                Part("  buildings' reach (again)", () => Blueprint.GameData.PipeNetworks.Overextended(_history.Blueprint.Entities, _prototypes!, () => Blueprint.GameData.PipeNetworks.None));
                Part("  networks measured (again)", () => Blueprint.GameData.PipeNetworks.Overextended(_history.Blueprint.Entities, _prototypes!, () => scene!.Networks));
                Part("ShowCounts", () => ShowCounts(_history.Blueprint, scene!));
                Part("  ReadTileMasks (uncached)", () => ReadTileMasks(_history.Blueprint));
                Part("  LooseFoundation (uncached)", () => LooseFoundation(_history.Blueprint));
                Part("  CheckSurface x all (uncached)", () => { foreach (var e in _history.Blueprint.Entities) if (_prototypes!.Find(e.Name) is { } info) CheckSurface(info, e); });
                Part("UpdateGhost", UpdateGhost);
                Part("UpdateUndoButtons", UpdateUndoButtons);
                Part("RefreshSettings", RefreshSettings);
                Part("view drawn", Draw);
            }
            foreach (var (name, l) in parts) { l.Sort(); lines.Add($"   edit: {name,-25} median {l[l.Count / 2],7:F1} ms"); }
        }
        Time("view drawn, zoom 16", () => { }, Draw);
        Time("view drawn, zoom 4 (icons)", () => Canvas.CenterOn(new Point(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2), 4), Draw,
            () => Canvas.CenterOn(new Point(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2), 16));
        {
            // The pipe networks (docs/pipe-network.md section 5): all of them worked out, then the largest shown.
            Scene Fresh() => Scene.Build(_history.Blueprint, _prototypes, Canvas.Scene?.Tiles, _surface?.Platform);
            Scene laid = Fresh();
            Time("pipe networks worked out", () => laid = Fresh(), () => _ = laid.Networks);
            if (laid.Networks.All.MaxBy(n => n.Connections.Count) is { } largest)
            {
                NetworkPicture? picture = null;
                Time($"largest network's picture ({largest.Buildings.Count})", () => { }, () => picture = NetworkPicture.Of([largest], -1, laid, _history.Blueprint.Entities, _prototypes!));
                Canvas.Network = picture;
                Redraw(); // its sprites are cut the first time
                await Task.Delay(1000);
                // Render alone shows the last drawing made: laid out again, the canvas draws anew.
                void Redraw() { Canvas.InvalidateVisual(); Canvas.UpdateLayout(); Draw(); }
                var middleOf = largest.Connections[largest.Connections.Count / 2];
                foreach (int zoom in new[] { 16, 4 })
                {
                    Canvas.CenterOn(new Point(middleOf.X, middleOf.Y), zoom);
                    Canvas.Network = null;
                    Time($"view drawn, zoom {zoom}, no network", () => { }, Redraw);
                    Canvas.Network = picture;
                    Time($"view drawn, zoom {zoom}, largest shown", () => { }, Redraw);
                }
                Canvas.Network = null;
                if (Canvas.Overextended is { Count: > 0 } over)
                    foreach (int zoom in new[] { 48, 16, 4 })
                    {
                        Canvas.CenterOn(new Point(middleOf.X, middleOf.Y), zoom);
                        Canvas.Overextended = [];
                        Time($"view drawn, zoom {zoom}, overextended off", () => { }, Redraw);
                        Canvas.Overextended = over;
                        Time($"view drawn, zoom {zoom}, overextended on", () => { }, Redraw);
                    }
                Canvas.CenterOn(new Point(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2), 16);
            }
        }
        Time("ghost of a belt in hand", () => { Take("transport-belt"); _mouseWorld = spot; }, UpdateGhost);
        Time("belt placed (click)", () => { Take("transport-belt"); _mouseWorld = spot; }, () => Place(spot, first: true), () => Undo());
        Time("undo of a placed belt", () => { Take("transport-belt"); Place(spot, first: true); }, () => Undo());
        Time("belt drag, one tile more", () => { Take("transport-belt"); Place(spot, first: true); },
            () => Place(new Point(spot.X, spot.Y + 1), first: false), () => { Undo(); });
        var victim = _history.Blueprint.Entities[_history.Blueprint.Entities.Count / 2];
        Time("one building deleted", () => { }, () => _history.Apply(new Blueprint.Format.RemoveEntities([victim])), () => Undo());
        Take(null);
        var quarter = new Rect(bounds.X, bounds.Y, bounds.Width / 2, bounds.Height / 2);
        Time("copy of a quarter (box)", () => SetTool(Tool.Copy), () => SelectionDone(quarter));
        var pasteAt = new Point(Math.Floor(right + quarter.Width / 2) + 0.5, Math.Floor(bounds.Y + quarter.Height / 2) + 0.5);
        Time("paste of that quarter", () => { SetTool(Tool.Copy); SelectionDone(quarter); _mouseWorld = pasteAt; UpdateGhost(); },
            () => PlacePrintAt(pasteAt, first: true), () => Undo());
        Time("ghost of the quarter in hand", () => { SetTool(Tool.Copy); SelectionDone(quarter); _mouseWorld = pasteAt; }, UpdateGhost);
        Take(null);
        Time("blueprint opened (decode + scene)", () => { }, () => Open(text, Path.GetFileName(file)));

        File.WriteAllLines(report, lines);
        await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ContextIdle);
        Close();
    }
}
