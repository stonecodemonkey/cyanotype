using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Blueprint.Format;
using Blueprint.GameData;

namespace Blueprint.App;

/// <summary>
/// A building's settings window, over the canvas, as the game opens a building's window on a click with
/// an empty hand: its recipe (only those it can make, by the game's groups) and the recipe's
/// quality, and its modules (only those it takes with that recipe). Each change is one step of undo.
/// Esc or E closes it, as in the game.
/// </summary>
public partial class MainWindow
{
    private JsonObject? _settingsOf;          // the building whose window is open
    private int _recipeGroup;                 // the recipe tab shown
    private string _moduleQuality = "normal"; // the quality new modules go in at
    private readonly List<(Image Image, IconLayer Layer, double Size)> _settingsIcons = [];

    private bool SettingsOpen => SettingsWindow.Visibility == Visibility.Visible;

    /// <summary>A click on the canvas with an empty hand: opens the window of the building under it, or closes the window.</summary>
    private void ClickedCanvas(Point world)
    {
        if (WireInHand)
        {
            WireClick(world);
            return;
        }
        if (HandFull || _tool != Tool.None || _history is null || Canvas.Scene is not { } scene)
            return;
        int index = scene.ItemAt(world);
        if (index < 0 || index >= _history.Blueprint.Entities.Count)
        {
            CloseSettings();
            return;
        }
        var entity = _history.Blueprint.Entities[index];
        if (_prototypes?.Find(entity.Name) is null)
        {
            Message($"{entity.Name} isn't in the game data: its settings can be changed in the JSON view.");
            return;
        }
        if (_settingsOf != entity.Json) _recipeGroup = -1;
        _settingsOf = entity.Json;
        SettingsWindow.Visibility = Visibility.Visible;
        UpdatePaletteVisibility(); // one window at a time: the palette steps aside
        ShowSettings();
    }

    private void CloseSettings()
    {
        _settingsOf = null;
        _side = Side.None;
        SettingsWindow.Visibility = Visibility.Collapsed;
        UpdatePaletteVisibility();
        SidePanel.Visibility = Visibility.Collapsed;
        SidePanelBody.Children.Clear();
        SettingsBody.Children.Clear();
        _settingsIcons.Clear();
    }

    private void CloseSettings_Click(object sender, RoutedEventArgs e) => CloseSettings();

    /// <summary>The building whose window is open, as the blueprint has it now; null when it's gone (undone, mined).</summary>
    private BlueprintEntity? SettingsEntity =>
        _settingsOf is null || _history is null ? null : _history.Blueprint.Entities.FirstOrDefault(e => e.Json == _settingsOf);

    /// <summary>After an edit (this window's or any other, undo too): shows the building afresh, or closes for one that's gone.</summary>
    private void RefreshSettings()
    {
        if (!SettingsOpen) return;
        if (SettingsEntity is null) CloseSettings();
        else ShowSettings();
    }

    private void ShowSettings()
    {
        if (SettingsEntity is not { } entity || _prototypes?.Find(entity.Name) is not { } info) return;
        var settings = _prototypes.Settings;
        SettingsBody.Children.Clear();
        _settingsIcons.Clear();
        SettingsIcon.Source = null;
        if (info.Icon.Count > 0) _settingsIcons.Add((SettingsIcon, info.Icon[0], 32));
        SettingsTitle.Text = Pretty(entity.Name);

        // No quality here: it is chosen in the palette before placing, as in the game (m4-design §3).
        var rules = info.Machine;
        if (rules is { FixedRecipe: { } fixedRecipe })
            SettingsBody.Children.Add(Label($"Makes {Pretty(fixedRecipe)}, always."));
        else if (rules is { PicksRecipe: true })
            AddRecipePicker(entity, info, settings);

        int slots = info.Alt?.Slots ?? 0;
        if (rules is not null && slots > 0) AddModules(entity, info, rules, slots, settings);
        else if (info.Type is "furnace" && rules is not null)
            SettingsBody.Children.Add(Label("A furnace picks its recipe from what it is given, as in the game."));
        ShowSidePanel(entity, info);
        ResolvePaletteIcons();
    }

