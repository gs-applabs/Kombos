using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

using Kombos.Localization;
using Kombos.Services;
using Kombos.Services.Lab;

namespace Kombos
{
    /// <summary>Το "Εργαστήριο" του Κόμβου: ροές εργασίας, έρευνα με παραπομπές, πάροχοι (δρομολόγηση και
    /// αξιολόγηση), εξουσιοδοτημένοι πελάτες της πύλης και μνήμη. Μόνο οθόνη· η λογική ζει στο Services.</summary>
    internal sealed class LabWindow : Window
    {
        private readonly MainWindow _owner;
        private readonly CancellationTokenSource _closing = new();
        // One workflow transaction per process, including a window reopened during cancellation.
        private static readonly SemaphoreSlim WorkflowGate = new(1, 1);
        private static readonly SemaphoreSlim EvaluationGate = new(1, 1);
        private static string T(string el, string en, string fr, string de) => L.PickToolText(el, en, fr, de);
        private static string RunsRoot => Path.Combine(AppPaths.Root, "workflow-runs");

        public LabWindow(MainWindow owner)
        {
            _owner = owner;
            Owner = owner;
            Title = T("Εργαστήριο Κόμβου", "Kombos Lab", "Atelier Kombos", "Kombos-Werkstatt");
            Width = 860; Height = 640; MinWidth = 640; MinHeight = 440;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            SetResourceReference(BackgroundProperty, "PanelBrush");
            SetResourceReference(ForegroundProperty, "InkBrush");

            var tabs = new TabControl { Margin = new Thickness(8), Background = System.Windows.Media.Brushes.Transparent };
            tabs.Items.Add(Tab("lab.workflows", T("Ροές εργασίας", "Workflows", "Flux de travail", "Abläufe"), BuildWorkflows()));
            tabs.Items.Add(Tab("lab.research", T("Έρευνα", "Research", "Recherche", "Recherche"), BuildResearch()));
            tabs.Items.Add(Tab("lab.providers", T("Πάροχοι", "Providers", "Fournisseurs", "Anbieter"), BuildProviders()));
            tabs.Items.Add(Tab("lab.clients", T("Πελάτες πύλης", "Gateway clients", "Clients de la passerelle", "Gateway-Clients"), BuildClients()));
            tabs.Items.Add(Tab("lab.memory", T("Μνήμη", "Memory", "Mémoire", "Speicher"), BuildMemory()));
            Content = tabs;
            Closed += (_, _) => _closing.Cancel();
        }

        // ---------- κοινά ----------

        private static TabItem Tab(string id, string header, UIElement content)
        {
            var item = new TabItem { Header = header, Content = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = content, Padding = new Thickness(10) } };
            AutomationProperties.SetAutomationId(item, id);
            return item;
        }

