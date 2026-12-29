using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Blueprint.Format;
using Blueprint.GameData;
using Blueprint.Render;

namespace Blueprint.App;

/// <summary>
/// Copy and paste of settings, as the game's (docs/m4-design-step6.md §2): Shift+right click on a building, with an
/// empty hand, copies its settings, and the cursor shows what from until Q or Esc; Shift+left click pastes them onto a
/// building, and a Shift+left drag onto each building it passes over, once. A click or a drag is one step of undo.
/// What pastes onto what is <see cref="SettingsPaste"/>'s; a building that takes nothing flashes red.
/// </summary>
public partial class MainWindow
{
    private JsonObject? _copied;               // the settings copied, as the source stood when copied
    private (ScheduleKind Kind, JsonObject? Schedule)? _copiedSchedule; // a locomotive's or hub's schedule, copied with it (m5-schedules §9.3)
    private HashSet<JsonObject>? _pastedOn;    // the buildings a Shift drag has pasted onto
    private (Rect Box, DateTime Until)? _refused; // a building that took nothing: its box flashes red
    private DispatcherTimer? _refusedTimer;

    private void HookSettingsPaste()
    {
        Canvas.ShiftRightPress = CopySettingsAt;
        Canvas.ShiftLeftPress = StartPasting;
        Canvas.ShiftDragged += PasteSettingsAt;
        Canvas.ShiftDragEnded += EndGroup;
    }

    /// <summary>Shift+right: copies the settings of the building under the cursor, with an empty hand; false lets it mine.</summary>
    private bool CopySettingsAt(Point world)
    {
        if (SettingsOpen || HandFull || _tool != Tool.None || _history is null || Canvas.Scene is not { } scene) return false;
        int index = scene.ItemAt(world);
        if (index < 0 || index >= _history.Blueprint.Entities.Count) return false;
        var entity = _history.Blueprint.Entities[index];
        if (_prototypes?.Find(entity.Name) is null) return false;
        Take(null);
        SetCursorItem(null);
        _copied = (JsonObject)entity.Json.DeepClone();
        _copiedSchedule = ScheduleNumbers(entity) is { } owner
            ? (owner.Kind, new ScheduleDraft(_history.Blueprint.Json, owner.Numbers).Schedule?.DeepClone() as JsonObject)
            : null;
        ShowCopied(entity.Name);
        UpdateCursorBoxes(); // a beacon's area goes: there is something on the cursor now
        Message($"Copied {Pretty(entity.Name)}'s settings: Shift+click a building to paste them, or Shift+drag across several. Q or Esc puts them away.");
        return true;
    }

    /// <summary>Puts the copied settings away (Q, Esc, or anything else taken in hand).</summary>
    private void DropCopied()
    {
        if (_copied is null) return;
        _copied = null;
        _copiedSchedule = null;
        if (_cursorItem is null)
        {
            CursorItem.Source = null;
            CursorItem.Visibility = Visibility.Collapsed;
        }
        UpdateCursorBoxes();
    }

    /// <summary>The source's picture by the cursor, as the game shows what it copied.</summary>
    private void ShowCopied(string name)
    {
        CursorItem.Source = null;
        CursorItem.Visibility = Visibility.Collapsed;
        var icon = _prototypes?.SignalIcon("entity", name) ?? _prototypes?.SignalIcon("item", name);
        if (icon is not null && Canvas.Icons is { } icons)
        {
            CursorItem.Source = icons.Get(icon, 32 * VisualTreeHelper.GetDpi(this).DpiScaleX);
            CursorItem.Visibility = Visibility.Visible;
            var at = Mouse.GetPosition(CursorLayer);
            System.Windows.Controls.Canvas.SetLeft(CursorItem, at.X + 6);
            System.Windows.Controls.Canvas.SetTop(CursorItem, at.Y + 6);
        }
    }

    /// <summary>Shift+left with settings copied: starts pasting, one step of undo for the click and its drag.</summary>
    private bool StartPasting(Point world)
    {
        if (_copied is null) return UnwirePoleAt(world);
        if (SettingsOpen || HandFull || _tool != Tool.None || _history is null) return false;
        CommitSetupText();
        _history.BeginGroup();
        _pastedOn = new HashSet<JsonObject>(ReferenceEqualityComparer.Instance);
        PasteSettingsAt(world);
        return true;
    }

