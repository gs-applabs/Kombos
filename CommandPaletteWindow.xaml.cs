using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

using Kombos.Data;
using Kombos.Localization;
using Kombos.Models;
using Kombos.Services;

namespace Kombos
{
    internal class PaletteItem
    {
        public string Id { get; init; } = "";
        public string Shortcut { get; init; } = "";
        public string Label { get; init; } = "";
        public string Category { get; init; } = "";
        public Action Execute { get; init; } = () => { };
        public string AccessibleName => $"{Label} · {Category}"+(Shortcut.Length>0?" · "+Shortcut:"");
    }

    /// <summary>Command Palette (Ctrl+K) - γρήγορη, φιλτραρισμένη αναζήτηση σε εργαλεία/εντολές/ρυθμίσεις σε
    /// ένα ενιαίο popup, ίδιο πνεύμα με το command palette του VS Code / Claude Desktop. Καθαρά τοπικό UI,
    /// μηδενικό κόστος tokens - απλώς εκτελεί ήδη υπάρχουσες ενέργειες του κύριου παραθύρου.</summary>
    public partial class CommandPaletteWindow : Window
    {
        private readonly MainWindow _owner;
        private List<PaletteItem> _allItems = new();
        private bool _executed, _closed, _closing;
        internal static bool CanExecuteSelection(bool closed, bool executed, bool selected, bool repeat) => !closed && !executed && selected && !repeat;
        internal static bool CanDismiss(bool closing, bool closed, bool executed, bool active, bool shuttingDown) =>
            !closing && !closed && !executed && !active && !shuttingDown;

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            // Close can itself trigger native deactivation before OnClosed runs.
            _closing = true;
            base.OnClosing(e);
            if (e.Cancel) _closing = false;
        }

        protected override void OnClosed(EventArgs e) { _closed = true; base.OnClosed(e); }

        private void RequestClose()
        {
            if (_closing || _closed || Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished) return;
            _closing = true;
            Close();
        }

        public CommandPaletteWindow(MainWindow owner)
        {
            InitializeComponent();
            _owner = owner;
            Owner = owner;

            Title = L.CommandPaletteTitle;
            System.Windows.Automation.AutomationProperties.SetName(PaletteSearchBox, L.CommandPaletteQuery);
            System.Windows.Automation.AutomationProperties.SetName(PaletteResultsList, L.CommandPaletteResults);
            PaletteHintText.Text = L.CommandPaletteHint;
            BuildItems();
            RefreshResults("");
            Loaded += (s, e) => PaletteSearchBox.Focus();
        }

        private void BuildItems()
        {
            _allItems = new List<PaletteItem>();

            foreach (var tool in Catalog.Tools)
            {
                var capturedTool = tool;
                _allItems.Add(new PaletteItem { Id = "kombos.tool."+tool.Name, Label = tool.Name, Category = L.CommandPaletteCategoryTool, Execute = () => _owner.ShowDetails(capturedTool) });
            }

            foreach (var command in _owner._pluginHost.SlashCommands.Keys.OrderBy(k => k))
            {
                var capturedCommand = command;
                _allItems.Add(new PaletteItem
                {
                    Id = "kombos.slash."+capturedCommand,
                    Label = capturedCommand,
                    Category = L.CommandPaletteCategoryCommand,
                    Execute = () => { _owner.ChatInputBox.Text = capturedCommand + " "; _owner.ChatInputBox.Focus(); _owner.ChatInputBox.CaretIndex = _owner.ChatInputBox.Text.Length; }
                });
            }

            _allItems.Add(new PaletteItem { Id=ForegroundCommands.Anywhere,Label=L.TrayAnywhere,
                Category=L.CommandPaletteCategoryAction,Execute=()=>_owner.OpenAnywhereBar() });
            _allItems.Add(new PaletteItem { Id = "kombos.lab.open", Shortcut = ForegroundCommands.Display("kombos.lab.open",_owner._disabledForegroundCommands), Label = L.LabTitle, Category = L.CommandPaletteCategoryAction, Execute = () => _owner.OpenLabWindow() });
            _allItems.Add(new PaletteItem { Id = ForegroundCommands.NewChat, Shortcut = ForegroundCommands.Display(ForegroundCommands.NewChat,_owner._disabledForegroundCommands), Label = L.NewChatButton, Category = L.CommandPaletteCategoryAction, Execute = () => _owner.NewChatButton_Click(_owner, new RoutedEventArgs()) });
            _allItems.Add(new PaletteItem { Id = "kombos.settings.agent", Shortcut = ForegroundCommands.Display("kombos.settings.agent",_owner._disabledForegroundCommands), Label = L.SectionAgent, Category = L.CommandPaletteCategoryAction, Execute = () => _owner.OpenAgentSettingsWindow() });
            _allItems.Add(new PaletteItem { Id = ForegroundCommands.Settings, Shortcut = ForegroundCommands.Display(ForegroundCommands.Settings,_owner._disabledForegroundCommands), Label = L.SectionBehavior, Category = L.CommandPaletteCategoryAction, Execute = () => _owner.OpenSettingsWindow("behavior") });
            _allItems.Add(new PaletteItem { Id = "kombos.settings.project", Shortcut = ForegroundCommands.Display("kombos.settings.project",_owner._disabledForegroundCommands), Label = L.SectionProject, Category = L.CommandPaletteCategoryAction, Execute = () => _owner.OpenSettingsWindow("project") });
            _allItems.Add(new PaletteItem { Id = "kombos.settings.plugins", Shortcut = ForegroundCommands.Display("kombos.settings.plugins",_owner._disabledForegroundCommands), Label = L.SectionPlugins, Category = L.CommandPaletteCategoryAction, Execute = () => _owner.OpenSettingsWindow("plugins") });
            _allItems.Add(new PaletteItem { Id = "kombos.settings.appearance", Shortcut = ForegroundCommands.Display("kombos.settings.appearance",_owner._disabledForegroundCommands), Label = L.SectionAppearance, Category = L.CommandPaletteCategoryAction, Execute = () => _owner.AppearanceButton_Click(_owner, new RoutedEventArgs()) });
            _allItems.Add(new PaletteItem { Id = "kombos.theme.toggle", Shortcut = ForegroundCommands.Display("kombos.theme.toggle",_owner._disabledForegroundCommands), Label = L.ThemeToggleLabel, Category = L.CommandPaletteCategoryAction, Execute = () => _owner.ThemeToggleButton_Click(_owner, new RoutedEventArgs()) });
            _allItems.Add(new PaletteItem { Id = "kombos.history.open", Shortcut = ForegroundCommands.Display("kombos.history.open",_owner._disabledForegroundCommands), Label = L.HistoryTitle, Category = L.CommandPaletteCategoryAction, Execute = () => _owner.ProjectsSidebarButton_Click(_owner, new RoutedEventArgs()) });
            _allItems.Add(new PaletteItem { Id = "kombos.artifacts.open", Shortcut = ForegroundCommands.Display("kombos.artifacts.open",_owner._disabledForegroundCommands), Label = L.ArtifactsTitle, Category = L.CommandPaletteCategoryAction, Execute = () => _owner.ArtifactsButton_Click(_owner, new RoutedEventArgs()) });
        }