        private TextBlock Label(string text, bool strong = false)
        {
            var block = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 3), FontWeight = strong ? FontWeights.SemiBold : FontWeights.Normal };
            block.SetResourceReference(TextBlock.ForegroundProperty, "InkBrush");
            return block;
        }

        private TextBox Box(string name, int lines = 1, bool readOnly = false, string text = "")
        {
            var box = new TextBox
            {
                Text = text, IsReadOnly = readOnly, Padding = new Thickness(6, 4, 6, 4),
                AcceptsReturn = lines > 1, TextWrapping = lines > 1 ? TextWrapping.Wrap : TextWrapping.NoWrap,
                MinHeight = lines > 1 ? lines * 18 : 0, MaxHeight = lines > 1 ? 360 : double.PositiveInfinity,
                VerticalScrollBarVisibility = lines > 1 ? ScrollBarVisibility.Auto : ScrollBarVisibility.Hidden,
            };
            box.SetResourceReference(Control.BackgroundProperty, "PaperBrush");
            box.SetResourceReference(Control.ForegroundProperty, "InkBrush");
            box.SetResourceReference(Control.BorderBrushProperty, "LineBrush");
            AutomationProperties.SetName(box, name);
            return box;
        }

        private static Button Action(string text, Action click)
        {
            var button = new Button { Content = text, Padding = new Thickness(12, 5, 12, 5), Margin = new Thickness(0, 6, 8, 2) };
            button.Click += (_, _) =>
            {
                try { click(); }
                catch (Exception ex) { MessageBox.Show(Window.GetWindow(button), ex.Message, L.WindowTitle); }
            };
            return button;
        }

        private static Button ActionAsync(string text, Func<Task> click)
        {
            var button = new Button { Content = text, Padding = new Thickness(12, 5, 12, 5), Margin = new Thickness(0, 6, 8, 2) };
            button.Click += async (_, _) =>
            {
                button.IsEnabled = false;      // όχι δεύτερη (χρεώσιμη) εκτέλεση όσο τρέχει η πρώτη
                try { await click(); }
                catch (OperationCanceledException) { }
                catch (Exception ex)
                {
                    if (Window.GetWindow(button) is { IsLoaded: true } owner)
                        MessageBox.Show(owner, ex.Message, L.WindowTitle);
                }
                finally { button.IsEnabled = true; }
            };
            return button;
        }

        private static WrapPanel Row(params UIElement[] items)
        {
            var row = new WrapPanel();
            foreach (var item in items) row.Children.Add(item);
            return row;
        }

        private static StackPanel Stack(params UIElement[] items)
        {
            var panel = new StackPanel();
            foreach (var item in items) panel.Children.Add(item);
            return panel;
        }

        private bool Confirm(string message) =>
            MessageBox.Show(this, message, Title, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;

        private string? SavePath(string fileName, string filter)
        {
            var dialog = new Microsoft.Win32.SaveFileDialog { FileName = fileName, Filter = filter };
            return dialog.ShowDialog(this) == true ? dialog.FileName : null;
        }

        private (string Root, List<string> Files) Project()
        {
            var root = _owner._activeProjectPath;
            var index = string.IsNullOrEmpty(root) ? null : ProjectMemoryStore.LoadIndex(root);
            if (index == null || index.Files.Count == 0) throw new InvalidOperationException(L.NoActiveProject);
            return (root, index.Files.Select(f => f.RelativePath).ToList());
        }

        private string ProjectText() => string.IsNullOrEmpty(_owner._activeProjectPath) ? L.NoActiveProject
            : T("Project: ", "Project: ", "Projet : ", "Projekt: ") + _owner._activeProjectPath;

        // ---------- ροές εργασίας ----------

        private UIElement BuildWorkflows()
        {
            var store = new WorkflowStore();
            var templates = new List<WorkflowTemplate>();
            var picker = new ComboBox();
            AutomationProperties.SetName(picker, T("Πρότυπο", "Template", "Modèle", "Vorlage"));
            var description = Label("");
            var inputs = new StackPanel();
            var boxes = new Dictionary<string, Func<string>>();
            var calls = Box(T("Μέγιστες κλήσεις παρόχου", "Maximum provider calls", "Appels fournisseur maximum", "Maximale Anbieteraufrufe"), text: "3");
            calls.Width = 60;
            var output = Box(T("Αποτέλεσμα", "Result", "Résultat", "Ergebnis"), 14, readOnly: true);

            var editor = Box(T("Πρότυπο σε JSON", "Template as JSON", "Modèle en JSON", "Vorlage als JSON"), 12);
            var contract = Label("");
            var graph = new StackPanel();
            var stepStates = new Dictionary<string, TextBlock>();
            var progressText = Label("");
            AutomationProperties.SetLiveSetting(progressText, AutomationLiveSetting.Polite);
            var progressBar = new ProgressBar { Height = 6, Minimum = 0, Margin = new Thickness(0, 5, 0, 6) };
            progressBar.SetResourceReference(Control.ForegroundProperty, "InkBrush");
            AutomationProperties.SetName(progressBar, T("Πρόοδος ροής", "Workflow progress", "Progression du flux", "Ablauffortschritt"));
            CancellationTokenSource? activeRun = null;
            Button? dryButton = null, runButton = null, resetButton = null, saveButton = null, graphButton = null;
            var cancelButton = Action(T("Ακύρωση", "Cancel", "Annuler", "Abbrechen"), () => activeRun?.Cancel());
            cancelButton.IsEnabled = false;

            string StepStatus(string status) => status switch
            {
                "ok" => T("Ολοκληρώθηκε", "Completed", "Terminé", "Abgeschlossen"),
                "planned" => T("Προεπισκόπηση", "Planned", "Planifié", "Geplant"),
                "checkpoint" => T("Ανάκτηση", "Resumed", "Repris", "Fortgesetzt"),
                "blocked" => T("Μπλοκαρισμένο", "Blocked", "Bloqué", "Blockiert"),
                "not approved" => T("Χωρίς έγκριση", "Not approved", "Non approuvé", "Nicht genehmigt"),
                "failed" => T("Αποτυχία", "Failed", "Échec", "Fehler"),
                _ => T("Εκκρεμεί", "Pending", "En attente", "Ausstehend")
            };

            void DrawGraph(WorkflowTemplate template)
            {
                graph.Children.Clear();
                stepStates.Clear();
                int number = 0;
                foreach (var step in WorkflowEngine.Order(template))
                {
                    var heading = Label($"{++number}. {step.Id} · {step.Kind} → {WorkflowEngine.OutputType(step)}", true);
                    var dependencies = Label(step.After.Length == 0
                        ? T("Αρχικό βήμα", "Entry step", "Étape initiale", "Startschritt")
                        : T("Εξαρτάται από: ", "Depends on: ", "Dépend de : ", "Abhängig von: ") + string.Join(", ", step.After));
                    var state = Label(StepStatus(""));
                    stepStates.Add(step.Id, state);
                    var card = new Border { CornerRadius = new CornerRadius(5), BorderThickness = new Thickness(1),
                        Padding = new Thickness(9, 3, 9, 6), Margin = new Thickness(0, 3, 0, 3),
                        Child = Stack(heading, dependencies, state) };
                    card.SetResourceReference(Border.BackgroundProperty, "PaperBrush");
                    card.SetResourceReference(Border.BorderBrushProperty, "LineBrush");
                    graph.Children.Add(card);
                }
                progressBar.Maximum = Math.Max(1, stepStates.Count);
                progressBar.Value = 0;
                progressText.Text = $"0 / {stepStates.Count}";
            }

            void SetBusy(bool busy)
            {
                picker.IsEnabled = inputs.IsEnabled = calls.IsEnabled = editor.IsEnabled = !busy;
                if (dryButton != null) dryButton.IsEnabled = !busy;
                if (runButton != null) runButton.IsEnabled = !busy;
                if (resetButton != null) resetButton.IsEnabled = !busy;
                if (saveButton != null) saveButton.IsEnabled = !busy;
                if (graphButton != null) graphButton.IsEnabled = !busy;
                cancelButton.IsEnabled = busy;
            }

            void Reload(string? id = null, int version = 0)
            {
                templates = WorkflowTemplates.All.Concat(store.Load()).ToList();
                picker.ItemsSource = templates.Select(t => $"{t.Title} (v{t.Version})").ToList();
                picker.SelectedIndex = Math.Max(0, templates.FindIndex(t => t.Id == id && t.Version == version));
            }

            picker.SelectionChanged += (_, _) =>
            {
                if (picker.SelectedIndex < 0) return;
                var template = templates[picker.SelectedIndex];
                description.Text = template.Description;
                editor.Text = WorkflowStore.ToJson(template);
                var (reads, sends, writes) = WorkflowStore.Permissions(template);
                contract.Text = string.Join(" · ", new[]
                {
                    reads ? T("Διαβάζει αρχεία του project", "Reads project files", "Lit les fichiers du projet", "Liest Projektdateien") : null,
                    sends ? T("Στέλνει κείμενο σε πάροχο", "Sends text to a provider", "Envoie du texte à un fournisseur", "Sendet Text an einen Anbieter") : null,
                    writes.Count > 0 ? T("Γράφει (με έγκριση): ", "Writes (after approval): ", "Écrit (après accord) : ", "Schreibt (nach Zustimmung): ") + string.Join(", ", writes) : null,
                }.Where(x => x != null));
                inputs.Children.Clear();
                boxes.Clear();
                foreach (var input in template.Inputs)
                {
                    inputs.Children.Add(Label(input.Label));
                    if(input.Type==InputType.ProjectFile)
                    {
                        var root=_owner._activeProjectPath;
                        var index=string.IsNullOrEmpty(root)?null:ProjectMemoryStore.LoadIndex(root);
                        var files=index?.Files.Select(f=>f.RelativePath).Where(f=>
                            !string.Equals(f.Replace('\\','/').Split('/')[0],ProjectPaths.OutputFolder,StringComparison.OrdinalIgnoreCase))
                            .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(f=>f,StringComparer.OrdinalIgnoreCase).ToList()??new List<string>();
                        var file=new ComboBox{ItemsSource=files,IsEditable=true,Text=input.Example,IsTextSearchEnabled=true};
                        AutomationProperties.SetName(file,input.Label);
                        file.SetResourceReference(Control.BackgroundProperty,"PaperBrush");
                        file.SetResourceReference(Control.ForegroundProperty,"InkBrush");
                        inputs.Children.Add(file);
                        inputs.Children.Add(Label(T("Επιλέξτε υπάρχον αρχείο από το ευρετήριο του έργου.",
                            "Choose an existing file from the project index.",
                            "Choisissez un fichier existant dans l’index du projet.",
                            "Vorhandene Datei aus dem Projektindex wählen.")));
                        boxes[input.Key]=()=>file.Text.Trim();
                    }
                    else
                    {
                        var box=Box(input.Label,text:input.Example);
                        inputs.Children.Add(box);boxes[input.Key]=()=>box.Text.Trim();
                    }
                }
                output.Clear();
                DrawGraph(template);
            };
            Reload();

            async Task Run(bool dryRun)
            {
                if (!WorkflowGate.Wait(0))
                {
                    progressText.Text = T("Μια ροή εκτελείται ήδη.", "A workflow is already running.",
                        "Un flux est déjà en cours.", "Ein Ablauf läuft bereits.");
                    return;
                }
                using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(_closing.Token);
                activeRun = cancellation;
                SetBusy(true);
                try
                {
                var template = templates[picker.SelectedIndex];
                var (root, files) = Project();
                if (!int.TryParse(calls.Text, out var cap) || cap is < 0 or > 20) throw new ArgumentException("0-20");
                var values = boxes.ToDictionary(b => b.Key, b => b.Value());
                // Before provider discovery, approval, checkpoint creation or any workflow side effect.
                WorkflowEngine.CheckProjectInputs(template,values,new WorkflowContext{ProjectRoot=root,ProjectFiles=files});

                var checkpoint = Path.Combine(RunsRoot, $"{template.Id}.v{template.Version}.json");
                // Preview is always fresh; never reads or mutates a persisted execution checkpoint.
                WorkflowRun? saved = dryRun ? null : JsonFile.Load<WorkflowRun>(checkpoint);
                if(!dryRun&&File.Exists(checkpoint)&&saved is null)
                    throw new InvalidDataException("Existing checkpoint is unreadable. Explicitly start over.");

                string? provider = null;
                string? selectedLocalModel = null;
                string? selectedRequestedModel = null;
                if (template.Steps.Any(s => s.Kind == StepKind.Ask) && !dryRun)
                {
                    var (order, localModel) = await _owner.ResolveLabProvidersAsync(template.Task, cancellation.Token);
                    cancellation.Token.ThrowIfCancellationRequested();
                    provider = order.FirstOrDefault();
                    if (provider != null && !Confirm(T($"Το βήμα αυτό θα στείλει κείμενο των αρχείων σου στον πάροχο «{provider}». Συνέχεια;",
                            $"This step will send text from your files to the provider “{provider}”. Continue?",
                            $"Cette étape enverra du texte de vos fichiers au fournisseur « {provider} ». Continuer ?",
                            $"Dieser Schritt sendet Text aus Ihren Dateien an den Anbieter „{provider}“. Fortfahren?"))) return;
                    selectedLocalModel = localModel;
                    if(provider!=null)selectedRequestedModel=_owner.LabRequestedModel(provider,selectedLocalModel);
                }

                cancellation.Token.ThrowIfCancellationRequested();
                WorkflowRun run;
                try
                {
                    run=WorkflowResume.Admit(saved,template,WorkflowResume.Scope(template,values,root,provider,selectedRequestedModel));
                }
                catch(InvalidDataException)
                {
                    progressText.Text=T("Το σημείο συνέχισης αφορά διαφορετικό έργο, είσοδο, έκδοση ή πάροχο. Επιλέξτε ρητά Νέα εκτέλεση.",
                        "Checkpoint belongs to another project, input, version or provider. Explicitly choose Start over.",
                        "Le point de reprise concerne un autre projet, une autre entrée, version ou fournisseur. Choisissez Recommencer.",
                        "Prüfpunkt gehört zu einem anderen Projekt, Eingang, Version oder Anbieter. Neu beginnen ausdrücklich wählen.");
                    return;
                }
                DrawGraph(template);
                var reported = new Dictionary<string,StepReport>();
                var ordered = WorkflowEngine.Order(template);
                void ShowReport(StepReport report)
                {
                    if (!stepStates.TryGetValue(report.Id, out var state)) return;
                    state.Text = StepStatus(report.Status);
                    reported[report.Id] = report;
                    progressBar.Value = reported.Count;
                    progressText.Text = $"{reported.Count} / {stepStates.Count}";
                    // Display actual intermediate results as they arrive, and keep
                    // them when a later step is cancelled or checkpoint storage fails.
                    output.Text = string.Join("\n\n", ordered.Where(step=>reported.ContainsKey(step.Id)).Select(step=>
                    {
                        var r=reported[step.Id];
                        return $"[{StepStatus(r.Status)}] {r.Id} ({r.Kind})\n{(r.Output.Length > 1500 ? r.Output[..1500] + "…" : r.Output)}";
                    }));
                }
                var context = new WorkflowContext
                {
                    ProjectRoot = root, ProjectFiles = files, MaxProviderCalls = cap,
                    Ask = provider == null ? null : async (_, prompt, ct) =>
                        (await Dispatcher.InvokeAsync(() => _owner.CallProviderAsync(provider, selectedLocalModel, prompt, ct,selectedRequestedModel)).Task.Unwrap()).Reply,
                    ApproveWrite = plan => Dispatcher.Invoke(() => !cancellation.IsCancellationRequested &&
                        Confirm(T("Να γραφτεί;", "Write this?", "Écrire ceci ?", "Dies schreiben?") + "\n\n" + plan)),
                    Checkpoint = r => { if (!dryRun) JsonFile.Save(checkpoint, r); },
                    Progress = new Progress<StepReport>(r =>
                    {
                        if (ReferenceEquals(activeRun, cancellation) && !_closing.IsCancellationRequested) ShowReport(r);
                    })
                };
                output.Text = "…";
                // Local reads and transformations no longer occupy the UI dispatcher.
                var reports = await Task.Run(() => WorkflowEngine.RunAsync(template, run, context, dryRun, cancellation.Token), cancellation.Token);
                if (!_closing.IsCancellationRequested)
                {
                    foreach (var report in reports) ShowReport(report);
                    if(reports.Count==0)output.Clear();
                }
                }
                catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
                {
                    if (!_closing.IsCancellationRequested)
                        progressText.Text = T("Ακυρώθηκε. Τα ολοκληρωμένα βήματα διατηρούνται.",
                            "Cancelled. Completed steps are retained.", "Annulé. Les étapes terminées sont conservées.",
                            "Abgebrochen. Abgeschlossene Schritte bleiben erhalten.");
                }
                catch(WorkflowCheckpointException)
                {
                    if(!_closing.IsCancellationRequested)
                        progressText.Text=T("Η αποθήκευση σημείου συνέχισης απέτυχε. Η ροή σταμάτησε. Ελέγξτε υπάρχουσες εγγραφές πριν από νέα εκτέλεση.",
                            "Checkpoint save failed. Workflow stopped. Check existing outputs before running again.",
                            "Échec de sauvegarde du point de reprise. Flux arrêté. Vérifiez les sorties avant de relancer.",
                            "Prüfpunkt konnte nicht gespeichert werden. Ablauf gestoppt. Vor erneutem Start Ausgaben prüfen.");
                }
                finally
                {
                    activeRun = null;
                    SetBusy(false);
                    WorkflowGate.Release();
                }
            }

            var edit = new Expander
            {
                Header = T("Επεξεργασία βημάτων (JSON)", "Edit steps (JSON)", "Modifier les étapes (JSON)", "Schritte bearbeiten (JSON)"),
                Margin = new Thickness(0, 8, 0, 0),
                Content = Stack(editor, Row(saveButton = Action(T("Αποθήκευση ως νέα έκδοση", "Save as new version", "Enregistrer une nouvelle version", "Als neue Version speichern"), () =>
                {
                    var saved = store.Save(editor.Text);
                    Reload(saved.Id, saved.Version);
                }))),
            };
            edit.SetResourceReference(Control.ForegroundProperty, "InkBrush");

            graphButton = Action(T("Γραφικός επεξεργαστής", "Visual editor", "Éditeur visuel", "Visueller Editor"), () =>
            {
                var dialog = new WorkflowGraphEditor(this, WorkflowStore.Parse(editor.Text));
                if (dialog.ShowDialog() != true || dialog.Result == null) return;
                // Save through the existing versioned store; a graph draft never mutates a built-in template.
                var saved = store.Save(WorkflowStore.ToJson(dialog.Result));
                Reload(saved.Id, saved.Version);
            });

            return Stack(Label(ProjectText()), picker, description, contract, inputs,
                Row(Label(T("Μέγιστες κλήσεις παρόχου", "Maximum provider calls", "Appels fournisseur maximum", "Maximale Anbieteraufrufe") + "  "), calls),
                Row(dryButton = ActionAsync(T("Δοκιμή χωρίς αλλαγές", "Dry run", "Essai à blanc", "Probelauf"), () => Run(true)),
                    runButton = ActionAsync(T("Εκτέλεση / συνέχιση", "Run / resume", "Exécuter / reprendre", "Ausführen / fortsetzen"), () => Run(false)),
                    resetButton = Action(T("Νέα εκτέλεση", "Start over", "Recommencer", "Neu beginnen"), () =>
                    {
                        if (!WorkflowGate.Wait(0)) return;
                        try
                        {
                            var chosen = templates[picker.SelectedIndex];
                            var path = Path.Combine(RunsRoot, $"{chosen.Id}.v{chosen.Version}.json");
                            if (File.Exists(path) && !Confirm(T("Διαγραφή σημείου συνέχισης; Η επόμενη εκτέλεση μπορεί να χρεωθεί ξανά.",
                                "Delete checkpoint? The next run may incur provider charges again.",
                                "Supprimer le point de reprise ? La prochaine exécution peut être facturée à nouveau.",
                                "Checkpoint löschen? Beim nächsten Lauf können erneut Kosten entstehen."))) return;
                            if (File.Exists(path)) File.Delete(path);
                            output.Clear();
                            DrawGraph(chosen);
                        }
                        finally { WorkflowGate.Release(); }
                    }), cancelButton),
                progressText, progressBar, Label(T("Βήματα και εξαρτήσεις", "Steps and dependencies", "Étapes et dépendances", "Schritte und Abhängigkeiten"), true),
                graph, graphButton, output, edit);
        }

        // ---------- έρευνα ----------

        private UIElement BuildResearch()
        {
            var notebook = new EvidenceNotebook();
            var query = Box(T("Αναζήτηση στο project", "Search the project", "Chercher dans le projet", "Im Projekt suchen"));
            var list = new ListBox { MinHeight = 90, MaxHeight = 160 };
            AutomationProperties.SetName(list, T("Αποσπάσματα", "Passages", "Passages", "Textstellen"));
            list.SetResourceReference(Control.BackgroundProperty, "PaperBrush");
            list.SetResourceReference(Control.ForegroundProperty, "InkBrush");
            var passage = Box(T("Απόσπασμα", "Passage", "Passage", "Textstelle"), 8, readOnly: true);
            var note = Box(T("Σημείωση", "Note", "Note", "Notiz"));
            var saved = Box(T("Σημειωματάριο", "Notebook", "Carnet", "Notizbuch"), 8, readOnly: true);
            var savedEntries = new ListBox { MinHeight = 75, MaxHeight = 160 };
            AutomationProperties.SetName(savedEntries,T("Αποθηκευμένα τεκμήρια","Saved evidence","Preuves enregistrées","Gespeicherte Belege"));
            savedEntries.SetResourceReference(Control.BackgroundProperty,"PaperBrush");
            savedEntries.SetResourceReference(Control.ForegroundProperty,"InkBrush");
            var entries = new List<EvidenceEntry>();
            var scopePicker=new ComboBox{MinWidth=180};
            AutomationProperties.SetName(scopePicker,T("Έργο τεκμηρίων","Evidence project","Projet des preuves","Belegprojekt"));
            var scopeRoots=new List<string?>();
            string? scopeRoot=string.IsNullOrWhiteSpace(_owner._activeProjectPath)?null:_owner._activeProjectPath;
            bool updatingScope=false;
            var evidenceMetrics=new StackPanel();
            var notebookStatus = Label("");
            AutomationProperties.SetLiveSetting(notebookStatus,AutomationLiveSetting.Polite);
            var hits = new List<SearchHit>();
            var lastQuery = "";
            var lastRoot = "";
            CancellationTokenSource? activeSearch = null;
            var searchStatus = Label("");
            AutomationProperties.SetLiveSetting(searchStatus, AutomationLiveSetting.Polite);
            var searchProgress = new ProgressBar { Height = 5, Visibility = Visibility.Collapsed, Margin = new Thickness(0, 4, 0, 4) };
            searchProgress.SetResourceReference(Control.ForegroundProperty, "InkBrush");
            var cancelSearch = Action(T("Ακύρωση αναζήτησης", "Cancel search", "Annuler la recherche", "Suche abbrechen"), () => activeSearch?.Cancel());
            cancelSearch.IsEnabled = false;

            void ClearHits()
            {
                list.ItemsSource = null;
                hits.Clear();
                passage.Clear();
                lastRoot = "";
                lastQuery = "";
            }

            Button? removeEvidence = null;
            Button? relocateEvidence = null;
            bool locatingEvidence=false;
            void ShowNotebook()
            {
                string? selected = savedEntries.SelectedIndex >= 0 && savedEntries.SelectedIndex < entries.Count
                    ? entries[savedEntries.SelectedIndex].Id : null;
                try
                {
                    var loaded = notebook.Load();
                    var roots=loaded.Select(e=>e.ProjectRoot).Where(r=>!string.IsNullOrWhiteSpace(r)).ToList();
                    if(scopeRoot!=null)roots.Add(scopeRoot);
                    if(!string.IsNullOrWhiteSpace(_owner._activeProjectPath))roots.Add(_owner._activeProjectPath);
                    scopeRoots=new List<string?>{null};
                    scopeRoots.AddRange(roots.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(r=>r,StringComparer.OrdinalIgnoreCase));
                    updatingScope=true;
                    try
                    {
                        scopePicker.ItemsSource=scopeRoots.Select(r=>r??T("Όλα τα έργα","All projects","Tous les projets","Alle Projekte")).ToList();
                        scopePicker.SelectedIndex=scopeRoots.FindIndex(r=>string.Equals(r,scopeRoot,StringComparison.OrdinalIgnoreCase));
                    }
                    finally{updatingScope=false;}
                    entries=EvidenceNotebook.ForProject(loaded,scopeRoot);
                    var verified=EvidenceNotebook.VerifyEntries(entries);
                    var markdown=EvidenceNotebook.ExportVerified(verified);
                    string StateLabel(CitationState state)=>state switch
                    {
                        CitationState.Verified=>T("Έγκυρες","Verified","Vérifiées","Bestätigt"),
                        CitationState.Moved=>T("Μετακινημένες","Moved","Déplacées","Verschoben"),
                        CitationState.Changed=>T("Αλλοιωμένες","Changed","Modifiées","Geändert"),
                        _=>T("Μη διαθέσιμες","Missing","Indisponibles","Fehlend")
                    };
                    evidenceMetrics.Children.Clear();
                    foreach(var state in Enum.GetValues<CitationState>())
                    {
                        int count=verified.Count(e=>e.State==state);
                        var label=$"{StateLabel(state)} · {count}/{entries.Count}";
                        evidenceMetrics.Children.Add(Label(label));
                        var bar=new ProgressBar{Minimum=0,Maximum=Math.Max(1,entries.Count),Value=count,Height=6,Margin=new Thickness(0,2,0,3)};
                        bar.SetResourceReference(Control.ForegroundProperty,"InkBrush");
                        AutomationProperties.SetName(bar,label);
                        evidenceMetrics.Children.Add(bar);
                    }
                    savedEntries.ItemsSource=verified.Select(v=>v.Entry.Citation.Label+" · "+StateLabel(v.State)+" · "+
                        v.Entry.AddedUtc.ToLocalTime().ToString("g")).ToArray();
                    var index = entries.FindIndex(e => e.Id == selected);
                    savedEntries.SelectedIndex = index >= 0 ? index : -1;
                    saved.Text = markdown;
                    notebookStatus.Text = entries.Count + " · " + T("τεκμήρια","evidence entries","preuves","Belege");
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
                {
                    entries.Clear(); savedEntries.ItemsSource = null; saved.Clear(); evidenceMetrics.Children.Clear();
                    notebookStatus.Text = T("Το σημειωματάριο δεν διαβάστηκε. Δεν τροποποιήθηκε.",
                        "Notebook could not be read. It was not modified.",
                        "Carnet illisible. Il n'a pas été modifié.",
                        "Notizbuch konnte nicht gelesen werden. Es wurde nicht geändert.");
                }
                if (removeEvidence != null) removeEvidence.IsEnabled = savedEntries.SelectedIndex >= 0&&!locatingEvidence;
                if (relocateEvidence != null) relocateEvidence.IsEnabled = savedEntries.SelectedIndex >= 0&&!locatingEvidence;
            }
            removeEvidence = Action(T("Διαγραφή επιλεγμένου τεκμηρίου","Remove selected evidence",
                "Supprimer la preuve sélectionnée","Ausgewählten Beleg löschen"), () =>
            {
                int index = savedEntries.SelectedIndex;
                if (locatingEvidence || index < 0 || index >= entries.Count) return;
                var entry = entries[index];
                if (!Confirm(T("Διαγραφή μόνο του επιλεγμένου τεκμηρίου; Το αρχείο προέλευσης δεν αλλάζει.",
                    "Delete only the selected evidence? The source file is unchanged.",
                    "Supprimer uniquement la preuve sélectionnée ? Le fichier source reste intact.",
                    "Nur den ausgewählten Beleg löschen? Die Quelldatei bleibt unverändert."))) return;
                notebook.Remove(entry.Id);
                ShowNotebook();
            });
            relocateEvidence=ActionAsync(T("Εντοπισμός νέας θέσης","Locate moved citation",
                "Retrouver la citation déplacée","Verschobene Quelle finden"),async ()=>
            {
                int index=savedEntries.SelectedIndex;
                if(locatingEvidence||index<0||index>=entries.Count)return;
                var entry=entries[index];
                locatingEvidence=true;
                savedEntries.IsEnabled=false;scopePicker.IsEnabled=false;removeEvidence.IsEnabled=false;
                try
                {
                    var found=await Task.Run(()=>Retrieval.Locate(entry.ProjectRoot,entry.Citation,_closing.Token),_closing.Token);
                    if(_closing.IsCancellationRequested)return;
                    notebookStatus.Text=found.State switch
                    {
                        CitationRelocationState.Unchanged=>T("Η αρχική θέση παραμένει έγκυρη.","Original location is still valid.","La position d'origine reste valide.","Ursprüngliche Position weiterhin gültig."),
                        CitationRelocationState.Ambiguous=>T("Πολλαπλές ίδιες θέσεις. Δεν έγινε αλλαγή.","Multiple identical matches. Nothing changed.","Plusieurs correspondances identiques. Aucun changement.","Mehrere identische Treffer. Keine Änderung."),
                        CitationRelocationState.Missing=>T("Το αρχείο δεν είναι διαθέσιμο.","Source unavailable.","Source indisponible.","Quelle nicht verfügbar."),
                        CitationRelocationState.Changed=>T("Δεν βρέθηκε το ίδιο ακριβώς απόσπασμα.","Exact passage not found.","Passage exact introuvable.","Exakte Textstelle nicht gefunden."),
                        _=>T("Βρέθηκε μοναδική νέα θέση.","One exact new location found.","Une nouvelle position exacte trouvée.","Eine exakte neue Position gefunden.")
                    };
                    if(found.State!=CitationRelocationState.Unique||found.Target is not {} target)return;
                    if(!Confirm(T($"Ενημέρωση μόνο των γραμμών {entry.Citation.StartLine}–{entry.Citation.EndLine} → {target.StartLine}–{target.EndLine};",
                        $"Update only the lines {entry.Citation.StartLine}–{entry.Citation.EndLine} → {target.StartLine}–{target.EndLine}?",
                        $"Mettre à jour uniquement les lignes {entry.Citation.StartLine}–{entry.Citation.EndLine} → {target.StartLine}–{target.EndLine} ?",
                        $"Nur Zeilen {entry.Citation.StartLine}–{entry.Citation.EndLine} → {target.StartLine}–{target.EndLine} aktualisieren?")))return;
                    if(!notebook.TryRelocate(entry,target))
                    {
                        notebookStatus.Text=T("Η πηγή ή το τεκμήριο άλλαξε. Επαναλάβετε τον έλεγχο.",
                            "Source or evidence changed. Verify again.","Source ou preuve modifiée. Vérifiez à nouveau.","Quelle oder Beleg geändert. Erneut prüfen.");
                        return;
                    }
                    ShowNotebook();
                    notebookStatus.Text=T("Η παραπομπή ενημερώθηκε. Το απόσπασμα και η σημείωση διατηρήθηκαν.",
                        "Citation updated. Passage and note retained.","Citation mise à jour. Passage et note conservés.","Quelle aktualisiert. Textstelle und Notiz erhalten.");
                }
                finally
                {
                    locatingEvidence=false;savedEntries.IsEnabled=true;scopePicker.IsEnabled=true;
                    removeEvidence.IsEnabled=savedEntries.SelectedIndex>=0&&savedEntries.SelectedIndex<entries.Count;
                }
            });
            AutomationProperties.SetAutomationId(relocateEvidence,"lab.research.relocate");
            removeEvidence.IsEnabled = relocateEvidence.IsEnabled = false;
            savedEntries.SelectionChanged += (_,_) =>
            {
                bool valid=!locatingEvidence&&savedEntries.SelectedIndex>=0&&savedEntries.SelectedIndex<entries.Count;
                removeEvidence.IsEnabled=relocateEvidence.IsEnabled=valid;
            };
            list.SelectionChanged += (_, _) => passage.Text = list.SelectedIndex >= 0 && list.SelectedIndex < hits.Count
                ? hits[list.SelectedIndex].Citation.Quote : "";
            scopePicker.SelectionChanged+=(_,_)=>{
                if(updatingScope||locatingEvidence||scopePicker.SelectedIndex<0||scopePicker.SelectedIndex>=scopeRoots.Count)return;
                scopeRoot=scopeRoots[scopePicker.SelectedIndex];ShowNotebook();
            };
            ShowNotebook();

            return Stack(Label(ProjectText()), Label(T("Τοπική αναζήτηση, χωρίς καμία αποστολή σε πάροχο.", "Local search; nothing is sent to any provider.", "Recherche locale ; rien n'est envoyé à un fournisseur.", "Lokale Suche; nichts wird an Anbieter gesendet.")), query,
                Row(ActionAsync(T("Αναζήτηση", "Search", "Chercher", "Suchen"), async () =>
                {
                    if (activeSearch != null) return;
                    var (root, files) = Project();
                    var text = query.Text.Trim();
                    if (text.Length == 0) return;
                    ClearHits();
                    using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(_closing.Token);
                    activeSearch = cancellation;
                    query.IsEnabled = false;
                    cancelSearch.IsEnabled = true;
                    searchProgress.Visibility = Visibility.Visible;
                    searchProgress.IsIndeterminate = true;
                    searchStatus.Text = T("Τοπική αναζήτηση…", "Searching locally…", "Recherche locale…", "Lokale Suche…");
                    try
                    {
                        var coverage = await Task.Run(() => Retrieval.SearchWithCoverage(root, files, text, 10, cancellation.Token), cancellation.Token);
                        cancellation.Token.ThrowIfCancellationRequested();
                        if (!string.Equals(root, _owner._activeProjectPath, StringComparison.OrdinalIgnoreCase))
                        {
                            searchStatus.Text = L.ProjectConversationChanged;
                            return;
                        }
                        hits = coverage.Hits;
                        lastQuery = text;
                        lastRoot = root;
                        list.ItemsSource = hits.Select(h => h.Citation.Label).ToList();
                        searchStatus.Text = T($"Αρχεία: {coverage.IndexedFiles}/{files.Count} · Παραλείφθηκαν: {coverage.SkippedFiles} · Ευρήματα: {hits.Count}",
                            $"Files: {coverage.IndexedFiles}/{files.Count} · Skipped: {coverage.SkippedFiles} · Results: {hits.Count}",
                            $"Fichiers : {coverage.IndexedFiles}/{files.Count} · Ignorés : {coverage.SkippedFiles} · Résultats : {hits.Count}",
                            $"Dateien: {coverage.IndexedFiles}/{files.Count} · Übersprungen: {coverage.SkippedFiles} · Treffer: {hits.Count}");
                        if (coverage.LimitReached)
                            searchStatus.Text += "\n" + T("Μερική κάλυψη: όριο πόρων. Τα υπόλοιπα αρχεία δεν αξιολογήθηκαν.",
                                "Partial coverage: resource limit. Remaining files were not evaluated.",
                                "Couverture partielle : limite de ressources. Les autres fichiers n’ont pas été évalués.",
                                "Teilweise Abdeckung: Ressourcenlimit. Übrige Dateien wurden nicht ausgewertet.");
                    }
                    catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
                    {
                        ClearHits();
                        searchStatus.Text = T("Ακυρώθηκε.", "Cancelled.", "Annulé.", "Abgebrochen.");
                    }
                    finally
                    {
                        activeSearch = null;
                        query.IsEnabled = true;
                        cancelSearch.IsEnabled = false;
                        searchProgress.IsIndeterminate = false;
                        searchProgress.Visibility = Visibility.Collapsed;
                    }
                }), cancelSearch), searchProgress, searchStatus,
                list, passage, Label(T("Σημείωση για το τεκμήριο", "Note for the evidence", "Note sur la preuve", "Notiz zum Beleg")), note,
                Row(Action(T("Κράτησε το τεκμήριο", "Keep evidence", "Garder la preuve", "Beleg behalten"), () =>
                    {
                        if (activeSearch != null || list.SelectedIndex < 0 || list.SelectedIndex >= hits.Count) return;
                        if (!string.Equals(lastRoot, _owner._activeProjectPath, StringComparison.OrdinalIgnoreCase))
                        {
                            ClearHits();
                            searchStatus.Text = L.ProjectConversationChanged;
                            return;
                        }
                        if(locatingEvidence)return;
                        notebook.Add(lastRoot, lastQuery, hits[list.SelectedIndex].Citation, note.Text);
                        scopeRoot=lastRoot;
                        note.Clear();
                        ShowNotebook();
                    }),
                    Action(T("Επαλήθευση παραπομπών", "Verify citations", "Vérifier les citations", "Quellen prüfen"), ()=>{if(!locatingEvidence)ShowNotebook();}),
                    Action(T("Εξαγωγή επιλεγμένου έργου / προβολής…", "Export selected project / view…", "Exporter le projet / la vue…", "Gewähltes Projekt / Ansicht exportieren…"), () =>
                    {
                        if(locatingEvidence||entries.Count==0)return;
                        var snapshot=entries.ToList();
                        if(SavePath("evidence.md","Markdown|*.md") is {} path)
                            File.WriteAllText(path,EvidenceNotebook.ExportMarkdown(snapshot));
                    }),
                    Action(T("Διαγραφή όλων", "Purge all", "Tout effacer", "Alles löschen"), () =>
                    {
                        if(locatingEvidence)return;
                        if (!Confirm(T("Οριστική διαγραφή του σημειωματαρίου;", "Permanently delete the notebook?", "Supprimer définitivement le carnet ?", "Notizbuch endgültig löschen?"))) return;
                        notebook.Purge();
                        ShowNotebook();
                    }),
                    Action(T("Διαγραφή ευρετηρίου project", "Delete project index", "Supprimer l'index du projet", "Projektindex löschen"), () =>
                    {
                        var root = _owner._activeProjectPath;
                        if (string.IsNullOrEmpty(root) || !Confirm(T("Διαγραφή του ευρετηρίου; Τα αρχεία σου δεν αγγίζονται.", "Delete the index? Your files are not touched.",
                                "Supprimer l'index ? Vos fichiers restent intacts.", "Index löschen? Ihre Dateien bleiben unberührt."))) return;
                        activeSearch?.Cancel();
                        ProjectMemoryStore.DeleteIndex(root);
                        ClearHits();
                    })),
                Label(T("Αποθηκευμένα τεκμήρια","Saved evidence","Preuves enregistrées","Gespeicherte Belege"),true),
                scopePicker,evidenceMetrics,savedEntries,Row(removeEvidence,relocateEvidence,
                    Action(T("Διαγραφή τεκμηρίων αυτού του έργου","Purge evidence for this project","Effacer les preuves de ce projet","Belege dieses Projekts löschen"),()=>{
                        if(locatingEvidence||scopeRoot==null||entries.Count==0)return;
                        if(!Confirm(T("Διαγραφή μόνο των τεκμηρίων του επιλεγμένου έργου;","Delete only evidence for the selected project?",
                            "Supprimer seulement les preuves du projet sélectionné ?","Nur Belege des gewählten Projekts löschen?")))return;
                        notebook.PurgeProject(scopeRoot,entries.Select(e=>e.Id).ToArray());ShowNotebook();
                    })),notebookStatus,saved);
        }

        // ---------- πάροχοι ----------

        private UIElement BuildProviders()
        {
            var rules = RoutingRules.Load();
            var store = new EvalStore();
            var localFirst = new CheckBox { Content = T("Πρώτα το τοπικό μοντέλο, όταν υπάρχει", "Local model first, when available", "Modèle local d'abord, s'il existe", "Lokales Modell zuerst, falls vorhanden"), IsChecked = rules.LocalFirst };
            localFirst.SetResourceReference(Control.ForegroundProperty, "InkBrush");
            var available = _owner.GetGatewayPriorityAgents().Select(a => a.Name).ToList();
            var taskBoxes = RoutingRules.Tasks.ToDictionary(t => t, t => Box(t, text: string.Join(", ", rules.Preferred?.GetValueOrDefault(t) ?? new())));
            var panel = Stack(Label(T("Κανόνες ανά εργασία (ονόματα παρόχων με κόμμα· «local» = τοπικό μοντέλο)", "Rules per task (provider names separated by commas; “local” = local model)", "Règles par tâche (noms séparés par des virgules ; « local » = modèle local)", "Regeln je Aufgabe (Anbieternamen durch Komma; „local“ = lokales Modell)"), true),
                Label(T("Ρυθμισμένοι: ", "Configured: ", "Configurés : ", "Eingerichtet: ") + (available.Count == 0 ? "—" : string.Join(", ", available))), localFirst);
            var taskNames = new Dictionary<string, string>
            {
                ["general"] = T("Γενικά (και η πύλη)", "General (also the gateway)", "Général (et la passerelle)", "Allgemein (auch Gateway)"),
                ["code"] = T("Κώδικας", "Code", "Code", "Code"),
                ["summarize"] = T("Περίληψη", "Summarize", "Résumé", "Zusammenfassen"),
                ["translate"] = T("Μετάφραση", "Translate", "Traduction", "Übersetzen"),
            };
            foreach (var (task, box) in taskBoxes) { panel.Children.Add(Label(taskNames[task])); panel.Children.Add(box); }
            var local = Label("");
            panel.Children.Add(Row(
                Action(T("Αποθήκευση κανόνων", "Save rules", "Enregistrer les règles", "Regeln speichern"), () =>
                {
                    var next = new RoutingRules { LocalFirst = localFirst.IsChecked == true };
                    foreach (var (task, box) in taskBoxes)
                    {
                        var names = box.Text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
                        if (names.Count > 0) next.Preferred[task] = names;
                    }
                    next.Save();
                }),
                ActionAsync(T("Έλεγχος τοπικών μοντέλων", "Check local models", "Vérifier les modèles locaux", "Lokale Modelle prüfen"), async () =>
                {
                    var models = await LocalCapabilities.ModelsAsync(_closing.Token);
                    local.Text = models.Count == 0 ? T("Δεν απαντά τοπικό Ollama.", "No local Ollama is responding.", "Aucun Ollama local ne répond.", "Kein lokales Ollama antwortet.") : string.Join(", ", models);
                })));
            panel.Children.Add(local);

            panel.Children.Add(Label(T("Αξιολόγηση με δικές σου ερωτήσεις (μία ανά γραμμή)", "Evaluation with your own prompts (one per line)", "Évaluation avec vos propres questions (une par ligne)", "Bewertung mit eigenen Fragen (eine je Zeile)"), true));
            var prompts = Box(T("Ερωτήσεις", "Prompts", "Questions", "Fragen"), 4);
            panel.Children.Add(prompts);
            var checks = available.Append(RoutingRules.Local).Select(name =>
            {
                var check = new CheckBox { Content = name, Margin = new Thickness(0, 4, 12, 0) };
                check.SetResourceReference(Control.ForegroundProperty, "InkBrush");
                return check;
            }).ToList();
            panel.Children.Add(Row(checks.ToArray()));

            var results = store.Load();
            var summary = Box(T("Σύνοψη", "Summary", "Synthèse", "Übersicht"), 5, readOnly: true);
            var list = new ListBox { MaxHeight = 150, MinHeight = 60 };
            AutomationProperties.SetName(list, T("Απαντήσεις", "Replies", "Réponses", "Antworten"));
            list.SetResourceReference(Control.BackgroundProperty, "PaperBrush");
            list.SetResourceReference(Control.ForegroundProperty, "InkBrush");
            var reply = Box(T("Απάντηση", "Reply", "Réponse", "Antwort"), 6, readOnly: true);
            var rating = new ComboBox { ItemsSource = new[] { "—", "1", "2", "3", "4", "5" }, Width = 70, Margin = new Thickness(0, 6, 8, 2) };
            AutomationProperties.SetName(rating, T("Ο βαθμός σου", "Your rating", "Votre note", "Ihre Note"));
            var billingAmount=Box(T("Χρεωθέν ποσό","Billed amount","Montant facturé","Abgerechneter Betrag"));
            billingAmount.Width=125;
            var billingCurrency=Box(T("Κωδικός νομίσματος","Currency code","Code devise","Währungscode"));
            billingCurrency.Width=85;
            var billingSource=new ComboBox{ItemsSource=new[]{
                T("Παραστατικό","Invoice","Facture","Rechnung"),
                T("Ιστορικό χρεώσεων παρόχου","Provider billing history","Historique de facturation","Abrechnungsverlauf des Anbieters")},
                MinWidth=160,Margin=new Thickness(0,4,0,4)};
            AutomationProperties.SetName(billingSource,T("Προέλευση ποσού","Billing source","Source du montant","Abrechnungsquelle"));
            var billingStatus=Label("");
            AutomationProperties.SetLiveSetting(billingStatus,AutomationLiveSetting.Polite);
            Button? saveBilling=null,clearBilling=null;
            var refreshing = false;
            CancellationTokenSource? activeEvaluation = null;
            var metrics = new StackPanel();
            var workloadPicker=new ComboBox { MinWidth=200, Margin=new Thickness(0,4,0,6) };
            AutomationProperties.SetName(workloadPicker,T("Ομάδα αξιολόγησης","Evaluation workload","Groupe d'évaluation","Bewertungsgruppe"));
            string? chosenWorkload=null;
            var visibleResults=new List<EvalResult>();
            var evaluationStatus = Label("");
            AutomationProperties.SetLiveSetting(evaluationStatus, AutomationLiveSetting.Polite);
            var evaluationProgress = new ProgressBar { Height = 6, Minimum = 0, Maximum = 1, Margin = new Thickness(0, 4, 0, 4) };
            evaluationProgress.SetResourceReference(Control.ForegroundProperty, "InkBrush");
            AutomationProperties.SetName(evaluationProgress, T("Πρόοδος κλήσεων", "Call progress", "Progression des appels", "Aufruffortschritt"));
            var cancelEvaluation = Action(T("Ακύρωση αξιολόγησης", "Cancel evaluation", "Annuler l'évaluation", "Bewertung abbrechen"),
                () => activeEvaluation?.Cancel());
            cancelEvaluation.IsEnabled = false;

            string ModelLabel(string provider,string? model)=>provider+" · "+(string.IsNullOrEmpty(model)?
                T("άγνωστο μοντέλο","unknown model","modèle inconnu","unbekanntes Modell"):model);
            string BillingLabel(EvalBillingCoverage coverage)
            {
                var label=T($"Καταγεγραμμένες χρεώσεις από χρήστη: {coverage.RecordedCalls}/{coverage.TotalCalls}",
                    $"User-recorded billing: {coverage.RecordedCalls}/{coverage.TotalCalls}",
                    $"Facturation saisie : {coverage.RecordedCalls}/{coverage.TotalCalls}",
                    $"Erfasste Abrechnung: {coverage.RecordedCalls}/{coverage.TotalCalls}");
                if(coverage.Totals.Count>0)label+=" · "+string.Join(" · ",coverage.Totals.Select(b=>
                    $"{b.Amount.ToString("0.##########",System.Globalization.CultureInfo.CurrentCulture)} {b.Currency} ({b.RecordedCalls})"));
                if(coverage.RecordedCalls<coverage.TotalCalls)label+=" · "+T("υπόλοιπες άγνωστες","remaining unknown","autres inconnues","übrige unbekannt");
                return label;
            }
            void ShowBilling()
            {
                var i=list.SelectedIndex;
                var selected=i>=0&&i<visibleResults.Count?visibleResults[i]:null;
                var billing=selected?.Billing is {IsValid:true} evidence?evidence:null;
                billingAmount.Text=billing?.Amount.ToString(System.Globalization.CultureInfo.CurrentCulture)??"";
                billingCurrency.Text=billing?.Currency??"";
                billingSource.SelectedIndex=billing?.Source switch{"invoice"=>0,"usage_dashboard"=>1,_=>-1};
                var enabled=selected!=null&&activeEvaluation==null;
                billingAmount.IsEnabled=billingCurrency.IsEnabled=billingSource.IsEnabled=enabled;
                if(saveBilling!=null)saveBilling.IsEnabled=enabled;
                if(clearBilling!=null)clearBilling.IsEnabled=enabled&&selected?.Billing!=null;
                billingStatus.Text=selected==null?"":billing==null?
                    T("Άγνωστη χρέωση — δεν δόθηκε ποσό από το API.","Unknown charge — no amount supplied by the API.",
                        "Coût inconnu — aucun montant fourni par l’API.","Unbekannte Kosten — kein Betrag von der API."):
                    T("Καταχώριση χρήστη, όχι επαλήθευση από την εφαρμογή.","User record, not independently verified by the app.",
                        "Saisie utilisateur, non vérifiée par l’application.","Benutzereintrag, nicht durch die App verifiziert.");
            }
            void UpdateBilling(bool clear)
            {
                if(activeEvaluation!=null||list.SelectedIndex<0||list.SelectedIndex>=visibleResults.Count||!EvaluationGate.Wait(0))return;
                try
                {
                    var selected=visibleResults[list.SelectedIndex];
                    EvalBilling? evidence=null;
                    if(!clear)
                    {
                        if(billingSource.SelectedIndex is <0 or >1)throw new ArgumentException(T("Επιλέξτε προέλευση χρέωσης.","Select billing source.","Choisissez la source.","Abrechnungsquelle wählen."));
                        evidence=Evaluation.CreateBilling(billingAmount.Text,billingCurrency.Text,
                            billingSource.SelectedIndex==0?"invoice":"usage_dashboard",System.Globalization.CultureInfo.CurrentCulture);
                        if(!Confirm(T("Το ποσό αφορά μόνο αυτή την κλήση και προέρχεται από πραγματική χρέωση; Δεν επαληθεύεται αυτόματα.",
                            "Does this amount apply only to this call and come from actual billing? It is not automatically verified.",
                            "Ce montant correspond-il uniquement à cet appel et à une facturation réelle ? Il n'est pas vérifié automatiquement.",
                            "Gilt dieser Betrag ausschließlich für diesen Aufruf und stammt er aus einer echten Abrechnung? Keine automatische Prüfung.")))return;
                    }
                    else if(!Confirm(T("Διαγραφή ποσού; Η χρέωση θα εμφανίζεται ως άγνωστη.","Remove amount? Charge will be shown as unknown.",
                        "Supprimer le montant ? Le coût sera inconnu.","Betrag entfernen? Kosten werden als unbekannt angezeigt.")))return;
                    results=store.RecordBilling(selected,evidence);
                    Show();
                    list.SelectedIndex=visibleResults.FindIndex(r=>EvalStore.SameCall(r,selected));
                    ShowBilling();
                }
                finally{EvaluationGate.Release();}
            }
            void Show()
            {
                refreshing = true;
                var selected = list.SelectedIndex>=0&&list.SelectedIndex<visibleResults.Count
                    ?visibleResults[list.SelectedIndex]:null;
                // Compare only a single recorded workload, never unrelated prompt sets.
                var workloads=results.Select(r=>r.Workload).Reverse().Distinct(StringComparer.Ordinal).ToList();
                if(chosenWorkload==null||!workloads.Contains(chosenWorkload))chosenWorkload=workloads.FirstOrDefault();
                workloadPicker.ItemsSource=workloads;
                workloadPicker.SelectedItem=chosenWorkload;
                workloadPicker.IsEnabled=activeEvaluation==null&&workloads.Count>0;
                var latest = chosenWorkload;
                visibleResults=results.Where(r=>r.Workload==latest).ToList();
                var summaries = Evaluation.Summarize(visibleResults);
                long maxLatency=Math.Max(1L,summaries.Where(s=>s.Succeeded>0).Select(s=>s.MedianMilliseconds).DefaultIfEmpty(0L).Max());
                summary.Text = latest == null ? "" : latest + "\n" + string.Join("\n", summaries.Select(s =>
                    $"{ModelLabel(s.Provider,s.RequestedModel)}: {s.Succeeded}/{s.Runs} · {(s.Succeeded>0?s.MedianMilliseconds+" ms":"—")} · {s.Tokens} tokens · " +
                    (s.AverageRating is { } r ? $"★ {r:0.0}" : T("χωρίς βαθμό", "not rated", "non noté", "nicht bewertet"))));
                metrics.Children.Clear();
                if(visibleResults.Count>0)metrics.Children.Add(Label(BillingLabel(Evaluation.BillingCoverage(visibleResults)),true));
                foreach (var item in summaries)
                {
                    metrics.Children.Add(Label($"{ModelLabel(item.Provider,item.RequestedModel)} — {item.Succeeded}/{item.Runs} " +
                        T("επιτυχείς κλήσεις", "successful calls", "appels réussis", "erfolgreiche Aufrufe"), true));
                    var bar = new ProgressBar { Height = 6, Minimum = 0, Maximum = Math.Max(1, item.Runs), Value = item.Succeeded };
                    bar.SetResourceReference(Control.ForegroundProperty, "InkBrush");
                    AutomationProperties.SetName(bar, $"{ModelLabel(item.Provider,item.RequestedModel)}: {item.Succeeded}/{item.Runs}");
                    metrics.Children.Add(bar);
                    metrics.Children.Add(Label(BillingLabel(Evaluation.BillingCoverage(visibleResults.Where(r=>
                        r.Provider==item.Provider&&(r.RequestedModel??"")==item.RequestedModel)))));
                    if(item.Succeeded>0)
                    {
                        metrics.Children.Add(Label(T("Διάμεσος χρόνος","Median latency","Latence médiane","Median-Latenz")+
                            $" · {item.MedianMilliseconds} ms"));
                        var latency=new ProgressBar{Height=6,Minimum=0,Maximum=maxLatency,Value=item.MedianMilliseconds};
                        latency.SetResourceReference(Control.ForegroundProperty,"InkBrush");
                        AutomationProperties.SetName(latency,$"{ModelLabel(item.Provider,item.RequestedModel)}: {item.MedianMilliseconds} ms");
                        metrics.Children.Add(latency);
                    }
                }
                list.ItemsSource = visibleResults.Select(r => $"#{r.Prompt} · {ModelLabel(r.Provider,r.RequestedModel)} · {(r.Success ? "ok" : "fail")} · {r.Milliseconds} ms" + (r.Rating > 0&&r.Success ? $" · ★ {r.Rating}" : "")).ToList();
                list.SelectedIndex = selected is null ? -1 : visibleResults.IndexOf(selected);
                reply.Text = list.SelectedIndex >= 0 ? visibleResults[list.SelectedIndex].Reply : "";
                rating.SelectedIndex = list.SelectedIndex >= 0 && visibleResults[list.SelectedIndex].Success ? Math.Clamp(visibleResults[list.SelectedIndex].Rating,0,5) : 0;
                rating.IsEnabled=activeEvaluation==null&&list.SelectedIndex>=0&&visibleResults[list.SelectedIndex].Success;
                ShowBilling();
                refreshing = false;
            }
            list.SelectionChanged += (_, _) =>
            {
                var index = list.SelectedIndex;
                reply.Text = index >= 0 && index < visibleResults.Count ? visibleResults[index].Reply : "";
                if (!refreshing)
                {
                    refreshing=true;
                    rating.IsEnabled=activeEvaluation==null&&index>=0&&index<visibleResults.Count&&visibleResults[index].Success;
                    rating.SelectedIndex=rating.IsEnabled?Math.Clamp(visibleResults[index].Rating,0,5):0;
                    ShowBilling();
                    refreshing=false;
                }
            };
            rating.SelectionChanged += (_, _) =>
            {
                if (refreshing || activeEvaluation != null || list.SelectedIndex < 0 ||
                    list.SelectedIndex >= visibleResults.Count || rating.SelectedIndex < 0||!visibleResults[list.SelectedIndex].Success) return;
                visibleResults[list.SelectedIndex].Rating = rating.SelectedIndex;
                store.Save(results);
                Show();
            };
            workloadPicker.SelectionChanged+=(_,_)=>{
                if(refreshing||workloadPicker.SelectedItem is not string workload)return;
                chosenWorkload=workload;Show();
            };
            saveBilling=Action(T("Καταχώριση χρέωσης","Record billed amount","Saisir le montant facturé","Abgerechneten Betrag erfassen"),()=>UpdateBilling(false));
            clearBilling=Action(T("Διαγραφή ποσού","Clear billed amount","Effacer le montant","Betrag löschen"),()=>UpdateBilling(true));
            Show();

            panel.Children.Add(Row(ActionAsync(T("Εκτέλεση αξιολόγησης", "Run evaluation", "Lancer l'évaluation", "Bewertung starten"), async () =>
            {
                if (!EvaluationGate.Wait(0))
                {
                    evaluationStatus.Text = T("Εκτελείται ήδη αξιολόγηση.", "An evaluation is already running.",
                        "Une évaluation est déjà en cours.", "Eine Bewertung läuft bereits.");
                    return;
                }
                using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(_closing.Token);
                activeEvaluation = cancellation;
                prompts.IsEnabled = rating.IsEnabled = false;
                ShowBilling();
                foreach (var check in checks) check.IsEnabled = false;
                cancelEvaluation.IsEnabled = true;
                evaluationProgress.Value = 0;
                evaluationStatus.Text = "";
                try
                {
                    var lines = prompts.Text.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToList();
                    var chosen = checks.Where(c => c.IsChecked == true).Select(c => (string)c.Content).ToList();
                    string? localModel = null;
                    if (chosen.Contains(RoutingRules.Local))
                    {
                        (_, localModel) = await _owner.ResolveLabProvidersAsync("general", cancellation.Token);
                        cancellation.Token.ThrowIfCancellationRequested();
                        if (localModel == null) throw new InvalidOperationException(T("Δεν υπάρχει τοπικό μοντέλο.", "No local model is available.", "Aucun modèle local disponible.", "Kein lokales Modell verfügbar."));
                    }
                    var models=chosen.ToDictionary(provider=>provider,provider=>_owner.LabRequestedModel(provider,localModel),StringComparer.Ordinal);
                    var workload = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " · " + Guid.NewGuid().ToString("N")[..8];
                    results = store.Load();
                    Show();
                    int completed = 0;
                    int total = checked(lines.Count * chosen.Count);
                    evaluationProgress.Maximum = Math.Max(1, total);
                    await Evaluation.RunAsync(workload, lines, chosen,
                        (provider, prompt, ct) => _owner.CallProviderAsync(provider, localModel, prompt, ct,models[provider]),
                        count => Confirm(T($"Θα γίνουν {count} πραγματικές κλήσεις παρόχων (πιθανή χρέωση). Συνέχεια;", $"{count} real provider calls will be made (they may cost money). Continue?",
                            $"{count} appels réels seront effectués (éventuellement payants). Continuer ?", $"Es erfolgen {count} echte Anbieteraufrufe (möglicherweise kostenpflichtig). Fortfahren?")+
                            "\n\n"+string.Join("\n",models.Select(p=>ModelLabel(p.Key,p.Value)))),
                        cancellation.Token, onResult: result =>
                        {
                            results.Add(result);
                            chosenWorkload=workload;
                            if (results.Count > EvalStore.MaxStored) results.RemoveRange(0, results.Count - EvalStore.MaxStored);
                            // Keep paid/completed responses even when the remaining batch is cancelled.
                            store.Save(results);
                            if (!_closing.IsCancellationRequested)
                            {
                                evaluationProgress.Value = ++completed;
                                evaluationStatus.Text = $"{completed} / {total}";
                                Show();
                            }
                        },requestedModels:models);
                }
                catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
                {
                    if (!_closing.IsCancellationRequested)
                        evaluationStatus.Text = T("Ακυρώθηκε. Οι καταγεγραμμένες κλήσεις διατηρούνται.",
                            "Cancelled. Recorded calls are retained.", "Annulé. Les appels enregistrés sont conservés.",
                            "Abgebrochen. Erfasste Aufrufe bleiben erhalten.");
                }
                finally
                {
                    activeEvaluation = null;
                    prompts.IsEnabled = true;
                    if(!_closing.IsCancellationRequested)Show();
                    foreach (var check in checks) check.IsEnabled = true;
                    cancelEvaluation.IsEnabled = false;
                    EvaluationGate.Release();
                }
            }), cancelEvaluation));
            panel.Children.Add(evaluationStatus);
            panel.Children.Add(evaluationProgress);
            panel.Children.Add(Label(T("Επιλεγμένη αξιολόγηση — επιτυχία και χρόνος, όχι βαθμός ποιότητας",
                "Selected evaluation — success and latency, not quality scores",
                "Évaluation choisie — réussite et latence, pas une note de qualité",
                "Gewählte Bewertung — Erfolg und Latenz, keine Qualitätsnote"), true));
            panel.Children.Add(workloadPicker);
            panel.Children.Add(metrics);
            panel.Children.Add(summary);
            panel.Children.Add(list);
            panel.Children.Add(reply);
            panel.Children.Add(Label(T("Συμφωνία πραγματικής χρέωσης επιλεγμένης κλήσης","Reconcile actual charge for selected call",
                "Rapprocher le coût réel de l’appel sélectionné","Tatsächliche Kosten des gewählten Aufrufs abgleichen"),true));
            panel.Children.Add(Label(T("Τα ποσά εισάγονται από πραγματική χρέωση ανά κλήση, όχι από εκτίμηση tokens. Μην εισάγετε στοιχεία λογαριασμού.",
                "Enter actual per-call billed amounts, not token estimates. Do not enter account details.",
                "Saisissez les montants réellement facturés par appel, pas des estimations. N’entrez pas de données de compte.",
                "Tatsächlich abgerechnete Einzelbeträge eingeben, keine Token-Schätzung. Keine Kontodaten eingeben.")));
            panel.Children.Add(Row(Label(T("Ποσό","Amount","Montant","Betrag")),billingAmount,
                Label(T("Νόμισμα (π.χ. EUR)","Currency (e.g. EUR)","Devise (p. ex. EUR)","Währung (z. B. EUR)")),billingCurrency,billingSource));
            panel.Children.Add(Row(saveBilling,clearBilling));panel.Children.Add(billingStatus);
            panel.Children.Add(Row(Label(T("Ο βαθμός σου  ", "Your rating  ", "Votre note  ", "Ihre Note  ")), rating,
                Action(T("Εξαγωγή επιλεγμένης αξιολόγησης CSV…", "Export selected evaluation CSV…", "Exporter l’évaluation choisie CSV…", "Gewählte Bewertung als CSV exportieren…"), () =>
                {
                    if(activeEvaluation!=null||visibleResults.Count==0)return;
                    if (SavePath("evaluation.csv", "CSV|*.csv") is { } path) File.WriteAllText(path, Evaluation.ToCsv(visibleResults), new System.Text.UTF8Encoding(true));
                }),
                Action(T("Εξαγωγή όλων CSV…", "Export all CSV…", "Exporter tout CSV…", "Alle als CSV exportieren…"), () =>
                {
                    if(activeEvaluation!=null||results.Count==0)return;
                    if (SavePath("all-evaluations.csv", "CSV|*.csv") is { } path) File.WriteAllText(path, Evaluation.ToCsv(results), new System.Text.UTF8Encoding(true));
                }),
                Action(T("Διαγραφή αποτελεσμάτων", "Delete results", "Supprimer les résultats", "Ergebnisse löschen"), () =>
                {
                    if (!EvaluationGate.Wait(0)) return;
                    try
                    {
                        if (!Confirm(T("Οριστική διαγραφή των αποτελεσμάτων;", "Permanently delete the results?", "Supprimer définitivement les résultats ?", "Ergebnisse endgültig löschen?"))) return;
                        store.Purge();
                        results.Clear();
                        Show();
                    }
                    finally { EvaluationGate.Release(); }
                })));
            return panel;
        }

        // ---------- πελάτες πύλης ----------

        private UIElement BuildClients()
        {
            var list = new ListBox { MinHeight = 80, MaxHeight = 220 };
            AutomationProperties.SetName(list, T("Πελάτες", "Clients", "Clients", "Clients"));
            list.SetResourceReference(Control.BackgroundProperty, "PaperBrush");
            list.SetResourceReference(Control.ForegroundProperty, "InkBrush");
            var name = Box(T("Όνομα εφαρμογής", "Application name", "Nom de l'application", "Anwendungsname"));
            CheckBox Check(string text, bool on)
            {
                var check = new CheckBox { Content = text, IsChecked = on, Margin = new Thickness(0, 6, 16, 0) };
                check.SetResourceReference(Control.ForegroundProperty, "InkBrush");
                return check;
            }
            var local = Check(T("Τοπικό μοντέλο", "Local model", "Modèle local", "Lokales Modell"), true);
            var remote = Check(T("Απομακρυσμένοι πάροχοι (πιθανή χρέωση)", "Remote providers (may cost money)", "Fournisseurs distants (éventuellement payants)", "Externe Anbieter (evtl. kostenpflichtig)"), false);

            var status=Label("");
            AutomationProperties.SetLiveSetting(status,AutomationLiveSetting.Polite);
            var view=new List<GatewayClientGrant>();
            void Show(string? selectedName=null)
            {
                view=_owner._gatewayClients.ToList();
                list.ItemsSource=view.Select(c=>$"{c.Name} · "+T("Τοπικό","Local","Local","Lokal")+
                    $": {(c.AllowLocal?"✓":"✗")} · "+T("Απομακρυσμένο","Remote","Distant","Extern")+$": {(c.AllowRemote?"✓":"✗")}").ToList();
                list.SelectedIndex=view.FindIndex(c=>c.Name==selectedName);
                status.Text=_owner._gatewayStartError!=null?L.GatewayStartFailed(_owner._gatewayStartError):
                    (_owner._gatewayRequireAuthorization||view.Count>0||!string.IsNullOrEmpty(_owner._gatewayAccessTokenHash))?
                    T("Ανώνυμη πρόσβαση αποκλεισμένη.","Anonymous access blocked.","Accès anonyme bloqué.","Anonymer Zugriff gesperrt."):
                    T("Παλαιά λειτουργία loopback χωρίς token.","Legacy loopback without token.","Mode loopback ancien sans jeton.","Alter Loopback-Modus ohne Token.");
            }
            GatewayClientGrant? Selected()=>list.SelectedIndex>=0&&list.SelectedIndex<view.Count?view[list.SelectedIndex]:null;
            bool Commit(List<GatewayClientGrant> proposed,string? selection=null)
            {
                if(!_owner.TryChangeGatewayCredentials(proposed,_owner._gatewayAccessTokenHash))
                {
                    status.Text=T("Η αλλαγή δεν αποθηκεύτηκε. Τα προηγούμενα δικαιώματα διατηρήθηκαν.",
                        "Change not saved. Previous permissions retained.","Modification non enregistrée. Droits précédents conservés.",
                        "Änderung nicht gespeichert. Bisherige Rechte bleiben erhalten.");
                    return false;
                }
                Show(selection);return true;
            }
            bool Copy(string token)
            {
                try{Clipboard.SetText(token);return true;}
                catch(System.Runtime.InteropServices.ExternalException){status.Text=L.AnywhereClipboardUnavailable;return false;}
            }
            list.SelectionChanged+=(_,_)=>{
                if(Selected() is not {} client)return;
                local.IsChecked=client.AllowLocal;remote.IsChecked=client.AllowRemote;
            };
            Show();

            return Stack(Label(T("Κάθε εφαρμογή έχει δικό της token. Η ανάκληση του τελευταίου token δεν επιτρέπει ανώνυμη πρόσβαση.",
                    "Each application has its own token. Revoking the last token does not allow anonymous access.",
                    "Chaque application a son jeton. Révoquer le dernier jeton n’autorise pas l’accès anonyme.",
                    "Jede Anwendung hat ein eigenes Token. Der Widerruf des letzten Tokens erlaubt keinen anonymen Zugriff.")),
                Label(T("kombos-local: μόνο τοπικά · kombos-auto: απομακρυσμένοι · kombos-local-first: πρώτα τοπικά, μετά απομακρυσμένα μόνο με τα δύο δικαιώματα και ρητή επιλογή (πιθανή χρέωση).",
                    "kombos-local: local only · kombos-auto: remote · kombos-local-first: local first, then remote only with both grants and explicit route selection (may cost money).",
                    "kombos-local : local uniquement · kombos-auto : distant · kombos-local-first : local puis distant avec les deux droits et choix explicite (coût possible).",
                    "kombos-local: nur lokal · kombos-auto: extern · kombos-local-first: zuerst lokal, danach extern nur mit beiden Rechten und ausdrücklicher Auswahl (mögliche Kosten).")),
                list, Label(T("Όνομα νέας εφαρμογής","New application name","Nom de la nouvelle application","Name der neuen Anwendung")),name,Row(local,remote),
                Row(Action(T("Προσθήκη και αντιγραφή token","Add and copy token","Ajouter et copier le jeton","Hinzufügen und Token kopieren"),()=>{
                    if(_owner._gatewayClients.Count>=GatewayClientGrant.MaxClients||!GatewayClientGrant.ValidName(name.Text,_owner._gatewayClients))
                    {status.Text=T("Μη έγκυρο ή διπλό όνομα.","Invalid or duplicate name.","Nom invalide ou en double.","Ungültiger oder doppelter Name.");return;}
                    if(local.IsChecked!=true&&remote.IsChecked!=true)return;
                    var token=GatewayServer.CreateAccessToken();
                    if(!Copy(token))return;
                    var grant=new GatewayClientGrant(name.Text.Trim(),GatewayServer.HashAccessToken(token),remote.IsChecked==true,local.IsChecked==true);
                    var proposed=_owner._gatewayClients.Append(grant).ToList();
                    if(Commit(proposed,grant.Name)){name.Clear();MessageBox.Show(this,L.GatewayTokenCopied);}
                }),
                Action(T("Αλλαγή δικαιωμάτων","Update permissions","Modifier les droits","Berechtigungen ändern"),()=>{
                    if(Selected() is not {} client||!_owner._gatewayClients.Contains(client))return;
                    if(local.IsChecked!=true&&remote.IsChecked!=true)return;
                    var updated=client with{AllowLocal=local.IsChecked==true,AllowRemote=remote.IsChecked==true};
                    if(updated==client)return;
                    if(!Confirm(T("Αλλαγή δικαιωμάτων του επιλεγμένου πελάτη;","Change permissions for selected client?",
                        "Modifier les droits du client sélectionné ?","Berechtigungen des gewählten Clients ändern?")))return;
                    Commit(_owner._gatewayClients.Select(c=>c==client?updated:c).ToList(),client.Name);
                }),
                Action(T("Ανανέωση token","Rotate token","Renouveler le jeton","Token erneuern"),()=>{
                    if(Selected() is not {} client||!_owner._gatewayClients.Contains(client))return;
                    if(!Confirm(T("Το προηγούμενο token θα πάψει να ισχύει.","The old token will stop working.",
                        "L’ancien jeton cessera de fonctionner.","Das alte Token wird ungültig.")))return;
                    var token=GatewayServer.CreateAccessToken();
                    if(!Copy(token))return;
                    var updated=client with{TokenHash=GatewayServer.HashAccessToken(token)};
                    if(Commit(_owner._gatewayClients.Select(c=>c==client?updated:c).ToList(),client.Name))
                        MessageBox.Show(this,L.GatewayTokenCopied);
                }),
                Action(T("Ανάκληση επιλεγμένου","Revoke selected","Révoquer la sélection","Auswahl widerrufen"),()=>{
                    if(Selected() is not {} client||!_owner._gatewayClients.Contains(client))return;
                    if(!Confirm(T("Ανάκληση token; Η ανώνυμη πρόσβαση θα παραμείνει αποκλεισμένη.",
                        "Revoke token? Anonymous access will remain blocked.","Révoquer le jeton ? L’accès anonyme restera bloqué.",
                        "Token widerrufen? Anonymer Zugriff bleibt gesperrt.")))return;
                    Commit(_owner._gatewayClients.Where(c=>c!=client).ToList());
                })),status);
        }

        // ---------- μνήμη ----------

        private UIElement BuildMemory()
        {
            var facts = Box(T("Κοινή μνήμη", "Shared memory", "Mémoire partagée", "Gemeinsamer Speicher"), 12, readOnly: true);
            void Show() => facts.Text = string.Join("\n", _owner.MemoryFacts.Select(f => "• " + f));
            Show();
            return Stack(Label(T("Ό,τι στέλνεται σε κάθε πάροχο μαζί με τις οδηγίες σου.", "What is sent to every provider along with your instructions.", "Ce qui est envoyé à chaque fournisseur avec vos instructions.", "Was mit Ihren Anweisungen an jeden Anbieter geht.")), facts,
                Row(Action(T("Εξαγωγή…", "Export…", "Exporter…", "Exportieren…"), () =>
                    {
                        if (SavePath("kombos-memory.json", "JSON|*.json") is { } path) File.WriteAllText(path, HiveMemoryStore.Export(_owner.MemoryFacts));
                    }),
                    Action(T("Εισαγωγή…", "Import…", "Importer…", "Importieren…"), () =>
                    {
                        var dialog = new Microsoft.Win32.OpenFileDialog { Filter = "JSON|*.json" };
                        if (dialog.ShowDialog(this) != true) return;
                        if (new FileInfo(dialog.FileName).Length > 2 * 1024 * 1024) throw new InvalidOperationException("2 MB max.");
                        var merged = HiveMemoryStore.Merge(_owner.MemoryFacts, File.ReadAllText(dialog.FileName));
                        var added = merged.Count - _owner.MemoryFacts.Count;
                        if (added == 0 || !Confirm(T($"Να προστεθούν {added} στοιχεία; Θα στέλνονται στους παρόχους.", $"Add {added} items? They will be sent to providers.",
                                $"Ajouter {added} éléments ? Ils seront envoyés aux fournisseurs.", $"{added} Einträge hinzufügen? Sie werden an Anbieter gesendet."))) return;
                        _owner.ReplaceMemory(merged);
                        Show();
                    })));
        }
    }
}
