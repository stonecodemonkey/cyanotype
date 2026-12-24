using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Blueprint.Format;
using Blueprint.GameData;

namespace Blueprint.App;

/// <summary>
/// What each building's window holds (m4-design §5), for the types built so far (§9 step 2): crafting machines,
/// inserters, belts, chests and the lamp, with their circuit and logistic panels. The circuit panel is all there
/// without a wire, greyed until one is attached; the logistic panel needs none.
/// </summary>
public partial class MainWindow
{
    // ---- §5.1 Crafting machines ----

    /// <summary>A machine with no recipe: the window is the recipe picker, "Select a recipe for ..." (§5.1).</summary>
    private void ShowRecipeWindow(BlueprintEntity entity, EntityInfo info)
    {
        BuildingTitle.Text = $"Select a recipe for {Pretty(entity.Name).ToLowerInvariant()}";
        var grid = new PickerGrid(IconOf, ResolvePaletteIcons, (int)GhostCursorRows - 2, _prototypes!.Settings.Qualities, check: true, "Ingredient quality");
        // A click selects; a double-click (on the recipe or a quality) or the check sets it (the user, 2026-12-22).
        grid.CheckEnabled = () => grid.Current is not null;
        grid.Clicked += entry => grid.Current = (entry.Type, entry.Name);
        grid.DoubleClicked += entry => SetRecipe(entry.Name, grid.Quality);
        grid.QualityDoubleClicked += q =>
        {
            if (grid.Current is { } s) SetRecipe(s.Name, q);
        };
        grid.CheckClicked += () =>
        {
            if (grid.Current is { } s) SetRecipe(s.Name, grid.Quality);
        };
        _windowGrid = grid;
        grid.SetGroups(RecipeGroups(info));
        BuildingColumns.Children.Add(grid);
    }

    private IReadOnlyList<PickerGroup> RecipeGroups(EntityInfo info) =>
        _prototypes!.Settings.RecipesFor(info).Select(g => new PickerGroup(g.Name, g.Icon,
            g.Rows.Select(r => (IReadOnlyList<PickerEntry>)r.Select(name =>
                new PickerEntry("recipe", name, _prototypes.SignalIcon("recipe", name) is { } i ? [i] : [], Pretty(name))).ToList()).ToList())).ToList();