    private void AddRecipePicker(BlueprintEntity entity, EntityInfo info, MachineSettings settings)
    {
        string? recipe = entity.Recipe;
        var header = new DockPanel { Margin = new Thickness(0, 10, 0, 4) };
        var clear = new Button { Content = "No recipe", IsEnabled = recipe is not null, Margin = new Thickness(6, 0, 0, 0), ToolTip = "Clear the recipe" };
        clear.Click += (_, _) => SetRecipe(null);
        DockPanel.SetDock(clear, Dock.Right);
        header.Children.Add(clear);
        var current = new StackPanel { Orientation = Orientation.Horizontal };
        current.Children.Add(new TextBlock { Text = "Recipe", Width = 90, VerticalAlignment = VerticalAlignment.Center });
        if (recipe is not null && _prototypes!.SignalIcon("recipe", recipe) is { } icon) current.Children.Add(Icon(icon, 24));
        current.Children.Add(new TextBlock
        {
            Text = recipe is null ? "none" : Pretty(recipe), Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center,
            Foreground = recipe is null ? (Brush)FindResource("MutedForegroundBrush") : (Brush)FindResource("TextBrush"),
        });
        header.Children.Add(current);
        SettingsBody.Children.Add(header);
        if (recipe is not null)
            SettingsBody.Children.Add(QualityRow("Recipe quality", entity.RecipeQuality, settings.Qualities, q =>
                Change($"Set {entity.Name}'s recipe quality to {q}", e => e.RecipeQuality = q)));

        var groups = settings.RecipesFor(info);
        if (groups.Count == 0) return;
        if (_recipeGroup < 0 || _recipeGroup >= groups.Count)
        {
            // Open on the tab that holds the recipe, as the game does.
            _recipeGroup = 0;
            for (int g = 0; g < groups.Count; g++)
                if (recipe is not null && groups[g].Rows.Any(r => r.Contains(recipe))) _recipeGroup = g;
        }
        var tabs = new WrapPanel { Margin = new Thickness(0, 6, 0, 4) };
        for (int g = 0; g < groups.Count; g++)
        {
            int index = g;
            var tab = new ToggleButton
            {
                Style = (Style)FindResource("PaletteTab"),
                Content = IconImageFor(groups[g].Icon, TabIcon),
                ToolTip = Pretty(groups[g].Name),
                IsChecked = g == _recipeGroup,
            };
            tab.Click += (_, _) =>
            {
                _recipeGroup = index;
                ShowSettings();
            };
            tabs.Children.Add(tab);
        }
        SettingsBody.Children.Add(tabs);
        var rows = new StackPanel();
        foreach (var row in groups[_recipeGroup].Rows)
        {
            var panel = new WrapPanel();
            foreach (var name in row)
            {
                var slot = new ToggleButton
                {
                    Style = (Style)FindResource("PaletteSlot"),
                    Content = _prototypes!.SignalIcon("recipe", name) is { } ri ? Icon(ri, SlotIcon) : new TextBlock { Text = "?" },
                    ToolTip = Pretty(name),
                    IsChecked = name == recipe,
                };
                string picked = name;
                slot.Click += (_, _) => SetRecipe(picked == recipe ? null : picked);
                panel.Children.Add(slot);
            }
            rows.Children.Add(panel);
        }
        SettingsBody.Children.Add(new ScrollViewer
        {
            Content = rows, MaxHeight = 280, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        });
    }

