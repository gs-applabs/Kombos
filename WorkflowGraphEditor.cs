using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Kombos.Localization;
using Kombos.Services.Lab;

namespace Kombos
{
    // The editor only returns a validated draft. Existing Lab versioning, permissions,
    // checkpoint and execution remain the sole owners of those operations.
    internal sealed class WorkflowGraphEditor : Window
    {
        private WorkflowTemplate _draft;
        public WorkflowTemplate? Result { get; private set; }
        private string? _selected;
        private bool _refreshing;
        private readonly Canvas _canvas = new();
        private readonly StackPanel _dependencies = new(), _arguments = new();
        private readonly Dictionary<string, CheckBox> _links = new();
        private readonly Dictionary<string, TextBox> _values = new();
        private readonly ComboBox _kind = new(), _inputPicker = new(), _inputType = new(), _task = new();
        private readonly TextBox _title = new(), _description = new(), _key = new(), _label = new(), _example = new();
        private readonly TextBlock _stepLabel = new(), _status = new(), _references = new(), _outputType = new();
        private static string T(string el, string en, string fr, string de) => L.PickToolText(el, en, fr, de);

        public WorkflowGraphEditor(Window? owner, WorkflowTemplate template)
        {
            _draft = WorkflowStore.Parse(WorkflowStore.ToJson(template));
            if(owner!=null)Owner = owner;
            Title = T("Γραφικός επεξεργαστής ροής", "Visual workflow editor", "Éditeur visuel de flux", "Visueller Ablaufeditor");
            Width = 1040; Height = 750; MinWidth = 680; MinHeight = 450;
            MaxWidth = SystemParameters.WorkArea.Width;
            MaxHeight = SystemParameters.WorkArea.Height;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            SetResourceReference(BackgroundProperty, "PanelBrush");
            SetResourceReference(ForegroundProperty, "InkBrush");

            var root = new DockPanel { Margin = new Thickness(12) };
            root.SetResourceReference(Panel.BackgroundProperty,"PanelBrush");
            var footer = Stack(_status, Row(
                Action(T("Χρήση επικυρωμένου σχεδίου", "Use validated draft", "Utiliser le brouillon validé", "Validierten Entwurf übernehmen"), Accept),
                new Button { Content = T("Άκυρο", "Cancel", "Annuler", "Abbrechen"), IsCancel = true, Padding = new Thickness(12, 6, 12, 6), Margin = new Thickness(4) }));
            _status.TextWrapping = TextWrapping.Wrap;
            AutomationProperties.SetLiveSetting(_status, AutomationLiveSetting.Polite);
            DockPanel.SetDock(footer, Dock.Bottom); root.Children.Add(footer);
            var header = Stack(
                Label(T("Επίλεξε κόμβο για επεξεργασία. Οι γραμμές δείχνουν πραγματικές εξαρτήσεις.",
                    "Select a node to edit. Lines show actual dependencies.",
                    "Sélectionnez un nœud. Les lignes montrent les dépendances réelles.",
                    "Knoten auswählen. Linien zeigen tatsächliche Abhängigkeiten.")),
                Row(Action(T("Προσθήκη κόμβου", "Add node", "Ajouter un nœud", "Knoten hinzufügen"), AddNode),
                    Action(T("Διαγραφή κόμβου", "Remove node", "Supprimer le nœud", "Knoten löschen"), RemoveNode)));
            DockPanel.SetDock(header, Dock.Top); root.Children.Add(header);

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3, GridUnitType.Star), MinWidth = 260 });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star), MinWidth = 260 });
            var diagram = new ScrollViewer { Content = _canvas, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            AutomationProperties.SetName(diagram, T("Διάγραμμα ροής", "Workflow graph", "Graphe du flux", "Ablaufgraph"));
            _canvas.SetResourceReference(Panel.BackgroundProperty, "PaperBrush");
            grid.Children.Add(diagram);
            var splitter = new GridSplitter { Width = 6, HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch };
            splitter.SetResourceReference(Control.BackgroundProperty, "LineBrush");
            Grid.SetColumn(splitter, 1); grid.Children.Add(splitter);

            _kind.ItemsSource = Enum.GetValues<StepKind>();
            _inputType.ItemsSource = Enum.GetValues<InputType>();
            _task.ItemsSource = RoutingRules.Tasks;
            _task.SelectedItem = _draft.Task; _title.Text = _draft.Title; _description.Text = _draft.Description;
            foreach (var box in new[] { _title, _description, _key, _label, _example })
            {
                box.SetResourceReference(Control.BackgroundProperty, "PaperBrush");
                box.SetResourceReference(Control.ForegroundProperty, "InkBrush");
                box.SetResourceReference(Control.BorderBrushProperty, "LineBrush");
                box.Padding = new Thickness(5);
            }
            _description.AcceptsReturn = true; _description.TextWrapping = TextWrapping.Wrap; _description.MinHeight = 45;
            NameControl(_title, T("Τίτλος", "Title", "Titre", "Titel"));
            NameControl(_description, T("Περιγραφή", "Description", "Description", "Beschreibung"));
            NameControl(_task, T("Εργασία", "Task", "Tâche", "Aufgabe"));
            NameControl(_kind, T("Τύπος κόμβου", "Node type", "Type de nœud", "Knotentyp"));
            NameControl(_inputPicker, T("Είσοδος", "Input", "Entrée", "Eingabe"));
            NameControl(_key, T("Κλειδί", "Key", "Clé", "Schlüssel"));
            NameControl(_label, T("Ετικέτα", "Label", "Libellé", "Beschriftung"));
            NameControl(_example, T("Παράδειγμα", "Example", "Exemple", "Beispiel"));
            NameControl(_inputType, T("Τύπος εισόδου", "Input type", "Type d'entrée", "Eingabetyp"));

            _kind.SelectionChanged += (_, _) => { if (!_refreshing && _kind.SelectedItem is StepKind kind) BuildArguments(kind, CurrentValues()); };
            _inputPicker.SelectionChanged += (_, _) => { if (!_refreshing) LoadInput(); };
            _references.TextWrapping = TextWrapping.Wrap;
            var inputPanel = Stack(Label(T("Είσοδοι", "Inputs", "Entrées", "Eingaben"), true), _inputPicker,
                Row(Action(T("Νέα είσοδος", "New input", "Nouvelle entrée", "Neue Eingabe"), NewInput),
                    Action(T("Διαγραφή εισόδου", "Remove input", "Supprimer l'entrée", "Eingabe löschen"), RemoveInput)),
                Label(T("Κλειδί", "Key", "Clé", "Schlüssel")), _key,
                Label(T("Ετικέτα", "Label", "Libellé", "Beschriftung")), _label,
                Label(T("Τύπος", "Type", "Type", "Typ")), _inputType,
                Label(T("Παράδειγμα", "Example", "Exemple", "Beispiel")), _example,
                Action(T("Εφαρμογή εισόδου", "Apply input", "Appliquer l'entrée", "Eingabe übernehmen"), ApplyInput));
            var inspector = Stack(Label(T("Στοιχεία ροής", "Workflow details", "Détails du flux", "Ablaufdetails"), true),
                Label(T("Τίτλος", "Title", "Titre", "Titel")), _title,
                Label(T("Περιγραφή", "Description", "Description", "Beschreibung")), _description,
                Label(T("Εργασία", "Task", "Tâche", "Aufgabe")), _task,
                inputPanel,
                Label(T("Επιλεγμένος κόμβος", "Selected node", "Nœud sélectionné", "Ausgewählter Knoten"), true),
                _stepLabel, _kind, _outputType,
                Label(T("Εξαρτήσεις", "Dependencies", "Dépendances", "Abhängigkeiten")), _dependencies,
                Label(T("Ορίσματα και αναφορές", "Arguments and references", "Arguments et références", "Argumente und Verweise")),
                _references, _arguments,
                Action(T("Εφαρμογή κόμβου", "Apply node", "Appliquer le nœud", "Knoten übernehmen"), ApplyNode),
                Label(T("Εφάρμοσε πρώτα κάθε αλλαγή κόμβου ή εισόδου. Αποθήκευση ως νέα έκδοση γίνεται στο Lab.",
                    "Apply each node or input change first. Save as a new version in Lab.",
                    "Appliquez chaque modification avant d'enregistrer une nouvelle version dans Lab.",
                    "Knoten- und Eingabeänderungen zuerst übernehmen. Neue Version im Lab speichern.")));
            var scroll = new ScrollViewer { Content = inspector, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(8) };
            Grid.SetColumn(scroll, 2); grid.Children.Add(scroll);
            root.Children.Add(grid); Content = root;

            ReloadInputs();
            SelectNode(_draft.Steps[0].Id);
        }

        // Render the actual existing editor, not a mock illustration. This
        // review path does not show a window, access user data or execute a flow.
        internal static void CaptureReview(WorkflowTemplate template,string theme,string output,int dpi)
        {
            if(theme is not ("Light" or "Dark")||dpi is not (96 or 192))
                throw new ArgumentOutOfRangeException(nameof(theme));
            var editor=new WorkflowGraphEditor(null,template);
            try
            {
                editor.Resources.MergedDictionaries.Add(new ResourceDictionary
                {Source=new Uri("pack://application:,,,/Kombos;component/Themes/"+theme+".xaml",UriKind.Absolute)});
                var root=(FrameworkElement)editor.Content;
                root.Width=1000;root.Height=710;
                root.Measure(new Size(1000,710));root.Arrange(new Rect(0,0,1000,710));root.UpdateLayout();
                var nodes=editor._canvas.Children.OfType<Button>().ToList();
                var edges=editor._canvas.Children.OfType<Polyline>().Count();
                if(nodes.Count!=template.Steps.Count||edges!=template.Steps.Sum(step=>step.After.Length)||
                    nodes.Any(node=>node.ActualWidth<=0||node.ActualHeight<=0||string.IsNullOrWhiteSpace(AutomationProperties.GetName(node))))
                    throw new InvalidOperationException("Workflow graph node or dependency layout mismatch.");
                if(!editor._outputType.Text.Contains(WorkflowEngine.OutputType(template.Steps[0]).ToString(),StringComparison.Ordinal))
                    throw new InvalidOperationException("Workflow output type missing from inspector.");
                var bitmap=new System.Windows.Media.Imaging.RenderTargetBitmap(1000*dpi/96,710*dpi/96,dpi,dpi,PixelFormats.Pbgra32);
                bitmap.Render(root);
                var encoder=new System.Windows.Media.Imaging.PngBitmapEncoder();
                encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
                using var stream=System.IO.File.Create(output);encoder.Save(stream);
            }
            finally{editor.Close();}
        }

        private static void NameControl(DependencyObject control, string name) => AutomationProperties.SetName(control, name);
        private static TextBlock Label(string text, bool strong = false) => new()
        { Text = text, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 3), FontWeight = strong ? FontWeights.SemiBold : FontWeights.Normal };
        private static StackPanel Stack(params UIElement[] elements)
        {
            var result = new StackPanel(); foreach (var element in elements) result.Children.Add(element); return result;
        }
        private static WrapPanel Row(params UIElement[] elements)
        {
            var result = new WrapPanel(); foreach (var element in elements) result.Children.Add(element); return result;
        }
        private Button Action(string text, Action action)
        {
            var button = new Button { Content = text, Padding = new Thickness(10, 5, 10, 5), Margin = new Thickness(2, 4, 4, 4) };
            button.Click += (_, _) => { try { action(); } catch (Exception ex) { _status.Text = ex.Message; } };
            return button;
        }

        private void DrawGraph()
        {
            _canvas.Children.Clear();
            var layers = WorkflowGraphDraft.Layers(_draft);
            var positions = new Dictionary<string, Point>();
            foreach (var group in WorkflowEngine.Order(_draft).GroupBy(step => layers[step.Id]))
            {
                int row = 0;
                foreach (var step in group) positions[step.Id] = new Point(18 + group.Key * 208, 18 + row++ * 94);
            }
            _canvas.Width = positions.Values.Max(p => p.X) + 188;
            _canvas.Height = positions.Values.Max(p => p.Y) + 90;

            foreach (var step in _draft.Steps)
            {
                var end = positions[step.Id];
                foreach (var parent in step.After)
                {
                    var start = positions[parent];
                    var a = new Point(start.X + 168, start.Y + 32);
                    var b = new Point(end.X, end.Y + 32);
                    var middle = (a.X + b.X) / 2;
                    var edge = new Polyline { Points = new PointCollection { a, new Point(middle, a.Y), new Point(middle, b.Y), b },
                        StrokeThickness = 1.5, IsHitTestVisible = false };
                    edge.SetResourceReference(Shape.StrokeProperty, "InkSoftBrush");
                    _canvas.Children.Add(edge);
                    var arrow = new Polygon { Points = new PointCollection { b, new Point(b.X - 7, b.Y - 4), new Point(b.X - 7, b.Y + 4) }, IsHitTestVisible = false };
                    arrow.SetResourceReference(Shape.FillProperty, "InkSoftBrush"); _canvas.Children.Add(arrow);
                }
            }
            foreach (var step in WorkflowEngine.Order(_draft))
            {
                var position = positions[step.Id];
                var node = new Button { Width = 168, Height = 64, Padding = new Thickness(6),
                    Content = Stack(new TextBlock { Text = step.Id, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis },
                        new TextBlock { Text = step.Kind.ToString(), TextTrimming = TextTrimming.CharacterEllipsis }),
                    BorderThickness = new Thickness(step.Id == _selected ? 3 : 1),
                    ToolTip = $"{step.Id} · {step.Kind} → {WorkflowEngine.OutputType(step)}" };
                node.SetResourceReference(Control.BackgroundProperty, "PanelBrush");
                node.SetResourceReference(Control.ForegroundProperty, "InkBrush");
                node.SetResourceReference(Control.BorderBrushProperty, step.Id == _selected ? "InkBrush" : "LineBrush");
                NameControl(node, $"{step.Id}, {step.Kind}, {string.Join(", ", step.After)}");
                node.Click += (_, _) => SelectNode(step.Id);
                Canvas.SetLeft(node, position.X); Canvas.SetTop(node, position.Y); _canvas.Children.Add(node);
            }
        }

        private Dictionary<string, string> CurrentValues() => _values.ToDictionary(v => v.Key, v => v.Value.Text);
        private void BuildArguments(StepKind kind, Dictionary<string, string> values)
        {
            _arguments.Children.Clear(); _values.Clear();
            _outputType.Text = T("Τύπος εξόδου: ","Output type: ","Type de sortie : ","Ausgabetyp: ")+
                WorkflowEngine.OutputType(new WorkflowStep("preview",kind,Array.Empty<string>(),values));
            foreach (var key in WorkflowStore.ArgumentKeys(kind))
            {
                var box = new TextBox { Text = values.GetValueOrDefault(key, ""), AcceptsReturn = true, TextWrapping = TextWrapping.Wrap,
                    MinHeight = 30, MaxHeight = 140, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(5) };
                box.SetResourceReference(Control.BackgroundProperty, "PaperBrush");
                box.SetResourceReference(Control.ForegroundProperty, "InkBrush");
                box.SetResourceReference(Control.BorderBrushProperty, "LineBrush");
                NameControl(box, key); _values[key] = box;
                _arguments.Children.Add(Label(key)); _arguments.Children.Add(box);
                if(kind==StepKind.Inventory&&key=="details")box.TextChanged+=(_,_)=>
                    _outputType.Text=T("Τύπος εξόδου: ","Output type: ","Type de sortie : ","Ausgabetyp: ")+
                        WorkflowEngine.OutputType(new WorkflowStep("preview",kind,Array.Empty<string>(),CurrentValues()));
            }
        }

        private void UpdateReferences()
        {
            _references.Text = string.Join("  ", _draft.Inputs.Select(i => "{{input." + i.Key + "}}").Concat(
                _draft.Steps.Where(s => s.Id != _selected).Select(s => "{{step." + s.Id + "}}")));
        }

        private void SelectNode(string id)
        {
            _selected = id;
            var step = _draft.Steps.Single(s => s.Id == id);
            _stepLabel.Text = step.Id;
            _refreshing = true;
            _kind.SelectedItem = step.Kind;
            _dependencies.Children.Clear(); _links.Clear();
            foreach (var candidate in _draft.Steps.Where(s => s.Id != id))
            {
                var box = new CheckBox { Content = candidate.Id, IsChecked = step.After.Contains(candidate.Id), Margin = new Thickness(0, 2, 0, 2) };
                box.SetResourceReference(Control.ForegroundProperty, "InkBrush");
                _links[candidate.Id] = box; _dependencies.Children.Add(box);
            }
            BuildArguments(step.Kind, step.Args);
            _refreshing = false;
            UpdateReferences(); DrawGraph();
        }

        private void ApplyNode()
        {
            if (_selected == null || _kind.SelectedItem is not StepKind kind) return;
            var selected = _selected;
            _draft = WorkflowGraphDraft.SetStep(_draft, new WorkflowStep(selected, kind,
                _links.Where(pair => pair.Value.IsChecked == true).Select(pair => pair.Key).ToArray(), CurrentValues()));
            SelectNode(selected);
            _status.Text = T("Ο κόμβος επικυρώθηκε.", "Node validated.", "Nœud validé.", "Knoten validiert.");
        }

        private void AddNode()
        {
            _draft = WorkflowGraphDraft.AddStep(_draft);
            SelectNode(_draft.Steps.Last().Id);
        }

        private void RemoveNode()
        {
            if (_selected == null) return;
            _draft = WorkflowGraphDraft.RemoveStep(_draft, _selected);
            SelectNode(_draft.Steps[0].Id);
        }

        private void ReloadInputs(string? key = null)
        {
            _refreshing = true; _inputPicker.ItemsSource = _draft.Inputs.Select(i => i.Key).ToArray();
            _inputPicker.SelectedItem = key;
            _refreshing = false;
            if (_inputPicker.SelectedItem == null && _draft.Inputs.Count > 0) _inputPicker.SelectedIndex = 0;
            LoadInput(); UpdateReferences();
        }

        private void LoadInput()
        {
            if (_inputPicker.SelectedItem is not string key) { ClearInput(); return; }
            var input = _draft.Inputs.Single(i => i.Key == key);
            _key.IsReadOnly = true; _key.Text = input.Key; _label.Text = input.Label;
            _inputType.SelectedItem = input.Type; _example.Text = input.Example;
        }

        private void ClearInput()
        {
            _key.IsReadOnly = false; _key.Clear(); _label.Clear(); _example.Clear(); _inputType.SelectedItem = InputType.Text;
        }

        private void NewInput() { _inputPicker.SelectedIndex = -1; ClearInput(); }

        private void ApplyInput()
        {
            if (_inputType.SelectedItem is not InputType type) return;
            if (!_key.IsReadOnly && _draft.Inputs.Any(i => i.Key == _key.Text.Trim()))
                throw new InvalidOperationException("Input identifier already exists.");
            _draft = WorkflowGraphDraft.SetInput(_draft, new WorkflowInput(_key.Text.Trim(), _label.Text.Trim(), type, _example.Text));
            ReloadInputs(_key.Text.Trim());
            _status.Text = T("Η είσοδος επικυρώθηκε.", "Input validated.", "Entrée validée.", "Eingabe validiert.");
        }

        private void RemoveInput()
        {
            if (_inputPicker.SelectedItem is not string key) return;
            _draft = WorkflowGraphDraft.RemoveInput(_draft, key);
            ReloadInputs();
        }

        private void Accept()
        {
            // Validate current node fields too, so no unapplied node edits are silently lost.
            ApplyNode();
            if (_key.IsReadOnly || _key.Text.Trim().Length > 0) ApplyInput();
            Result = WorkflowStore.Parse(WorkflowStore.ToJson(_draft with
                { Title = _title.Text.Trim(), Description = _description.Text, Task = (string)_task.SelectedItem }));
            DialogResult = true;
        }
    }
}