        private void RefreshResults(string query)
        {
            if (PaletteResultsList is null || PaletteHintText is null) return;
            if (query.Length > 300) { PaletteResultsList.ItemsSource = Array.Empty<PaletteItem>(); PaletteResultsList.SelectedIndex = -1; PaletteHintText.Text = L.CommandPaletteHint + " · 0/0"; return; }
            var matches = PaletteSearch.Find(_allItems, query);
            PaletteResultsList.ItemsSource = matches.Take(60).ToList();
            PaletteResultsList.SelectedIndex = matches.Count > 0 ? 0 : -1;
            if (PaletteResultsList.SelectedItem is not null) PaletteResultsList.ScrollIntoView(PaletteResultsList.SelectedItem);
            PaletteHintText.Text = matches.Count == 0 ? L.CommandPaletteNoResults + " · " + L.CommandPaletteHint :
                L.CommandPaletteHint + $" · {Math.Min(60, matches.Count)}/{matches.Count}";
        }

        private void PaletteSearchBox_TextChanged(object sender, TextChangedEventArgs e) => RefreshResults(PaletteSearchBox.Text);

        private void ExecuteSelected()
        {
            if (!CanExecuteSelection(_closed || _closing, _executed, PaletteResultsList.SelectedItem is PaletteItem, false) || PaletteResultsList.SelectedItem is not PaletteItem item) return;
            _executed = true;
            RequestClose();
            if (!_closed) { _executed = false; return; }
            if (!_owner.Dispatcher.HasShutdownStarted && !_owner.Dispatcher.HasShutdownFinished) item.Execute();
        }

        private void PaletteResultsList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton != MouseButton.Left || e.OriginalSource is not DependencyObject source) return;
            if (ItemsControl.ContainerFromElement(PaletteResultsList, source) is ListBoxItem item && item.IsSelected)
                ExecuteSelected();
        }

        private void CommandPaletteWindow_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (Keyboard.Modifiers != ModifierKeys.None) return;
            switch (e.Key)
            {
                case Key.Escape:
                    e.Handled = true;
                    RequestClose();
                    break;
                case Key.Enter:
                    e.Handled = true;
                    if (!e.IsRepeat) ExecuteSelected();
                    break;
                case Key.Down:
                    e.Handled = true;
                    if (PaletteResultsList.SelectedIndex < PaletteResultsList.Items.Count - 1) PaletteResultsList.SelectedIndex++;
                    if (PaletteResultsList.SelectedItem is not null) PaletteResultsList.ScrollIntoView(PaletteResultsList.SelectedItem);
                    break;
                case Key.Up:
                    e.Handled = true;
                    if (PaletteResultsList.SelectedIndex > 0) PaletteResultsList.SelectedIndex--;
                    if (PaletteResultsList.SelectedItem is not null) PaletteResultsList.ScrollIntoView(PaletteResultsList.SelectedItem);
                    break;
            }
        }

        private void CommandPaletteWindow_Deactivated(object sender, EventArgs e)
        {
            if (!CanDismiss(_closing, _closed, _executed, IsActive,
                Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished)) return;
            // Do not call Close synchronously from the HWND activation callback.
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, new Action(() =>
            {
                if (CanDismiss(_closing, _closed, _executed, IsActive,
                    Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished)) RequestClose();
            }));
        }
    }
}