    /// <summary>
    /// Sets the recipe; modules the new recipe refuses come out, as the game takes them out (productivity
    /// from a recipe that doesn't allow it). The fluid connections follow the recipe as they're drawn.
    /// </summary>
    private void SetRecipe(string? recipe)
    {
        if (SettingsEntity is not { } entity || _prototypes?.Find(entity.Name) is not { Machine: { } rules } info) return;
        var settings = _prototypes.Settings;
        var newRecipe = recipe is null ? null : settings.Recipe(recipe);
        int inventory = AltIcons.ModuleInventory(info.Type);
        var refused = entity.Slots(inventory)
            .Where(s => settings.Module(s.Value.Name) is not { } m || !MachineSettings.Takes(rules, m, newRecipe))
            .Select(s => s.Key).ToList();
        string description = recipe is null ? $"Cleared {entity.Name}'s recipe" : $"Set {entity.Name} to {Pretty(recipe)}";
        if (refused.Count > 0) description += refused.Count == 1 ? " (a module it refuses came out)" : $" ({refused.Count} modules it refuses came out)";
        Change(description, e =>
        {
            e.Recipe = recipe;
            foreach (int slot in refused) e.SetSlot(inventory, slot, null);
        });
    }

    private void AddModules(BlueprintEntity entity, EntityInfo info, MachineRules rules, int slots, MachineSettings settings)
    {
        int inventory = AltIcons.ModuleInventory(info.Type);
        var recipe = entity.Recipe is { } r ? settings.Recipe(r) : null;
        var allowed = settings.Modules.Where(m => MachineSettings.Takes(rules, m, recipe)).ToList();
        var held = entity.Slots(inventory);

        var line = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
        line.Children.Add(new TextBlock { Text = "Modules", Width = 90, VerticalAlignment = VerticalAlignment.Center });
        for (int slot = 0; slot < slots; slot++)
        {
            int at = slot;
            var button = new ToggleButton
            {
                Style = (Style)FindResource("PaletteSlot"),
                ToolTip = held.TryGetValue(slot, out var m)
                    ? $"{Pretty(m.Name)}{(m.Quality is null ? "" : $" ({m.Quality})")}: click to change"
                    : "Empty: click to put a module in",
            };
            if (held.TryGetValue(slot, out var module)) button.Content = ModuleIcon(module.Name, module.Quality);
            var menu = new ContextMenu { PlacementTarget = button, Placement = PlacementMode.Bottom };
            foreach (var choice in allowed)
            {
                var item = new MenuItem { Header = Pretty(choice.Name), Icon = choice.Icon is { } ci ? Icon(ci, 20) : null };
                string name = choice.Name;
                item.Click += (_, _) => Change($"Put {Pretty(name)} in {entity.Name}", e => e.SetSlot(inventory, at, name, _moduleQuality));
                menu.Items.Add(item);
            }
            if (allowed.Count > 0)
            {
                menu.Items.Add(new Separator());
                var fill = new MenuItem { Header = "Fill every slot with" };
                foreach (var choice in allowed)
                {
                    var item = new MenuItem { Header = Pretty(choice.Name), Icon = choice.Icon is { } ci ? Icon(ci, 20) : null };
                    string name = choice.Name;
                    item.Click += (_, _) => Change($"Filled {entity.Name} with {Pretty(name)}", e =>
                    {
                        for (int s = 0; s < slots; s++) e.SetSlot(inventory, s, name, _moduleQuality);
                    });
                    fill.Items.Add(item);
                }
                menu.Items.Add(fill);
            }
            var empty = new MenuItem { Header = "Empty this slot", IsEnabled = held.ContainsKey(at) };
            empty.Click += (_, _) => Change($"Took a module out of {entity.Name}", e => e.SetSlot(inventory, at, null));
            menu.Items.Add(empty);
            var emptyAll = new MenuItem { Header = "Empty every slot", IsEnabled = held.Count > 0 };
            emptyAll.Click += (_, _) => Change($"Took the modules out of {entity.Name}", e =>
            {
                foreach (int s in e.Slots(inventory).Keys.ToList()) e.SetSlot(inventory, s, null);
            });
            menu.Items.Add(emptyAll);
            button.Click += (_, _) =>
            {
                button.IsChecked = false;
                menu.IsOpen = true;
            };
            line.Children.Add(button);
        }
        SettingsBody.Children.Add(line);
        SettingsBody.Children.Add(QualityRow("New modules", _moduleQuality, settings.Qualities, q =>
        {
            _moduleQuality = q;
            ShowSettings();
        }, "The quality of modules put in from here"));
        if (allowed.Count < settings.Modules.Count)
        {
            var refused = settings.Modules.Where(m => !allowed.Contains(m)).Select(m => m.Category).Distinct().Select(Pretty);
            SettingsBody.Children.Add(Label($"Takes no {string.Join(" or ", refused).ToLowerInvariant()} modules" +
                (recipe is not null && !recipe.Allows.Contains("productivity") && rules.AllowedEffects.Contains("productivity") ? $" (with {Pretty(recipe.Name)})." : ".")));
        }
    }