    /// <summary>A machine with a recipe (§5.1): the recipe row with its gears button, the crafting row, the module slots.</summary>
    private void CraftingSections(StackPanel column, BlueprintEntity entity, EntityInfo info)
    {
        var settings = _prototypes!.Settings;
        string? recipe = entity.Recipe ?? info.Machine?.FixedRecipe;
        var row = new DockPanel { Margin = new Thickness(0, 6, 0, 0) };
        if (info.Machine is { PicksRecipe: true })
        {
            var gears = new Button { Style = (Style)FindResource("PaletteTitleButton"), Content = "\uE713", Width = 34, Height = 34, ToolTip = "Select a recipe" };
            gears.Click += (_, _) => OpenPicker("Select a recipe", RecipeGroups(info), (recipe is null ? null : ("recipe", recipe, entity.RecipeQuality)),
                "Ingredient quality", (picked, quality) => SetRecipe(picked.Name, quality), clickedCurrent: () => SetRecipe(null, "normal"), selectFirst: true);
            DockPanel.SetDock(gears, Dock.Right);
            row.Children.Add(gears);
        }
        if (recipe is not null)
        {
            var label = new StackPanel { Orientation = Orientation.Horizontal };
            label.Children.Add(QualityIcon(_prototypes.SignalIcon("recipe", recipe), entity.Recipe is null ? null : entity.RecipeQuality));
            label.Children.Add(new TextBlock { Text = Pretty(recipe), FontWeight = FontWeights.SemiBold, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
            row.Children.Add(label);
        }
        column.Children.Add(row);

        // The crafting row: ingredients, the progress bar at 0 %, the results; all still.
        column.Children.Add(Rule());
        var crafting = new DockPanel();
        var info2 = recipe is null ? null : settings.Recipe(recipe);
        // Ingredients and results at the recipe's quality, as the game shows them (the user's test of step 2).
        string? made = entity.Recipe is null || entity.RecipeQuality is null or "normal" ? null : entity.RecipeQuality;
        var results = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var (type, name) in info2?.Results ?? [])
            results.Children.Add(Slot(QualityIcon(_prototypes.SignalIcon(type, name), type == "item" ? made : null), false, null));
        DockPanel.SetDock(results, Dock.Right);
        crafting.Children.Add(results);
        var ingredients = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var (type, name) in info2?.Ingredients ?? [])
            ingredients.Children.Add(Slot(QualityIcon(_prototypes.SignalIcon(type, name), type == "item" ? made : null), false, null));
        DockPanel.SetDock(ingredients, Dock.Left);
        crafting.Children.Add(ingredients);
        crafting.Children.Add(new Border
        {
            Height = 20, Margin = new Thickness(6, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center,
            Background = (Brush)FindResource("HoverBrush"), BorderBrush = (Brush)FindResource("NormalBorderBrush"), BorderThickness = new Thickness(1),
            Child = new TextBlock { Text = "0%", HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center },
        });
        column.Children.Add(crafting);

        if (ModuleSlots(info) > 0)
        {
            column.Children.Add(Rule());
            column.Children.Add(ModuleRow(entity, info));
        }
    }

    /// <summary>
    /// Sets the recipe and its quality (null clears both); modules the new recipe refuses come out, as the game
    /// takes them out (§7 B5). One step of undo.
    /// </summary>
    private void SetRecipe(string? recipe, string quality)
    {
        if (SettingsEntity is not { } entity || _prototypes?.Find(entity.Name) is not { Machine: { } rules } info) return;
        var settings = _prototypes.Settings;
        var newRecipe = recipe is null ? null : settings.Recipe(recipe);
        int inventory = AltIcons.ModuleInventory(info.Type);
        var refused = entity.Slots(inventory)
            .Where(s => settings.Module(s.Value.Name) is not { } m || !MachineSettings.Takes(rules, m, newRecipe))
            .Select(s => s.Key).ToList();
        string description = recipe is null ? $"Cleared {Pretty(entity.Name)}'s recipe" : $"Set {Pretty(entity.Name)} to {Pretty(recipe)}";
        if (refused.Count > 0) description += refused.Count == 1 ? " (a module it refuses came out)" : $" ({refused.Count} modules it refuses came out)";
        Change(description, e =>
        {
            e.Recipe = recipe;
            if (recipe is not null) e.RecipeQuality = quality;
            foreach (int slot in refused) e.SetSlot(inventory, slot, null);
        });
    }

    // ---- §5.3 Inserters ----

    private void InserterSections(StackPanel column, BlueprintEntity entity, EntityInfo info)
    {
        column.Children.Add(Slot(null, false, null, tip: "The hand (empty: nothing moves in a blueprint)"));
        column.Children.Add(Rule());

        // Use filters, the whitelist switch under its label, the filter slots on the right.
        bool use = entity.Json["use_filters"] is JsonValue u && u.TryGetValue(out bool ub) && ub;
        bool black = entity.Json["filter_mode"] is JsonValue m && m.TryGetValue(out string? ms) && ms == "blacklist";
        var filters = new DockPanel();
        var slots = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        int count = info.FilterCount > 0 ? info.FilterCount : 5;
        var held = ReadFilters(entity);
        for (int i = 0; i < count; i++)
        {
            int at = i + 1;
            held.TryGetValue(at, out var f);
            slots.Children.Add(Slot(f is null ? null : QualityIcon(_prototypes!.SignalIcon("item", f.Value.Name), f.Value.Quality), true,
                _ => OpenItemPicker("Select an item", f?.Name, f?.Quality ?? "normal", (name, quality) =>
                    Change($"Set {Pretty(entity.Name)}'s filter {at} to {Pretty(name)}", e => SetFilter(e, at, name, quality))),
                () => Change($"Cleared {Pretty(entity.Name)}'s filter {at}", e => SetFilter(e, at, null, null)),
                f is null ? null : Pretty(f.Value.Name)));
        }
        DockPanel.SetDock(slots, Dock.Right);
        filters.Children.Add(slots);
        var left = new StackPanel();
        var box = new CheckBox { Content = "Use filters", IsChecked = use };
        box.Click += (_, _) => Change(box.IsChecked == true ? "Turned filters on" : "Turned filters off", e =>
        {
            if (box.IsChecked == true) e.Json["use_filters"] = true;
            else e.Json.Remove("use_filters");
        });
        left.Children.Add(box);
        left.Children.Add(Switch("Whitelist", "Blacklist", black, true, toBlack => Change(toBlack ? "Set the filters to blacklist" : "Set the filters to whitelist", e =>
        {
            if (toBlack) e.Json["filter_mode"] = "blacklist";
            else e.Json.Remove("filter_mode");
        })));
        filters.Children.Add(left);
        column.Children.Add(filters);
        column.Children.Add(Rule());

        // Override hand size: checkbox, slider and box (1 to 255, uint8); the slider covers the everyday range.
        int sliderMax = Math.Max(1, info.Inserter?.MaxHandSize ?? 1);
        bool overridden = entity.Json["override_stack_size"] is JsonValue o && o.TryGetValue(out int _);
        int size = overridden && entity.Json["override_stack_size"]!.GetValue<int>() is var n ? n : sliderMax;
        var hand = new DockPanel();
        var handBox = new CheckBox { Content = "Override hand size", IsChecked = overridden, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
        handBox.Click += (_, _) => Change(handBox.IsChecked == true ? "Overrode the hand size" : "Stopped overriding the hand size", e =>
        {
            if (handBox.IsChecked == true) e.Json["override_stack_size"] = size;
            else e.Json.Remove("override_stack_size");
        });
        DockPanel.SetDock(handBox, Dock.Left);
        hand.Children.Add(handBox);
        hand.Children.Add(SliderBox(1, sliderMax, 1, 255, size, overridden, v => Change($"Set the hand size to {v}", e => e.Json["override_stack_size"] = v)));
        column.Children.Add(hand);
        column.Children.Add(Rule());

        // Spoiled priority: checkbox, with Spoiled first / Fresh first on the right.
        string? spoil = entity.Json["spoil_priority"] is JsonValue sp && sp.TryGetValue(out string? sps) ? sps : null;
        var spoilRow = new DockPanel();
        var radios = RadioGroup(["Spoiled first", "Fresh first"], spoil switch { "spoiled-first" => 0, "fresh-first" => 1, _ => -1 }, spoil is not null,
            i => Change("Set the spoiled priority", e => e.Json["spoil_priority"] = i == 0 ? "spoiled-first" : "fresh-first"), across: true);
        DockPanel.SetDock(radios, Dock.Right);
        spoilRow.Children.Add(radios);
        var spoilBox = new CheckBox { Content = "Spoiled priority", IsChecked = spoil is not null, VerticalAlignment = VerticalAlignment.Center };
        spoilBox.Click += (_, _) => Change(spoilBox.IsChecked == true ? "Turned the spoiled priority on" : "Turned the spoiled priority off", e =>
        {
            if (spoilBox.IsChecked == true) e.Json["spoil_priority"] = "spoiled-first";
            else e.Json.Remove("spoil_priority");
        });
        spoilRow.Children.Add(spoilBox);
        column.Children.Add(spoilRow);
    }

    /// <summary>An inserter's filters by index (1-based): item and quality.</summary>
    private static Dictionary<int, (string Name, string? Quality)?> ReadFilters(BlueprintEntity entity)
    {
        var result = new Dictionary<int, (string, string?)?>();
        if (entity.Json["filters"] is not JsonArray array) return result;
        foreach (var node in array)
            if (node is JsonObject f && f["index"] is JsonValue i && i.TryGetValue(out int index) && f["name"] is JsonValue n && n.TryGetValue(out string? name))
                result[index] = (name, f["quality"] is JsonValue q && q.TryGetValue(out string? qs) ? qs : null);
        return result;
    }

    /// <summary>
    /// Sets or clears one filter, keeping the list in index order. An item at a quality other than normal is written
    /// with that quality and the comparator "=". (Confirmed by the game's export, 2026-12-23.)
    /// </summary>
    private static void SetFilter(BlueprintEntity entity, int index, string? name, string? quality)
    {
        var array = entity.Json["filters"] as JsonArray ?? [];
        for (int k = array.Count - 1; k >= 0; k--)
            if (array[k] is JsonObject f && f["index"] is JsonValue i && i.TryGetValue(out int at) && at == index) array.RemoveAt(k);
        if (name is not null)
        {
            var filter = new JsonObject { ["index"] = index, ["name"] = name };
            if (quality is not null and not "normal")
            {
                filter["quality"] = quality;
                filter["comparator"] = "=";
            }
            int pos = 0;
            while (pos < array.Count && array[pos] is JsonObject o && o["index"] is JsonValue oi && oi.TryGetValue(out int oat) && oat < index) pos++;
            array.Insert(pos, filter);
        }
        if (array.Count == 0) entity.Json.Remove("filters");
        else if (entity.Json["filters"] is null) entity.Json["filters"] = array;
    }

    // ---- §5.5 Chests ----

    private void ChestSections(StackPanel column, BlueprintEntity entity, EntityInfo info)
    {
        if (info.InventorySize > 0) column.Children.Add(InventoryWithLimit(entity, info.InventorySize));
        // Logistic chests by the game data's logistic_mode (§5.5), so a mod's chests get their window too.
        if (info.Logistic is { } logistic)
        {
            if (logistic.Mode is "requester" or "buffer") RequestChestPart(column, entity, logistic);
            else if (logistic.Mode == "storage") StorageFilterPart(column, entity, logistic);
        }
    }

    /// <summary>Requester and buffer chests, which take Set requests in their circuit panel.</summary>
    private static bool IsRequester(EntityInfo info) => info.Logistic?.Mode is "requester" or "buffer";

    /// <summary>
    /// The inventory with its limit (§4.8): empty slots in rows of ten, the red X after the last open slot, the
    /// slots past it tinted red. A click on a slot puts the limit there (<c>bar</c>: the number of open slots);
    /// a click on the X takes the limit away.
    /// </summary>
    private FrameworkElement InventoryWithLimit(BlueprintEntity entity, int size)
    {
        int? bar = entity.Json["bar"] is JsonValue b && b.TryGetValue(out int bv) ? bv : null;
        var panel = new WrapPanel { Width = PickerGrid.Columns * PickerGrid.Slot, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 4, 0, 0) };
        var red = new SolidColorBrush(Color.FromArgb(90, 200, 40, 40));
        for (int i = 0; i <= size; i++)
        {
            if (i == (bar ?? size))
            {
                var x = new Button { Style = (Style)FindResource("PaletteTitleButton"), Content = "\uE711", Width = 40, Height = 40, Foreground = Brushes.White,
                    Background = new SolidColorBrush(Color.FromRgb(0xB0, 0x30, 0x30)), ToolTip = bar is null ? "No limit" : "Take the limit away" };
                x.Click += (_, _) => { if (bar is not null) Change($"Took {Pretty(entity.Name)}'s limit away", e => e.Json.Remove("bar")); };
                panel.Children.Add(x);
            }
            if (i == size) break;
            int at = i;
            var slot = Slot(null, true, _ => Change($"Limited {Pretty(entity.Name)} to {at} slots", e => e.Json["bar"] = at), tip: "Limit the chest here");
            if (bar is { } limit && i >= limit) slot.Background = red;
            panel.Children.Add(slot);
        }
        return panel;
    }

    // ---- §5.9 Lamp ----

    /// <summary>The lamp's header row: the colour eyedropper and swatch, at the right (§2).</summary>
    private FrameworkElement LampHeader(BlueprintEntity entity) => ColorHeader(entity);

    /// <summary>
    /// The colour eyedropper and swatch of a lamp's or train stop's header row (§2), opening the colour flyout
    /// (the game's, color-picker.png).
    /// </summary>
    private FrameworkElement ColorHeader(BlueprintEntity entity, Color? fallback = null)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 0, 6) };
        var color = fallback ?? Colors.White; // none written: the prototype's (a locomotive's red), else white
        if (entity.Json["color"] is JsonObject c)
        {
            byte Part(string k) => c[k] is JsonValue v && v.TryGetValue(out double d) ? (byte)Math.Clamp(Math.Round(d <= 1 ? d * 255 : d), 0, 255) : (byte)255;
            color = Color.FromRgb(Part("r"), Part("g"), Part("b"));
        }
        // The eyedropper opens the colour flyout under it, R, G and B from 0 to 255 (the game's, color-picker.png);
        // the swatch shows the colour and opens it too. The flyout stays open across the window's redraws.
        var eyedropper = new ToggleButton { Style = (Style)FindResource("PaletteTitleToggle"), Content = "\uEF3C", Width = 30, Height = 30, IsChecked = _colorOpen, ToolTip = "Colour" };
        var swatch = new Border { Width = 30, Height = 30, Margin = new Thickness(4, 0, 0, 0), Background = new SolidColorBrush(color),
            BorderBrush = (Brush)FindResource("NormalBorderBrush"), BorderThickness = new Thickness(1), ToolTip = $"The {Pretty(entity.Name).ToLowerInvariant()}'s colour", Cursor = Cursors.Hand };
        var flyout = new Popup
        {
            PlacementTarget = eyedropper, Placement = PlacementMode.Bottom, AllowsTransparency = true, StaysOpen = true,
            Child = ColorFlyout(color, swatch, entity),
        };
        eyedropper.Checked += (_, _) => { _colorOpen = true; flyout.IsOpen = true; };
        eyedropper.Unchecked += (_, _) => { _colorOpen = false; flyout.IsOpen = false; };
        swatch.MouseLeftButtonDown += (_, e) => { eyedropper.IsChecked = eyedropper.IsChecked != true; e.Handled = true; };
        eyedropper.Unloaded += (_, _) => flyout.IsOpen = false; // the window redrew or closed
        eyedropper.Loaded += (_, _) => flyout.IsOpen = _colorOpen;
        row.Children.Add(eyedropper);
        row.Children.Add(swatch);
        row.Children.Add(flyout);
        return row;
    }

    /// <summary>
    /// The colour flyout: R, G and B rows, each a slider over its colour's ramp and a box, 0 to 255. Dragging shows the
    /// colour at once; letting go (or Enter in a box) writes <c>color</c>, one step of undo.
    /// </summary>
    private FrameworkElement ColorFlyout(Color color, Border swatch, BlueprintEntity entity)
    {
        byte[] rgb = [color.R, color.G, color.B];
        var grid = new Grid { Margin = new Thickness(10) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(170) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        byte[] written = [color.R, color.G, color.B];
        // Written without redrawing the window, which already shows the colour (a redraw made it jump).
        void Write()
        {
            if (rgb.SequenceEqual(written)) return;
            written = [rgb[0], rgb[1], rgb[2]];
            _keepWindow = true;
            try
            {
                Change($"Changed the {Pretty(entity.Name).ToLowerInvariant()}'s colour", e => e.Json["color"] = new JsonObject
                {
                    ["r"] = Math.Round(rgb[0] / 255.0, 6), ["g"] = Math.Round(rgb[1] / 255.0, 6), ["b"] = Math.Round(rgb[2] / 255.0, 6), ["a"] = 1,
                });
            }
            finally { _keepWindow = false; }
        }
        string[] names = ["R", "G", "B"];
        Color[] tops = [Color.FromRgb(255, 0, 0), Color.FromRgb(0, 255, 0), Color.FromRgb(0, 0, 255)];
        for (int i = 0; i < 3; i++)
        {
            int k = i;
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var label = new TextBlock { Text = names[k], VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 4, 12, 4) };
            var ramp = new Border
            {
                Height = 12, VerticalAlignment = VerticalAlignment.Center,
                Background = new LinearGradientBrush(Color.FromRgb(20, 20, 20), tops[k], 0),
                BorderBrush = (Brush)FindResource("NormalBorderBrush"), BorderThickness = new Thickness(1),
            };
            var slider = new Slider { Minimum = 0, Maximum = 255, Value = rgb[k], IsSnapToTickEnabled = true, TickFrequency = 1, VerticalAlignment = VerticalAlignment.Center };
            var box = new TextBox { Width = 70, Text = rgb[k].ToString(), Margin = new Thickness(12, 4, 0, 4), VerticalContentAlignment = VerticalAlignment.Center, TextAlignment = TextAlignment.Center };
            slider.ValueChanged += (_, _) =>
            {
                rgb[k] = (byte)slider.Value;
                box.Text = rgb[k].ToString();
                swatch.Background = new SolidColorBrush(Color.FromRgb(rgb[0], rgb[1], rgb[2]));
            };
            slider.PreviewMouseLeftButtonUp += (_, _) => Write();
            void Commit()
            {
                if (int.TryParse(box.Text.Trim(), out int typed)) slider.Value = Math.Clamp(typed, 0, 255);
                box.Text = rgb[k].ToString();
                Write();
            }
            box.KeyDown += (_, e) =>
            {
                if (e.Key == Key.Enter) { Commit(); e.Handled = true; }
                else if (e.Key == Key.Escape) { box.Text = rgb[k].ToString(); Keyboard.Focus(this); e.Handled = true; }
            };
            box.LostKeyboardFocus += (_, _) => Commit();
            var track = new Grid();
            track.Children.Add(ramp);
            track.Children.Add(slider);
            Grid.SetRow(label, k); Grid.SetRow(track, k); Grid.SetRow(box, k);
            Grid.SetColumn(track, 1); Grid.SetColumn(box, 2);
            grid.Children.Add(label);
            grid.Children.Add(track);
            grid.Children.Add(box);
        }
        return new Border { Style = (Style)FindResource("GameWindow"), Child = grid };
    }

    private void LampSections(StackPanel column, BlueprintEntity entity)
    {
        bool always = entity.Json["always_on"] is JsonValue a && a.TryGetValue(out bool ab) && ab;
        var box = new CheckBox { Content = "Always on", IsChecked = always, Margin = new Thickness(0, 6, 0, 0) };
        box.Click += (_, _) => Change(box.IsChecked == true ? "Set the lamp always on" : "Set the lamp to follow the night", e =>
        {
            if (box.IsChecked == true) e.Json["always_on"] = true;
            else e.Json.Remove("always_on");
        });
        column.Children.Add(box);
    }

    // ---- Circuit panels ----

    /// <summary>The circuit panel for the types built so far; null for none (or not built yet).</summary>
    private FrameworkElement? CircuitPanelFor(WindowKind kind, BlueprintEntity entity, EntityInfo info)
    {
        if (info.Circuit is null) return null;
        var wires = WiresOn(entity);
        bool on = wires.Red || wires.Green; // greyed until a wire is attached
        var panel = new StackPanel();
        switch (kind)
        {
            case WindowKind.Crafting:
                Part(panel, "Input", "input_networks", entity, wires, on,
                    EnableIf(entity, "circuit_enabled", on),
                    Flag(entity, info, "Set recipe", "set_recipe", on));
                Part(panel, "Output", "output_networks", entity, wires, on,
                    Flag(entity, info, "Read contents", "read_contents", on, governed: open => Flag(entity, info, "Include in crafting", "include_in_crafting", open, fallback: true, bold: false)),
                    !info.Electric && info.Machine is not null ? Flag(entity, info, "Read fuel", "read_fuel", on) : null,
                    Flag(entity, info, "Read ingredients", "read_ingredients", on),
                    Flag(entity, info, "Read recipe finished", "read_recipe_finished", on, governed: open => SignalRow(entity, "Control signal", "recipe_finished_signal", null, open)),
                    Flag(entity, info, "Read working", "read_working", on, governed: open => SignalRow(entity, "Control signal", "working_signal", null, open)));
                break;
            case WindowKind.Inserter:
                Part(panel, "Input", "input_networks", entity, wires, on,
                    EnableIf(entity, "circuit_enabled", on),
                    Flag(entity, info, "Set filters", "circuit_set_filters", on),
                    Flag(entity, info, "Set hand size", "circuit_set_stack_size", on, governed: open => SignalRow(entity, "Control signal", "stack_control_input_signal", "signal-S", open)));
                Part(panel, "Output", "output_networks", entity, wires, on,
                    Flag(entity, info, "Read hand contents", "circuit_read_hand_contents", on,
                        governed: open => Mode(entity, info, "circuit_hand_read_mode", ["Pulse", "Hold"], open, across: true)));
                break;
            case WindowKind.Belt:
                Part(panel, "Input", "input_networks", entity, wires, on, EnableIf(entity, "circuit_enabled", on));
                Part(panel, "Output", "output_networks", entity, wires, on,
                    Flag(entity, info, "Read belt contents", "circuit_read_hand_contents", on,
                        governed: open => Mode(entity, info, "circuit_contents_read_mode", ["Pulse", "Hold", "Hold (all belts)"], open)));
                break;
            case WindowKind.Chest when info.Type == "logistic-container":
                Part(panel, "Input", "input_networks", entity, wires, on,
                    EnableIf(entity, "circuit_condition_enabled", on),
                    IsRequester(info) ? Flag(entity, info, "Set requests", "set_requests", on) : null);
                ChestOutput(panel, entity, info, wires, on);
                break;
            case WindowKind.Chest:
                ChestOutput(panel, entity, info, wires, on);
                break;
            case WindowKind.LandingPad:
                LandingPadCircuit(panel, entity, info, wires, on);
                break;
            case WindowKind.Hub:
                HubCircuit(panel, entity, info, wires, on);
                break;
            case WindowKind.Lamp:
                Part(panel, "Input", "input_networks", entity, wires, on,
                    EnableIf(entity, "circuit_enabled", on),
                    Flag(entity, info, "Use colors", "use_colors", on, governed: open => LampColors(entity, info, open)));
                break;
            case WindowKind.Wall when !wires.Red && !wires.Green && ControlBehavior.Of(entity) is null:
                return null; // a wall takes a wire only beside a gate (§5.9): no panel until it has one
            default:
                if (!OtherCircuit(kind, panel, entity, info, wires, on) && !MoreCircuit(kind, panel, entity, info, wires, on))
                    return null; // the rest come with their windows (§9 step 5)
                break;
        }
        return panel;
    }

    private void ChestOutput(StackPanel panel, BlueprintEntity entity, EntityInfo info, (bool Red, bool Green) wires, bool on) =>
        Part(panel, "Output", "output_networks", entity, wires, on,
            Flag(entity, info, "Read contents", "read_contents", on, fallback: true),
            Flag(entity, info, "Read empty slots", "read_empty_slots", on, governed: open => SignalRow(entity, "Output signal", "empty_slots_signal", "signal-E", open)));

    /// <summary>The lamp's colour modes, with the signals of the components and packed RGB modes.</summary>
    private UIElement LampColors(BlueprintEntity entity, EntityInfo info, bool open)
    {
        var panel = new StackPanel();
        int mode = open ? ControlBehavior.GetInt(entity, "color_mode") : -1;
        panel.Children.Add(Mode(entity, info, "color_mode", ["Color mapping", "Color components", "Packed RGB"], open));
        var components = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(20, 4, 0, 0) };
        foreach (var (key, fallback) in new[] { ("red_signal", "signal-red"), ("green_signal", "signal-green"), ("blue_signal", "signal-blue") })
            components.Children.Add(SignalSlotFor(entity, key, fallback, open && mode == 1));
        panel.Children.Add(components);
        panel.Children.Add(LabelledRow("RGB", SignalSlotFor(entity, "rgb_signal", "signal-white", open && mode == 2), open && mode == 2));
        return panel;
    }

    /// <summary>A part (Input or Output): its header, then its rows, each separated by a rule.</summary>
    private void Part(StackPanel panel, string title, string networksKey, BlueprintEntity entity, (bool Red, bool Green) wires, bool on, params UIElement?[] rows)
    {
        panel.Children.Add(PartHeader(title, ControlBehavior.GetNetworks(entity, networksKey), wires, on,
            n => ChangeBehavior($"Set {Pretty(entity.Name)}'s {title.ToLowerInvariant()} wires", e => ControlBehavior.SetNetworks(e, networksKey, n))));
        var body = new StackPanel { Margin = new Thickness(10, 0, 10, 8) };
        bool first = true;
        foreach (var row in rows)
        {
            if (row is null) continue;
            if (!first) body.Children.Add(new Border { Style = (Style)FindResource("GameRule"), Margin = new Thickness(-10, 6, -10, 0) });
            body.Children.Add(row);
            first = false;
        }
        panel.Children.Add(body);
    }

    /// <summary>"Enable if" with its condition, greyed until ticked.</summary>
    private UIElement EnableIf(BlueprintEntity entity, string key, bool on) =>
        Flag(entity, _prototypes!.Find(entity.Name)!, "Enable if", key, on,
            governed: open => ConditionRow(ControlBehavior.GetCondition(entity), ConditionWildcards, open,
                c => ChangeBehavior("Set the enable condition", e => ControlBehavior.SetCondition(e, c))));

    /// <summary>
    /// A checkbox row for a switch field. A field the game writes once wired (<see cref="WiredDefaults"/>) stays
    /// written either way while a wire is attached, as the game keeps it.
    /// </summary>
    private UIElement Flag(BlueprintEntity entity, EntityInfo info, string label, string key, bool on, bool fallback = false,
        Func<bool, UIElement>? governed = null, bool bold = true)
    {
        bool value = ControlBehavior.GetBool(entity, key, fallback);
        bool always = on && WiredDefaults.For(info.Type, entity.Name).Any(f => f.Key == key);
        void Set(bool v) => ChangeBehavior($"{(v ? "Ticked" : "Unticked")} {label}", e => ControlBehavior.SetBool(e, key, v, fallback, always));
        var row = governed is null ? CheckRow(label, value, on, Set) : CheckRow(label, value, on, Set, governed);
        if (!bold && row is StackPanel { Children: [CheckBox box, ..] }) box.FontWeight = FontWeights.Normal;
        return row;
    }

    /// <summary>A read mode's radios; none chosen until its checkbox is ticked, as the game shows them.</summary>
    private UIElement Mode(BlueprintEntity entity, EntityInfo info, string key, IReadOnlyList<string> choices, bool open, bool across = false, int fallback = 0)
    {
        bool always = WiredDefaults.For(info.Type, entity.Name).Any(f => f.Key == key);
        return RadioGroup(choices, open ? ControlBehavior.GetInt(entity, key, fallback) : -1, open,
            i => ChangeBehavior($"Set {choices[i].ToLowerInvariant()}", e => ControlBehavior.SetInt(e, key, i, fallback, always)), across);
    }

    /// <summary>"Control signal [S]": a label and a signal slot, showing the panel's default where nothing is written yet.</summary>
    private UIElement SignalRow(BlueprintEntity entity, string label, string key, string? fallback, bool open) =>
        LabelledRow(label, SignalSlotFor(entity, key, fallback, open), open);

    /// <summary>
    /// A signal slot for a field: what is written, else the panel's default (the game writes it once wired, and
    /// takes it as the default where a blueprint leaves it out).
    /// </summary>
    private UIElement SignalSlotFor(BlueprintEntity entity, string key, string? fallback, bool open)
    {
        var signal = ControlBehavior.GetSignal(entity, key) ?? (fallback is not null ? new SignalId("virtual", fallback) : null);
        return SignalSlot(signal, NoWildcards, open, s => ChangeBehavior($"Set {Pretty(key.Replace('_', '-'))}", e => ControlBehavior.SetSignal(e, key, s)));
    }

    // ---- Logistic panels ----

    /// <summary>The logistic panel (Connect, and Enable if) on the types built so far that have one.</summary>
    private FrameworkElement? LogisticPanelFor(WindowKind kind, BlueprintEntity entity, EntityInfo info)
    {
        if (info.Circuit is null || kind is not (WindowKind.Crafting or WindowKind.Inserter or WindowKind.Belt or WindowKind.Lamp
            or WindowKind.Furnace or WindowKind.TrainStop or WindowKind.PowerSwitch or WindowKind.Boiler or WindowKind.Pump
            or WindowKind.OffshorePump or WindowKind.Drill or WindowKind.ArtilleryTurret or WindowKind.LandMine
            or WindowKind.AgriculturalTower or WindowKind.Turret or WindowKind.AsteroidCollector)) return null;
        bool connected = ControlBehavior.GetBool(entity, "connect_to_logistic_network");
        var panel = new StackPanel { Margin = new Thickness(10, 0, 10, 8) };
        panel.Children.Add(CheckRow("Connect to logistic network", connected, true,
            v => ChangeBehavior(v ? "Connected to the logistic network" : "Disconnected from the logistic network",
                e => ControlBehavior.SetBool(e, "connect_to_logistic_network", v)),
            open => ConditionRow(ControlBehavior.GetCondition(entity, "logistic_condition"), ConditionWildcards, open,
                c => ChangeBehavior("Set the logistic condition", e => ControlBehavior.SetCondition(e, c, "logistic_condition")))));
        return panel;
    }
}
