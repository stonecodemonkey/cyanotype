using System.Windows;
using Blueprint.GameData;
using Blueprint.Render;

namespace Blueprint.App;

/// <summary>
/// The game's cursor boxes, from its own sprites (<c>utility-sprites.cursor_box</c>): yellow round
/// the building under the cursor with an empty hand ("regular"), red round one held to mine that
/// can't be ("not_allowed"), blue round each building a pole in hand would power ("electricity").
/// </summary>
public partial class MainWindow
{
    private void UpdateCursorBoxes()
    {
        var boxes = new List<(Rect, CursorBox)>();
        if (_history is not null && _prototypes is not null && Canvas.Scene is { } scene && _mouseWorld is { } world)
        {
            var art = _prototypes.CursorBoxes;
            bool mining = _miningTimer?.IsEnabled == true;
            if (_tool != Tool.None && !mining)
            {
                // The copy and cut tools: what the box would take (copy-paste-tool's cursor_box_type).
                if (_selectBox is { } select && art.TryGetValue("copy", out var copy))
                    for (int i = 0; i < scene.Items.Length && i < _history.Blueprint.Entities.Count; i++)
                        if (scene.Items[i].Select.IntersectsWith(select)) boxes.Add((scene.Items[i].Select, copy));
            }
            else if (mining || !HandFull)
            {
                int index = scene.ItemAt(world);
                if (index >= 0 && index < _history.Blueprint.Entities.Count)
                {
                    var entity = _history.Blueprint.Entities[index];
                    // Held to mine but can't be: red, as the game marks what it won't do.
                    bool refused = mining && _prototypes.Find(entity.Name) is { } info && _prototypes.MiningDuration(info) is null;
                    if (art.TryGetValue(refused ? "not_allowed" : "regular", out var box)) boxes.Add((scene.Items[index].Select, box));
                }
            }
            else if (Canvas.Ghost?.Supply is { } supply && art.TryGetValue("electricity", out var blue))
            {
                // A pole in hand: what it would power, by collision box against its supply area.
                for (int i = 0; i < scene.Items.Length && i < _history.Blueprint.Entities.Count; i++)
                {
                    ref readonly var it = ref scene.Items[i];
                    if (_prototypes.Find(_history.Blueprint.Entities[i].Name) is not { Electric: true }) continue;
                    if (it.X < supply.Right && it.X + it.W > supply.Left && it.Y < supply.Bottom && it.Y + it.H > supply.Top)
                        boxes.Add((it.Select, blue));
                }
            }
        }
        Canvas.CursorBoxes = boxes;
    }
}
