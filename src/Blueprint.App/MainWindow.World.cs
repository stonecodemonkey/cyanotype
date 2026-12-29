using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Blueprint.GameData;

namespace Blueprint.App;

/// <summary>
/// Names from your world (docs/world-export.md): whose export is offered, Library ▸ Your world, and the line that heads
/// a save's names in a list. The files are only read, each time a list or the menu opens.
/// </summary>
public partial class MainWindow
{
    private WorldExport? _worldExport;
    private FactorioInstall? _worldInstall;

    private IReadOnlyList<WorldSave> WorldSaves()
    {
        if (_worldExport is null || !ReferenceEquals(_worldInstall, _install))
        {
            _worldInstall = _install;
            _worldExport = new WorldExport(_install?.UserDataPath);
        }
        return _worldExport.Saves();
    }

    private WorldChoice ChosenWorld => _settings.World switch
    {
        "none" => WorldChoice.None,
        "save" => new WorldChoice(WorldChoiceKind.Save, _settings.WorldId, _settings.WorldName),
        _ => WorldChoice.Last,
    };

    /// <summary>The save whose names the lists offer now, or null.</summary>
    private WorldSave? CurrentWorld() => WorldExport.Choose(WorldSaves(), ChosenWorld);

    private void ChooseWorld(WorldChoice choice)
    {
        _settings.World = choice.Kind switch { WorldChoiceKind.None => "none", WorldChoiceKind.Save => "save", _ => null };
        (_settings.WorldId, _settings.WorldName) = (choice.Id, choice.Name);
        _settings.Save();
    }

    /// <summary>The line over a save's names: whose they are and how old (§2).</summary>
    private FrameworkElement WorldLine(WorldSave world) => new TextBlock
    {
        Text = world.Label(DateTime.UtcNow), FontSize = 12, Margin = new Thickness(8, 8, 8, 4), TextTrimming = TextTrimming.CharacterEllipsis,
        Foreground = (Brush)FindResource("MutedForegroundBrush"),
        ToolTip = $"From your save, exported {world.Exported.ToLocalTime():f}.\nFor newer names, press the World export mod's button in the game again.\n"
                  + "When you paste a blueprint, the save's own groups and interrupts are used: changes made to them here have no effect there.",
    };

    /// <summary>Library ▸ Your world (§3): Last exported, each save, None; the one in use ticked.</summary>
    private void FillWorldMenu()
    {
        WorldMenu.Items.Clear();
        var saves = WorldSaves();
        // A text block, not a string: a menu takes "_" in a string for an access key.
        MenuItem Item(string text, Action? choose, bool ticked, string? tip = null)
        {
            var item = new MenuItem { Header = new TextBlock { Text = text }, IsChecked = ticked, IsEnabled = choose is not null, ToolTip = tip };
            System.Windows.Automation.AutomationProperties.SetName(item, text);
            ToolTipService.SetShowOnDisabled(item, true);
            if (choose is not null) item.Click += (_, _) => choose();
            WorldMenu.Items.Add(item);
            return item;
        }
        if (saves.Count == 0)
        {
            Item("Nothing exported yet. The World export mod writes this from your save.", null, false);
            return;
        }
        var last = WorldExport.Choose(saves, WorldChoice.Last);
        var chosen = ChosenWorld;
        var used = WorldExport.Choose(saves, chosen);
        // A chosen save whose file is gone gives way to the last exported, so that is what is ticked.
        bool one = chosen.Kind == WorldChoiceKind.Save && used is not null && WorldChoice.Of(used) == chosen;
        Item(last is null ? "Last exported" : $"Last exported ({last.Title})", () => ChooseWorld(WorldChoice.Last), chosen.Kind != WorldChoiceKind.None && !one);
        WorldMenu.Items.Add(new Separator());
        foreach (var save in saves)
        {
            string? tip = save.NeedsNewer ? "Needs a newer Cyanotype"
                : save.Name is null ? "To name it, fill in the World export mod's \"Save name\" map setting in the game, then export again" : null;
            Item(save.Label(DateTime.UtcNow) + (save.NeedsNewer ? ". Needs a newer Cyanotype" : ""),
                save.NeedsNewer ? null : () => ChooseWorld(WorldChoice.Of(save)), one && WorldChoice.Of(save) == chosen, tip);
        }
        WorldMenu.Items.Add(new Separator());
        Item("None", () => ChooseWorld(WorldChoice.None), chosen.Kind == WorldChoiceKind.None);
    }
}