    /// <summary>A module's icon with its quality's mark at the lower left, as the game draws it in a slot.</summary>
    private UIElement ModuleIcon(string name, string? quality)
    {
        var grid = new Grid { Width = SlotIcon, Height = SlotIcon };
        if (_prototypes!.SignalIcon("item", name) is { } icon) grid.Children.Add(Icon(icon, SlotIcon));
        if (quality is not null && _prototypes.QualityIcon(quality) is { } q)
        {
            var mark = Icon(q, SlotIcon / 2);
            mark.HorizontalAlignment = HorizontalAlignment.Left;
            mark.VerticalAlignment = VerticalAlignment.Bottom;
            grid.Children.Add(mark);
        }
        return grid;
    }

    /// <summary>A label and a list of qualities, each with its icon; picking one calls <paramref name="pick"/>.</summary>
    private FrameworkElement QualityRow(string label, string current, IReadOnlyList<QualityInfo> qualities, Action<string> pick, string? tip = null)
    {
        var line = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0), ToolTip = tip };
        line.Children.Add(new TextBlock { Text = label, Width = 90, VerticalAlignment = VerticalAlignment.Center });
        var box = new ComboBox { Width = 150 };
        foreach (var q in qualities)
        {
            var content = new StackPanel { Orientation = Orientation.Horizontal };
            if (q.Icon is { } icon) content.Children.Add(Icon(icon, 16));
            content.Children.Add(new TextBlock { Text = Pretty(q.Name), Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
            box.Items.Add(new ComboBoxItem { Content = content, Tag = q.Name });
            if (q.Name == current) box.SelectedIndex = box.Items.Count - 1;
        }
        box.SelectionChanged += (_, _) =>
        {
            if (box.SelectedItem is ComboBoxItem { Tag: string name } && name != current) pick(name);
        };
        line.Children.Add(box);
        return line;
    }

    private TextBlock Label(string text) => new()
    {
        Text = text, Margin = new Thickness(0, 8, 0, 0), TextWrapping = TextWrapping.Wrap,
        Foreground = (Brush)FindResource("MutedForegroundBrush"),
    };

    private Image Icon(IconLayer layer, double size)
    {
        var image = new Image { Width = size, Height = size, VerticalAlignment = VerticalAlignment.Center };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
        _settingsIcons.Add((image, layer, size));
        return image;
    }

    private Image IconImageFor(IReadOnlyList<IconLayer> icon, double size)
    {
        var image = new Image { Width = size, Height = size };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
        if (icon.Count > 0) _settingsIcons.Add((image, icon[0], size));
        return image;
    }

    /// <summary>One change to the open building, as one step of undo.</summary>
    private void Change(string description, Action<BlueprintEntity> change)
    {
        if (_history is null || SettingsEntity is not { } entity) return;
        _history.Apply(new ChangeEntities(description, [entity], change));
    }
}
