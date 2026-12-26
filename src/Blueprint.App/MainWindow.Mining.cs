using System.Diagnostics;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Threading;
using Blueprint.Format;

namespace Blueprint.App;

/// <summary>
/// Deleting as the game mines by hand: hold the right button over a building and it goes after
/// its own mining time (the prototype's <c>mining_time</c> over the character's mining speed).
/// Keep holding and sweep, and each building the cursor rests on goes in turn; one of the same
/// kind as the last one mined in the sweep goes much faster, as in the game. Tiles stay:
/// right-click never takes them (the deconstruction tool will).
/// </summary>
public partial class MainWindow
{
    /// <summary>For a building the game data doesn't know (its mod is gone): as long as most take.</summary>
    private static readonly TimeSpan UnknownMiningTime = TimeSpan.FromSeconds(0.2);

    /// <summary>
    /// In one sweep, a building of the same kind as the last one mined takes this share of its time
    /// (belt after belt); anything else starts at its full time. Judged by eye against the game.
    /// </summary>
    private const double SameKindShare = 0.25;

    private DispatcherTimer? _miningTimer;
    private readonly Stopwatch _miningClock = new();
    private JsonObject? _miningTarget;     // the building being mined, by its JSON (indexes shift as others go)
    private TimeSpan _miningNeeds;          // how long it takes
    private JsonObject? _cantMineSaid;     // the last building we said can't be mined, so it is said once
    private string? _lastMined;             // the name of the last building mined while the button stays held

    private void HookMining()
    {
        Canvas.MiningButton += held =>
        {
            if (held && SettingsOpen) return; // clicks on the canvas do nothing while a building's window is open
            if (held && DraftOpen) return; // "Set up new blueprint": the main canvas is locked (blueprint-tool §4.1)
            if (held) StartMining();
            else StopMining();
        };
    }

    private void StartMining()
    {
        if (_history is null) return;
        _miningTimer ??= new DispatcherTimer(TimeSpan.FromMilliseconds(15), DispatcherPriority.Render, (_, _) => MineTick(), Dispatcher);
        _miningTarget = null;
        _cantMineSaid = null;
        _lastMined = null;
        CommitSetupText();
        _history.BeginGroup(); // one hold of the button is one step of undo, however many it sweeps up
        _miningTimer.Start();
        MineTick();
        UpdateCursorBoxes();
    }

    private void StopMining()
    {
        _miningTimer?.Stop();
        _miningTarget = null;
        Canvas.Mining = null;
        EndGroup();
        UpdateCursorBoxes();
    }

    /// <summary>Each tick while held: the building under the cursor, how far along it is, and away with it when done.</summary>
    private void MineTick()
    {
        if (_history is null || Canvas.Scene is not { } scene || _mouseWorld is not { } world)
        {
            _miningTarget = null;
            Canvas.Mining = null;
            return;
        }
        int index = VehicleOnRail(scene.ItemAt(world)); // a rail with a vehicle on it: the vehicle goes first, as in the game
        if (index < 0 || index >= _history.Blueprint.Entities.Count)
        {
            _miningTarget = null;
            Canvas.Mining = null;
            return;
        }
        var entity = _history.Blueprint.Entities[index];
        ref readonly var item = ref scene.Items[index];
        var footprint = item.Select;
        if (!ReferenceEquals(entity.Json, _miningTarget))
        {
            // A new building under the cursor starts from nothing, as in the game.
            var info = _prototypes?.Find(entity.Name);
            TimeSpan? needs = info is null ? UnknownMiningTime : _prototypes!.MiningDuration(info);
            if (needs is null)
            {
                if (!ReferenceEquals(_cantMineSaid, entity.Json)) Message($"{entity.Name} can't be mined (nor in the game).");
                _cantMineSaid = entity.Json;
                _miningTarget = null;
                Canvas.Mining = null;
                return;
            }
            _miningTarget = entity.Json;
            _miningNeeds = entity.Name == _lastMined ? needs.Value * SameKindShare : needs.Value;
            _miningClock.Restart();
        }
        double progress = _miningNeeds <= TimeSpan.Zero ? 1 : _miningClock.Elapsed / _miningNeeds;
        if (progress < 1)
        {
            Canvas.Mining = (footprint, progress);
            return;
        }
        // Done: it goes, with its wires; the next tick starts on whatever is under the cursor then.
        _miningTarget = null;
        _lastMined = entity.Name;
        Canvas.Mining = null;
        var remove = new RemoveEntities([entity]);
        // A pole's neighbours are wired to each other as it goes, as in the game (worked out before it goes).
        _history.Apply(RewireForRemoved(entity) is { } rewire ? new CombinedEdit(remove.Description, remove, rewire) : remove);
    }
}