    /// <summary>Pastes onto the building under the cursor, once a drag.</summary>
    private void PasteSettingsAt(Point world)
    {
        if (_copied is not { } copied || _history is null || _prototypes is null || Canvas.Scene is not { } scene || _pastedOn is null) return;
        int index = scene.ItemAt(world);
        if (index < 0 || index >= _history.Blueprint.Entities.Count) return;
        var entity = _history.Blueprint.Entities[index];
        if (!_pastedOn.Add(entity.Json)) return;
        if (_prototypes.Find(Str(copied, "name") ?? "") is not { } from || _prototypes.Find(entity.Name) is not { } to) return;
        string planet = Planet;

        // Tried on a copy first: a building that takes nothing is left alone, and flashes red.
        var trial = SettingsPaste.Paste(copied, from, (JsonObject)entity.Json.DeepClone(), to, _prototypes.Settings, planet);
        var schedule = _copiedSchedule is { } c && ScheduleNumbers(entity) is { } owner && owner.Kind == c.Kind ? owner : default((ScheduleKind, List<int>)?);
        if (!trial.Takes && schedule is null)
        {
            FlashRefused(scene.Items[index].Select);
            return;
        }
        string description = $"Pasted {Pretty(from.Name)}'s settings onto {Pretty(entity.Name)}";
        if (trial.Takes)
            _history.Apply(new ChangeEntities(description, [entity], e => PasteOnto(copied, from, e, to, planet)));
        if (schedule is { } target) PasteSchedule(_copiedSchedule!.Value.Schedule, target.Item2, description);
    }

    /// <summary>
    /// The target's train or hub takes the copied schedule whole, its group and interrupts included; a source with none
    /// clears the target's (m5-schedules §9.3, as E1 found the game's <c>copy_settings</c> does).
    /// </summary>
    private void PasteSchedule(JsonObject? source, List<int> numbers, string description)
    {
        if (_history is null) return;
        var draft = new ScheduleDraft(_history.Blueprint.Json, numbers);
        if (source is null && draft.Schedule is null) return;
        ScheduleEdits.Paste(source, draft.Edit());
        var result = draft.Finish();
        if ((result?.ToJsonString() ?? "") == (_history.Blueprint.Json["schedules"]?.ToJsonString() ?? "")) return;
        _history.Apply(new SetSchedules(description, result));
    }

    /// <summary>The surface's planet, for a pasted request's <c>import_from</c>.</summary>
    private string Planet => _surface is { Platform: false } s ? s.Name : "nauvis";

    /// <summary>
    /// Pastes settings onto a building (<see cref="SettingsPaste"/>); modules a new recipe refuses come out, as a recipe set
    /// in the window takes them out (m4-design §5.1). Shift+click and a blueprint placed over the same building both use it.
    /// </summary>
    private void PasteOnto(JsonObject source, EntityInfo from, BlueprintEntity e, EntityInfo to, string planet)
    {
        var settings = _prototypes!.Settings;
        var result = SettingsPaste.Paste(source, from, e.Json, to, settings, planet);
        if (!result.RecipeChanged || to.Machine is not { } rules) return;
        var recipe = e.Recipe is { } r ? settings.Recipe(r) : null;
        int inventory = AltIcons.ModuleInventory(to.Type);
        foreach (var slot in e.Slots(inventory).Where(s => settings.Module(s.Value.Name) is not { } m || !MachineSettings.Takes(rules, m, recipe))
                     .Select(s => s.Key).ToList())
            e.SetSlot(inventory, slot, null);
    }

    /// <summary>The red box the game's "can't paste" stands for: half a second round the building.</summary>
    private void FlashRefused(Rect box)
    {
        _refused = (box, DateTime.UtcNow.AddMilliseconds(500));
        _refusedTimer ??= new DispatcherTimer(TimeSpan.FromMilliseconds(500), DispatcherPriority.Normal, (_, _) =>
        {
            _refusedTimer!.Stop();
            _refused = null;
            UpdateCursorBoxes();
        }, Dispatcher);
        _refusedTimer.Stop();
        _refusedTimer.Start();
        UpdateCursorBoxes();
    }

    private static string? Str(JsonObject o, string key) => o[key] is JsonValue v && v.TryGetValue(out string? s) ? s : null;
}
