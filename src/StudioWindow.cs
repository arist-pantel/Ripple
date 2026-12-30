using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace Ripple
{
    internal sealed class StudioWindow : Window
    {
        private readonly StudioSettings draft;
        private readonly Action<StudioSettings> apply;
        private readonly Func<string> audioStatus;
        private readonly StackPanel templates = new StackPanel(), rack = new StackPanel(), inspector = new StackPanel();
        private readonly TextBlock hint, status;
        private readonly StudioPreview preview;
        private readonly Button visualTab, transitionTab, playButton;
        private readonly DispatcherTimer timer;
        private readonly CheckBox reactive;
        private bool transitions, changing, dirty, audioApplied;
        private int selected = -1;
        private string chosen;
        private static readonly Brush BackgroundInk = Ink("101721"), PanelInk = Ink("1A2532"),
            TextInk = Ink("F1F6FA"), Muted = Ink("A5B5C4"), Edge = Ink("304153"), Accent = Ink("77DCEB");

        private AnimationTemplate Current { get { return transitions ? draft.Transition : draft.Visual; } }
        private List<AnimationTemplate> Saved { get { return transitions ? draft.TransitionTemplates : draft.VisualTemplates; } }
        private static Brush Ink(string hex) { return new SolidColorBrush(Palette.Hex(hex)); }
        private static Thickness Pad(double n) { return new Thickness(n); }

        internal StudioWindow(StudioSettings settings, Action<StudioSettings> applySettings, Func<string> readAudioStatus)
        {
            draft = settings; apply = applySettings; audioStatus = readAudioStatus;
            audioApplied = settings.Visual.Reactive;
            Title = "Ripple Studio"; Width = 1130; Height = 735; MinWidth = 920; MinHeight = 640;
            WindowStartupLocation = WindowStartupLocation.CenterScreen; Background = BackgroundInk; Foreground = TextInk;
            FontFamily = new FontFamily("Segoe UI"); FontSize = 13;
            StudioTheme.Apply(this);
            var shell = new DockPanel { Margin = Pad(20), LastChildFill = true, Background = BackgroundInk }; Content = shell;

            var header = new DockPanel { Margin = new Thickness(4, 0, 4, 17), LastChildFill = true };
            var brand = new StackPanel { Orientation = Orientation.Horizontal };
            var mark = new Border { Width = 42, Height = 42, CornerRadius = new CornerRadius(12), Background = Ink("1D3A4B"),
                Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
            mark.Child = new System.Windows.Shapes.Path {
                Data = Geometry.Parse("M2,15 C8,15 7,7 13,7 S18,18 24,18 S29,10 34,10"),
                Stroke = Accent, StrokeThickness = 2.8, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                Stretch = Stretch.Uniform, Margin = Pad(8)
            };
            brand.Children.Add(mark);
            var brandText = new StackPanel(); brandText.Children.Add(Heading("Ripple Studio", 25));
            brandText.Children.Add(Label("Make every beat yours", 12)); brand.Children.Add(brandText);
            DockPanel.SetDock(brand, Dock.Left); header.Children.Add(brand);
            var tabs = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            visualTab = Btn("Visualiser", () => Switch(false)); transitionTab = Btn("Track transitions", () => Switch(true));
            foreach (var tab in new[] { visualTab, transitionTab }) { tab.Padding = new Thickness(16, 9, 16, 9); tab.MinHeight = 38; tabs.Children.Add(tab); }
            header.Children.Add(tabs); DockPanel.SetDock(header, Dock.Top); shell.Children.Add(header);

            var footer = new DockPanel { Margin = new Thickness(0, 15, 0, 0), LastChildFill = true };
            var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            actions.Children.Add(Btn("Reset tab", Reset)); actions.Children.Add(Btn("Save template", SaveTemplate));
            var applyButton = Btn("Apply to Ripple", Apply); applyButton.Background = Accent; applyButton.Foreground = Ink("10252E");
            applyButton.BorderBrush = Accent; applyButton.FontWeight = FontWeights.SemiBold; applyButton.Padding = new Thickness(17, 8, 17, 8);
            actions.Children.Add(applyButton);
            DockPanel.SetDock(actions, Dock.Right); footer.Children.Add(actions);
            status = Label("Changes are previewed here until you apply.", 12); status.VerticalAlignment = VerticalAlignment.Center; footer.Children.Add(status);
            DockPanel.SetDock(footer, Dock.Bottom); shell.Children.Add(footer);

            var body = new Grid();
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(225) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 280 });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(330) });
            shell.Children.Add(body);

            var left = new StackPanel(); left.Children.Add(Heading("Preset library", 18)); left.Children.Add(Label("Choose a starting style.", 12));
            left.Children.Add(templates); var leftPanel = Card(Scroll(left)); Grid.SetColumn(leftPanel, 0); body.Children.Add(leftPanel);

            var middle = new DockPanel { LastChildFill = true };
            var top = new StackPanel(); top.Children.Add(Heading("Live preview", 20));
            hint = Label("Synthetic preview (no audio capture)", 12); top.Children.Add(hint);
            DockPanel.SetDock(top, Dock.Top); middle.Children.Add(top);
            var controls = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };
            playButton = Btn("Pause preview", () => { preview.Toggle(); playButton.Content = preview.Running ? "Pause preview" : "Play preview"; });
            controls.Children.Add(playButton);
            controls.Children.Add(Btn("Preview track change", () => preview.StartChange()));
            var lowPower = Check("Low-performance mode (fewer effects, lower refresh rate)", draft.LowPower);
            lowPower.Checked += (o, e) => { draft.LowPower = true; Changed(); }; lowPower.Unchecked += (o, e) => { draft.LowPower = false; Changed(); };
            controls.Children.Add(lowPower);
            reactive = Check("React to real system audio", draft.Visual.Reactive);
            reactive.Checked += (o, e) => { if (!changing) { draft.Visual.Reactive = true; Changed(); } };
            reactive.Unchecked += (o, e) => { if (!changing) { draft.Visual.Reactive = false; Changed(); } };
            controls.Children.Add(reactive);
            controls.Children.Add(Label("Optional: reads the default speaker output (including other apps) while Ripple is visible and Spotify plays. No microphone, recordings or uploads.", 11));
            DockPanel.SetDock(controls, Dock.Bottom); middle.Children.Add(controls);
            preview = new StudioPreview(draft);
            middle.Children.Add(new Border {
                Background = new LinearGradientBrush(Palette.Hex("0D1621"), Palette.Hex("1D3445"), 65),
                BorderBrush = Ink("304759"), BorderThickness = Pad(1), CornerRadius = new CornerRadius(14),
                Margin = new Thickness(0, 12, 0, 0), Child = preview
            });
            var middlePanel = Card(middle); Grid.SetColumn(middlePanel, 1); body.Children.Add(middlePanel);

            var right = new StackPanel(); right.Children.Add(Heading("Effects rack", 18)); right.Children.Add(Label("Toggle, reorder or remove layers.", 12));
            right.Children.Add(rack); right.Children.Add(inspector);
            var rightPanel = Card(Scroll(right)); Grid.SetColumn(rightPanel, 2); body.Children.Add(rightPanel);
            timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
            timer.Tick += (o, e) =>
            {
                timer.Interval = TimeSpan.FromMilliseconds(draft.LowPower ? 80 : 40);
                preview.Tick();
                hint.Text = transitions ? "Preview transitions between sample tracks" : "Synthetic preview • Live audio: " + audioStatus();
            };
            timer.Start(); Closed += (o, e) => timer.Stop();
            Closing += (o, e) =>
            {
                if (dirty && !Confirm("Discard changes?", "Your unapplied edits will be lost.", "Discard", "Keep editing"))
                    e.Cancel = true;
            };
            Switch(false);
        }

        internal void CloseForExit() { dirty = false; Close(); }

        private void Switch(bool transition)
        {
            transitions = transition; selected = -1; chosen = Current.Name;
            visualTab.Background = transitions ? PanelInk : Ink("214759");
            transitionTab.Background = transitions ? Ink("214759") : PanelInk;
            visualTab.BorderBrush = transitions ? Edge : Accent; transitionTab.BorderBrush = transitions ? Accent : Edge;
            reactive.Visibility = transitions ? Visibility.Collapsed : Visibility.Visible;
            changing = true; reactive.IsChecked = draft.Visual.Reactive; changing = false;
            RefreshTemplates(); RefreshRack();
            if (transitions) preview.StartChange(); else preview.StopChange();
        }
        private void Changed()
        {
            dirty = true; status.Text = "Unsaved changes • Apply to update the widget";
            preview.InvalidateVisual();
        }
        private void RefreshTemplates()
        {
            templates.Children.Clear();
            foreach (var t in StudioSettings.Presets(transitions)) AddTemplateRow(t, false);
            if (Saved.Count > 0) templates.Children.Add(Heading("My templates", 14));
            foreach (var t in Saved) AddTemplateRow(t, true);
        }
        private void AddTemplateRow(AnimationTemplate template, bool custom)
        {
            var row = new DockPanel { Margin = new Thickness(0, 6, 0, 0) };
            if (custom)
            {
                var del = Btn("×", () =>
                {
                    if (!Confirm("Remove template?", "Remove '" + template.Name + "' from your saved templates?", "Remove", "Cancel")) return;
                    Saved.Remove(template); Changed(); RefreshTemplates();
                });
                DockPanel.SetDock(del, Dock.Right); row.Children.Add(del);
            }
            var content = new StackPanel();
            content.Children.Add(new TemplateThumbnail(template, transitions) { Height = 52, Margin = new Thickness(0, 3, 0, 5) });
            content.Children.Add(Heading(template.Name, 14));
            content.Children.Add(Label(template.Effects.Count + " layers" + (template.Reactive ? " • Audio reactive" : ""), 11));
            var button = Btn("", () =>
            {
                if (transitions) draft.Transition = template.Copy(); else draft.Visual = template.Copy();
                chosen = template.Name; selected = -1; changing = true; reactive.IsChecked = draft.Visual.Reactive; changing = false;
                Changed(); RefreshTemplates(); RefreshRack();
                if (transitions) preview.StartChange();
            });
            button.Content = content; button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            button.Background = chosen == template.Name ? Ink("224454") : BackgroundInk;
            button.BorderBrush = chosen == template.Name ? Accent : Edge; button.Padding = new Thickness(10, 7, 10, 7);
            row.Children.Add(button); templates.Children.Add(row);
        }
        private void RefreshRack()
        {
            rack.Children.Clear();
            for (int i = 0; i < Current.Effects.Count; i++)
            {
                int index = i; var effect = Current.Effects[i];
                var row = new DockPanel { Margin = new Thickness(0, 5, 0, 0) };
                var remove = Btn("×", () => { Current.Effects.RemoveAt(index); selected = -1; Changed(); RefreshRack(); });
                var down = Btn("↓", () => Move(index, 1)); down.IsEnabled = i + 1 < Current.Effects.Count;
                var up = Btn("↑", () => Move(index, -1)); up.IsEnabled = i > 0;
                remove.ToolTip = "Remove " + effect.Kind; up.ToolTip = "Move up"; down.ToolTip = "Move down";
                System.Windows.Automation.AutomationProperties.SetName(remove, "Remove " + effect.Kind);
                System.Windows.Automation.AutomationProperties.SetName(up, "Move " + effect.Kind + " up");
                System.Windows.Automation.AutomationProperties.SetName(down, "Move " + effect.Kind + " down");
                foreach (var button in new[] { remove, down, up })
                {
                    button.Width = 26; button.MinHeight = 28; button.Padding = new Thickness(3);
                    button.BorderThickness = new Thickness(0); button.Background = Brushes.Transparent; button.Foreground = Muted;
                    DockPanel.SetDock(button, Dock.Right); row.Children.Add(button);
                }
                var enabled = Check("", effect.Enabled);
                enabled.ToolTip = "Enable " + effect.Kind; DockPanel.SetDock(enabled, Dock.Left); row.Children.Add(enabled);
                enabled.Checked += (o, e) => { effect.Enabled = true; Changed(); };
                enabled.Unchecked += (o, e) => { effect.Enabled = false; Changed(); };
                var choose = Btn(effect.Kind, () => { selected = index; RefreshRack(); });
                choose.Background = Brushes.Transparent; choose.BorderThickness = new Thickness(0);
                choose.HorizontalContentAlignment = HorizontalAlignment.Left; choose.Padding = new Thickness(5, 6, 3, 6);
                choose.FontWeight = i == selected ? FontWeights.SemiBold : FontWeights.Normal;
                row.Children.Add(choose);
                rack.Children.Add(new Border { Background = i == selected ? Ink("233D4C") : BackgroundInk,
                    BorderBrush = i == selected ? Accent : Edge, BorderThickness = Pad(1), CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(5, 2, 3, 2), Margin = new Thickness(0, 6, 0, 0), Child = row });
            }
            var addRow = new DockPanel { Margin = new Thickness(0, 10, 0, 3) };
            var list = new ComboBox { ItemsSource = transitions ? StudioSettings.TransitionKinds : StudioSettings.VisualKinds, SelectedIndex = 0,
                Margin = new Thickness(0, 0, 5, 0), VerticalContentAlignment = VerticalAlignment.Center };
            var add = Btn("+ Add", () =>
            {
                if (Current.Effects.Count >= 12) { status.Text = "Maximum 12 layers per template."; return; }
                Current.Effects.Add(Ripple.Effect.Of((string)list.SelectedItem)); selected = Current.Effects.Count - 1; Changed(); RefreshRack();
            });
            add.IsEnabled = Current.Effects.Count < 12;
            DockPanel.SetDock(add, Dock.Right); addRow.Children.Add(add); addRow.Children.Add(list); rack.Children.Add(addRow);
            RefreshInspector();
        }
        private void Move(int index, int delta)
        {
            int target = index + delta; if (target < 0 || target >= Current.Effects.Count) return;
            var effect = Current.Effects[index]; Current.Effects.RemoveAt(index); Current.Effects.Insert(target, effect);
            selected = target; Changed(); RefreshRack();
        }
        private void RefreshInspector()
        {
            inspector.Children.Clear();
            if (transitions)
            {
                inspector.Children.Add(Heading("Transition timing", 16));
                SliderField(inspector, "Duration (seconds)", .15, 3, Current.Duration, v => Current.Duration = v, .05);
                var easing = new ComboBox { ItemsSource = new[] { "Linear", "Ease in out", "Ease out" }, SelectedItem = Current.Easing, Margin = new Thickness(0, 4, 0, 8) };
                easing.SelectionChanged += (o, e) => { Current.Easing = (string)easing.SelectedItem; Changed(); };
                inspector.Children.Add(Label("Easing", 12)); inspector.Children.Add(easing);
            }
            if (selected < 0 || selected >= Current.Effects.Count)
            { inspector.Children.Add(Label("Select a layer to edit its settings.", 12)); return; }
            var effect = Current.Effects[selected]; inspector.Children.Add(Heading(effect.Kind, 16));
            if (effect.Kind == "Artwork crossfade" || effect.Kind == "Artwork slide" || effect.Kind == "Dissolve" || effect.Kind == "Accent morph")
            { inspector.Children.Add(Label("Uses the transition duration and easing above.", 12)); return; }
            SliderField(inspector, "Strength", 0, 1, effect.Strength, v => effect.Strength = v, .05);
            SliderField(inspector, "Opacity", 0, 1, effect.Opacity, v => effect.Opacity = v, .05);
            if (new[] { "Original ribbon", "Wave lines", "Spectrum", "Particles", "Ripple sweep" }.Contains(effect.Kind))
            {
                SliderField(inspector, "Count", 1, 24, effect.Count, v => effect.Count = (int)Math.Round(v), 1);
                SliderField(inspector, "Thickness", .5, 6, effect.Thickness, v => effect.Thickness = v, .25);
            }
            if ((!transitions && effect.Kind != "Spectrum" && !(effect.Kind == "Beat pulse" && draft.Visual.Reactive)) || effect.Kind == "Particles")
                SliderField(inspector, "Speed", .25, 2, effect.Speed, v => effect.Speed = v, .05);
            if (effect.Kind == "Soft flash") inspector.Children.Add(Label("Gentle, low-frequency accent only; not a bright strobe.", 11));
        }
        private void SliderField(Panel host, string label, double min, double max, double value, Action<double> change, double step)
        {
            var row = new DockPanel { Margin = new Thickness(0, 6, 0, 2) };
            var number = Label(value.ToString("0.##"), 12); number.Foreground = Accent; number.FontWeight = FontWeights.SemiBold;
            DockPanel.SetDock(number, Dock.Right); row.Children.Add(number); row.Children.Add(Label(label, 12));
            var slider = new Slider { Minimum = min, Maximum = max, Value = value, TickFrequency = step, IsSnapToTickEnabled = true,
                IsMoveToPointEnabled = true, Margin = new Thickness(0, 0, 0, 5) };
            System.Windows.Automation.AutomationProperties.SetName(slider, label);
            slider.ValueChanged += (o, e) => { number.Text = e.NewValue.ToString("0.##"); change(e.NewValue); Changed(); };
            host.Children.Add(row); host.Children.Add(slider);
        }
        private void Reset()
        {
            if (transitions) draft.Transition = StudioSettings.Presets(true)[0]; else draft.Visual = StudioSettings.Presets(false)[0];
            Changed(); Switch(transitions);
        }
        private void SaveTemplate()
        {
            var dialog = CreateDialog("Save template");
            var panel = new StackPanel { Margin = Pad(22) };
            panel.Children.Add(Heading("Name your template", 20));
            panel.Children.Add(Label("Find it in your preset library after you apply.", 12));
            string suggestion = Current.Name == "Original" ? "My template" : Current.Name + " custom";
            var name = new TextBox { Text = suggestion.Substring(0, Math.Min(40, suggestion.Length)), MaxLength = 40,
                Margin = new Thickness(0, 8, 0, 12), MinHeight = 36 };
            panel.Children.Add(name);
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var cancel = Btn("Cancel", () => dialog.DialogResult = false); cancel.IsCancel = true;
            var save = Primary("Save", () => { if (!String.IsNullOrWhiteSpace(name.Text)) dialog.DialogResult = true; }); save.IsDefault = true;
            buttons.Children.Add(cancel); buttons.Children.Add(save); panel.Children.Add(buttons); dialog.Content = panel;
            dialog.Loaded += (o, e) => { name.Focus(); name.SelectAll(); };
            if (dialog.ShowDialog() != true) return;
            string title = name.Text.Trim();
            if (StudioSettings.Presets(transitions).Any(t => String.Equals(t.Name, title, StringComparison.OrdinalIgnoreCase)))
            { status.Text = "Choose a name distinct from the built-in presets."; return; }
            var old = Saved.FirstOrDefault(t => String.Equals(t.Name, title, StringComparison.OrdinalIgnoreCase));
            if (old != null)
            {
                if (!Confirm("Replace template?", "A template named '" + title + "' already exists.", "Replace", "Cancel")) return;
                Saved.Remove(old);
            }
            else if (Saved.Count >= 40) { status.Text = "Remove a template before saving another."; return; }
            var copy = Current.Copy(); copy.Name = title; Saved.Add(copy); Current.Name = title; chosen = title;
            Changed(); RefreshTemplates(); status.Text = "Template saved in draft. Apply to keep it.";
        }
        private void Apply()
        {
            // Selecting a reactive template alone does not grant system-output capture.
            if (draft.Visual.Reactive && !audioApplied)
            {
                bool choice = Confirm("Enable audio-reactive effects?",
                    "Ripple will analyse the default speaker output while Spotify plays and the widget is visible. Other apps playing through the same output may influence effects. No microphone, recordings or uploads.",
                    "Enable", "Use procedural");
                if (!choice)
                {
                    draft.Visual.Reactive = false;
                    changing = true; reactive.IsChecked = false; changing = false;
                }
            }
            try
            {
                apply(draft); audioApplied = draft.Visual.Reactive; dirty = false;
                status.Text = "Applied • Your settings are saved.";
            }
            catch (Exception error) { Confirm("Could not apply settings", error.Message, "Dismiss", "Close"); }
        }

        private Window CreateDialog(string title)
        {
            var dialog = new Window { Title = title, Owner = this, Width = 440, SizeToContent = SizeToContent.Height,
                ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false,
                Background = BackgroundInk, Foreground = TextInk, FontFamily = FontFamily, FontSize = FontSize };
            StudioTheme.Apply(dialog);
            return dialog;
        }
        private static Button Primary(string text, Action action)
        {
            var button = Btn(text, action);
            button.Background = Accent; button.BorderBrush = Accent; button.Foreground = Ink("10252E");
            button.FontWeight = FontWeights.SemiBold;
            return button;
        }
        private bool Confirm(string title, string detail, string yes, string no)
        {
            var dialog = CreateDialog(title);
            var panel = new StackPanel { Margin = Pad(22) };
            panel.Children.Add(Heading(title, 20)); panel.Children.Add(Label(detail, 13));
            var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 18, 0, 0) };
            var negative = Btn(no, () => dialog.DialogResult = false); negative.IsCancel = true; negative.IsDefault = true;
            actions.Children.Add(negative); actions.Children.Add(Primary(yes, () => dialog.DialogResult = true));
            panel.Children.Add(actions); dialog.Content = panel;
            return dialog.ShowDialog() == true;
        }

        private static Border Card(UIElement child)
        { return new Border { Background = PanelInk, BorderBrush = Edge, BorderThickness = Pad(1), CornerRadius = new CornerRadius(13), Padding = Pad(14), Margin = new Thickness(4), Child = child }; }
        private ScrollViewer Scroll(UIElement child)
        { return new ScrollViewer { Style = (Style)FindResource("StudioScroll"), VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Content = child }; }
        private static TextBlock Heading(string text, double size)
        { return new TextBlock { Text = text, FontSize = size, FontWeight = FontWeights.SemiBold, Foreground = TextInk, Margin = new Thickness(0, 3, 0, 5) }; }
        private static TextBlock Label(string text, double size)
        { return new TextBlock { Text = text, FontSize = size, Foreground = Muted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 4) }; }
        private static Button Btn(string label, Action click)
        {
            var button = new Button { Content = label, Foreground = TextInk, Background = BackgroundInk, BorderBrush = Edge,
                Padding = new Thickness(11, 6, 11, 6), Margin = new Thickness(3), MinHeight = 32 };
            button.Click += (o, e) => click(); return button;
        }
        private static CheckBox Check(string text, bool value)
        { return new CheckBox { Content = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, Foreground = TextInk }, IsChecked = value, Foreground = TextInk, Margin = new Thickness(0, 5, 0, 5), VerticalContentAlignment = VerticalAlignment.Center }; }
    }
}
