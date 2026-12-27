using System.Diagnostics;
using System.Text.Json;
using System.Xml.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using Kombos.Data;
using Kombos.Localization;
using Kombos.Models;
using Kombos.Services;
using Kombos.Services.Lab;

namespace Kombos.Linux;

// Native Linux host of the existing catalog, language, chat and research engines.
// No remote provider, plugin execution or Windows credential import is enabled in this first increment.
internal sealed class MainWindow : Window
{
    private readonly List<Conversation> _conversations;
    private List<KombosProject> _projects = new();
    private string? _selectedProjectId;
    private bool _projectCatalogUnavailable;
    private StackPanel _projectNav = null!;
    private TextBlock _projectHeading = null!;
    private Conversation _current = new();
    private bool _dark, _busy;
    private string _category = Catalog.Categories.First().Id;
    private string _draft = "", _query = "", _chosenModel = "";
    private List<string> _localModels = new();
    private long _tokens;
    private CancellationTokenSource? _request;
    private readonly Dictionary<string, IBrush> _palette = new();
    private TextBox _input = null!, _search = null!;
    private StackPanel _chat = null!, _history = null!;
    private WrapPanel _tools = null!;
    private TextBlock _status = null!, _usage = null!;
    private ComboBox _model = null!;
    private Button _send = null!, _cancel = null!;

    public MainWindow()
    {
        Width = 1280; Height = 880; MinWidth = 900; MinHeight = 660;
        try
        {
            using var icon = AssetLoader.Open(new Uri("avares://Kombos.Linux/Assets/kombos.ico"));
            Icon = new WindowIcon(icon);
        }
        catch (Exception ex) { Console.Error.WriteLine("Native icon load: " + ex.GetType().Name); }
        LoadPreferences();
        _conversations = ConversationStore.Load().Where(c => c != null && c.History != null).ToList();
        try { _projects = ProjectsListStore.LoadStrict(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        { _projectCatalogUnavailable = true; Console.Error.WriteLine("Project catalog unavailable: " + ex.GetType().Name); }
        _current = _conversations.FirstOrDefault() ?? new Conversation();
        Closing += (_, _) => _request?.Cancel();
        Rebuild();
    }

    private sealed class LinuxPreferences
    {
        public bool Dark { get; set; }
        public string Language { get; set; } = "EL";
    }
    private static string PreferencePath => Path.Combine(AppPaths.Root,"linux-appearance.json");
    private void LoadPreferences()
    {
        try
        {
            var saved=JsonFile.Load<LinuxPreferences>(PreferencePath);
            if(saved==null)return;
            _dark=saved.Dark;
            if(Enum.TryParse<Lang>(saved.Language,out var lang)&&Enum.IsDefined(lang))L.Current=lang;
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or JsonException)
        { Console.Error.WriteLine("Appearance preferences unavailable: "+ex.GetType().Name); }
    }
    private void SavePreferences()
    {
        try { JsonFile.Save(PreferencePath,new LinuxPreferences{Dark=_dark,Language=L.Current.ToString()}); }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or JsonException)
        { Console.Error.WriteLine("Appearance preferences not saved: "+ex.GetType().Name); }
    }
    private static string T(string el,string en,string fr,string de) => L.PickToolText(el,en,fr,de);
    private IBrush B(string name) => _palette[name];

    private void ReadPalette()
    {
        using var stream = typeof(MainWindow).Assembly.GetManifestResourceStream(_dark ? "Kombos.Palette.Dark" : "Kombos.Palette.Light")
            ?? throw new InvalidOperationException("Missing canonical theme.");
        _palette.Clear();
        foreach (var node in XDocument.Load(stream).Descendants().Where(n => n.Name.LocalName == "SolidColorBrush"))
        {
            var key = node.Attributes().FirstOrDefault(a => a.Name.LocalName == "Key")?.Value;
            var color = node.Attribute("Color")?.Value;
            if (key != null && color != null && color.StartsWith('#'))
                _palette[key] = new SolidColorBrush(Color.Parse(color));
        }
    }

    private TextBlock Text(string value, double size = 14, bool soft = false) => new()
    {
        Text = value, FontSize = size, Foreground = B(soft ? "InkSoftBrush" : "InkBrush"),
        TextWrapping = TextWrapping.Wrap
    };
    private Button ActionButton(string label, Action action, bool sidebar = false)
    {
        var b = new Button { Content = label, Padding = new Thickness(10,6),
            HorizontalAlignment = sidebar ? HorizontalAlignment.Stretch : HorizontalAlignment.Left,
            HorizontalContentAlignment = HorizontalAlignment.Left };
        if (sidebar)
        {
            b.Background = Brushes.Transparent; b.Foreground = Brushes.White;
            b.Content = new TextBlock { Text=label, TextWrapping=TextWrapping.Wrap, Foreground=Brushes.White,
                FontSize=13, MaxWidth=146 };
            ToolTip.SetTip(b,label);
        }
        b.Click += (_, _) => action();
        return b;
    }
    private static void Add(Grid g, Control c, int row, int col = 0)
    {
        Grid.SetRow(c,row); Grid.SetColumn(c,col); g.Children.Add(c);
    }

    private void Rebuild()
    {
        if (_busy) return;
        if (_input != null) _draft = _input.Text ?? "";
        if (_search != null) _query = _search.Text ?? "";
        if (_model?.SelectedItem is string m) _chosenModel = m;
        ReadPalette();
        RequestedThemeVariant = _dark ? ThemeVariant.Dark : ThemeVariant.Light;
        Title = L.HeaderTitle + " — Linux · 5.0.0";
        Background = B("PaperBrush");
        var root = new Grid { ColumnDefinitions = new ColumnDefinitions("190,*") };
        var side = new StackPanel { Spacing = 6, Margin = new Thickness(12,18) };
        var brand = Text(L.HeaderTitle,24); brand.Foreground = Brushes.White; brand.FontWeight = FontWeight.Bold;
        // Render the exact application icon when the platform decoder supports its ICO format.
        try
        {
            using var iconStream=AssetLoader.Open(new Uri("avares://Kombos.Linux/Assets/kombos.ico"));
            var logo=new Avalonia.Media.Imaging.Bitmap(iconStream);
            side.Children.Add(new Image {Source=logo,Width=44,Height=44,HorizontalAlignment=HorizontalAlignment.Left});
        }
        catch(Exception ex) { Console.Error.WriteLine("Brand image unavailable: "+ex.GetType().Name); }
        side.Children.Add(brand);
        side.Children.Add(new TextBlock { Text="GS App Labs · 5.0.0", Foreground=Brushes.White, FontSize=11 });
        side.Children.Add(ActionButton(L.NewChatButton, () => StartNewConversation(),true));
        side.Children.Add(ActionButton(T("Εμφάνιση","Appearance","Apparence","Darstellung")+" · "+(_dark?"Dark":"Light"), () => { if(_busy)return; _dark = !_dark; SavePreferences(); Rebuild(); },true));
        side.Children.Add(ActionButton(T("Γλώσσα","Language","Langue","Sprache")+" · "+L.Current, () => { if (_busy) return; L.Current = L.Next; SavePreferences(); Rebuild(); },true));
        side.Children.Add(ActionButton(L.PromptLibraryTitle, () => _ = ShowPromptsAsync(),true));
        side.Children.Add(ActionButton(T("Εργαστήριο","Lab","Atelier","Werkstatt"), () => _ = ShowLabAsync(),true));
        side.Children.Add(ActionButton(T("Έρευνα","Research","Recherche","Recherche"), () => _ = ShowResearchAsync(),true));
        side.Children.Add(new TextBlock { Text=L.ProjectsSectionLabel, Foreground=Brushes.White, Margin=new Thickness(0,10,0,2), TextWrapping=TextWrapping.Wrap });
        side.Children.Add(ActionButton(L.ProjectsNewButton,()=>_ = EditProjectsAsync(),true));
        _projectNav=new StackPanel {Spacing=2}; side.Children.Add(_projectNav);
        side.Children.Add(new TextBlock { Text=L.HistoryTitle, Foreground=Brushes.White, Margin=new Thickness(0,10,0,2), TextWrapping=TextWrapping.Wrap });
        _history = new StackPanel { Spacing=3 };
        side.Children.Add(_history);
        var sideBorder = new Border { Background=B("SidebarBrush"), Child=new ScrollViewer { Content=side } };
        Add(root,sideBorder,0);
        var body = new Grid { RowDefinitions=new RowDefinitions("Auto,260,Auto,*,Auto"), Margin=new Thickness(24,16), RowSpacing=10 };
        var heading = new StackPanel { Spacing=4 };
        var title = Text(L.HeaderTitle,28); title.FontWeight=FontWeight.Bold;
        heading.Children.Add(title);
        heading.Children.Add(Text(T("Τοπικός agent · εγγενής έκδοση Linux υπό ανάπτυξη","Local agent · native Linux development build","Agent local · version Linux en développement","Lokaler Agent · Linux-Entwicklungsversion"),13,true));
        var provider = new StackPanel { Orientation=Orientation.Horizontal, Spacing=8 };
        _model = new ComboBox { MinWidth=220, ItemsSource=_localModels };
        if (_localModels.Contains(_chosenModel)) _model.SelectedItem=_chosenModel;
        else if (_localModels.Count>0) _model.SelectedIndex=0;
        provider.Children.Add(_model);
        provider.Children.Add(ActionButton(T("Εντοπισμός Ollama","Discover Ollama","Détecter Ollama","Ollama erkennen"), () => _ = DiscoverAsync()));
        heading.Children.Add(provider);
        _projectHeading=Text("",12,true); heading.Children.Add(_projectHeading);
        Add(body,heading,0);

        var chatGrid = new Grid { RowDefinitions=new RowDefinitions("*,Auto"), RowSpacing=6 };
        _chat = new StackPanel { Spacing=8 };
        Add(chatGrid,new ScrollViewer { Content=_chat, VerticalScrollBarVisibility=ScrollBarVisibility.Auto },0);
        var compose = new Grid { ColumnDefinitions=new ColumnDefinitions("*,Auto,Auto"), ColumnSpacing=8 };
        _input = new TextBox { Text=_draft, AcceptsReturn=true, MinHeight=48, MaxHeight=100,
            PlaceholderText=T("Μήνυμα στον τοπικό agent","Message the local agent","Message à l’agent local","Nachricht an lokalen Agenten"),
            TextWrapping=TextWrapping.Wrap };
        _send=ActionButton(L.SendButton,()=>_ = SendAsync());
        _send.Background=B("ClaudeBrush"); _send.Foreground=Brushes.White;
        _cancel=ActionButton(T("Διακοπή","Stop","Arrêter","Stopp"),()=>_request?.Cancel()); _cancel.IsEnabled=false;
        Add(compose,_input,0); Add(compose,_send,0,1); Add(compose,_cancel,0,2);
        Add(chatGrid,compose,1);
        Add(body,new Border { Background=B("PanelBrush"),BorderBrush=B("LineBrush"),BorderThickness=new Thickness(1),
            CornerRadius=new CornerRadius(8),Padding=new Thickness(12),Child=chatGrid },1);

        var categories=new WrapPanel();
        foreach (var c in Catalog.Categories)
        {
            var b=ActionButton(c.Icon+" "+T(c.Label,c.LabelEn,c.LabelFr,c.LabelDe),()=>{ _category=c.Id; RenderTools(); });
            b.Margin=new Thickness(0,0,4,4); b.Foreground=B(c.BrushKey); categories.Children.Add(b);
        }
        var tabRow=new Grid { ColumnDefinitions=new ColumnDefinitions("*,180"), ColumnSpacing=8 };
        Add(tabRow,categories,0);
        _search=new TextBox { Text=_query, PlaceholderText=L.ToolSearchPlaceholder, VerticalAlignment=VerticalAlignment.Top };
        _search.TextChanged+=(_,_)=>RenderTools();
        Add(tabRow,_search,0,1);
        Add(body,tabRow,2);
        _tools=new WrapPanel { Orientation=Orientation.Horizontal };
        Add(body,new ScrollViewer { Content=_tools, VerticalScrollBarVisibility=ScrollBarVisibility.Auto },3);
        var footer=new Grid { ColumnDefinitions=new ColumnDefinitions("*,Auto"), ColumnSpacing=8 };
        _status=Text(T("Έτοιμο · τοπική λειτουργία","Ready · local only","Prêt · local uniquement","Bereit · nur lokal"),12,true);
        _usage=Text("0 tokens",12,true);
        Add(footer,_status,0); Add(footer,_usage,0,1); Add(body,footer,4);
        Add(root,body,0,1);
        Content=root;
        RenderProjectNav(); RenderChat(); RenderHistory(); RenderTools(); UpdateUsage();
    }

    private void StartNewConversation()
    {
        if(_busy)return;
        _current=new Conversation {ProjectId=_selectedProjectId};
        _draft="";
        _input.Text="";
        RenderChat();
        RenderProjectHeading();
    }

    private void SelectProject(string? id)
    {
        if(_busy)return;
        _selectedProjectId=id;
        _current=_conversations.Where(c=>id==null||c.ProjectId==id)
            .OrderByDescending(c=>c.UpdatedAtUtc).FirstOrDefault() ?? new Conversation {ProjectId=id};
        _input.Text="";
        RenderProjectNav(); RenderHistory(); RenderChat();
    }

    private void RenderProjectHeading()
    {
        if(_projectHeading==null)return;
        var active=_projects.FirstOrDefault(p=>p.Id==_current.ProjectId);
        _projectHeading.Text=active==null
            ? T("Χωρίς ενεργό έργο","No active project","Aucun projet actif","Kein aktives Projekt")
            : L.ProjectsSectionLabel+": "+active.Name;
    }

    private void RenderProjectNav()
    {
        _projectNav.Children.Clear();
        _projectNav.Children.Add(ActionButton((_selectedProjectId==null?"✓ ":"")+L.ProjectsAllChip,()=>SelectProject(null),true));
        foreach(var project in _projects.OrderBy(p=>p.Name,StringComparer.CurrentCultureIgnoreCase))
            _projectNav.Children.Add(ActionButton((_selectedProjectId==project.Id?"✓ ":"")+project.Name,()=>SelectProject(project.Id),true));
        RenderProjectHeading();
    }

    private void RenderHistory()
    {
        _history.Children.Clear();
        foreach (var c in _conversations.Where(c=>_selectedProjectId==null||c.ProjectId==_selectedProjectId)
            .OrderByDescending(c=>c.UpdatedAtUtc).Take(50))
            _history.Children.Add(ActionButton(c.Title,()=>{ if(_busy)return; _current=c; _input.Text=""; RenderChat(); RenderProjectHeading(); },true));
    }

    private async Task EditProjectsAsync()
    {
        if(_busy)return;
        if(_projectCatalogUnavailable)
        {
            _status.Text=T("Ο κατάλογος έργων δεν διαβάζεται. Δεν έγινε αντικατάσταση δεδομένων.","Project catalog unreadable; data has not been overwritten.","Catalogue illisible ; aucune donnée remplacée.","Projektkatalog nicht lesbar; keine Daten überschrieben.");
            return;
        }
        var w=new Window {Title=L.ProjectsSectionLabel,Width=620,Height=510,MinWidth=480,WindowStartupLocation=WindowStartupLocation.CenterOwner};
        var panel=new StackPanel {Spacing=10,Margin=new Thickness(18)};
        var existing=new ComboBox {HorizontalAlignment=HorizontalAlignment.Stretch};
        var name=new TextBox {MaxLength=100};
        var instructions=new TextBox {AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,MinHeight=100,MaxLength=8000};
        var status=Text("",12,true);
        var editList=_projects.OrderBy(p=>p.Name,StringComparer.CurrentCultureIgnoreCase).ToList();
        var labels=new List<string>{T("Νέο έργο","New project","Nouveau projet","Neues Projekt")};
        labels.AddRange(editList.Select(p=>p.Name));
        existing.ItemsSource=labels;
        existing.SelectionChanged+=(_,_)=>{
            var i=existing.SelectedIndex-1;
            name.Text=i>=0&&i<editList.Count?editList[i].Name:"";
            instructions.Text=i>=0&&i<editList.Count?editList[i].Instructions:"";
        };
        existing.SelectedIndex=0;
        panel.Children.Add(existing);
        panel.Children.Add(Text(T("Όνομα","Name","Nom","Name")));
        panel.Children.Add(name);
        panel.Children.Add(Text(T("Οδηγίες έργου (μόνο στον επιλεγμένο τοπικό agent κατά την αποστολή)","Project instructions (only sent to the selected local agent on Send)","Instructions du projet (envoyées uniquement à l’agent local choisi)","Projektanweisungen (nur beim Senden an den gewählten lokalen Agenten)"),13));
        panel.Children.Add(instructions);
        panel.Children.Add(ActionButton(T("Αποθήκευση","Save","Enregistrer","Speichern"),()=>{
            try
            {
                var title=(name.Text??"").Trim();
                if(title.Length is 0 or >100){status.Text=T("Απαιτείται όνομα","Name required","Nom requis","Name erforderlich");return;}
                var i=existing.SelectedIndex-1;
                var previous=i>=0&&i<editList.Count?editList[i]:null;
                var updated=new KombosProject {Id=previous?.Id??Guid.NewGuid().ToString("N"),Name=title,
                    Instructions=instructions.Text??"",CreatedAtUtc=previous?.CreatedAtUtc??DateTime.UtcNow.ToString("O")};
                var next=_projects.Where(p=>p.Id!=updated.Id).Append(updated).ToList();
                ProjectsListStore.SaveStrict(next);
                _projects=next;
                SelectProject(updated.Id);
                w.Close();
            }
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or JsonException)
            {status.Text=T("Αποτυχία αποθήκευσης έργου","Project save failed","Échec de l’enregistrement","Projekt konnte nicht gespeichert werden");}
        }));
        panel.Children.Add(status);
        w.Content=new ScrollViewer {Content=panel};
        await w.ShowDialog(this);
    }

    private void RenderChat()
    {
        _chat.Children.Clear();
        foreach (var turn in _current.History.Where(t=>t!=null))
        {
            var item=new StackPanel { Spacing=4 };
            var who=Text(turn.Role=="user" ? T("Εσύ","You","Vous","Du") : "Ollama",12,true);
            who.FontWeight=FontWeight.SemiBold;
            item.Children.Add(who); item.Children.Add(Text(turn.Content));
            _chat.Children.Add(new Border { Background=B("PaperBrush"), CornerRadius=new CornerRadius(6),
                Padding=new Thickness(10), Child=item });
        }
    }

    private void RenderTools()
    {
        if (_tools == null || _search == null) return;
        _tools.Children.Clear();
        var q=(_search.Text??"").Trim();
        foreach (var item in Catalog.Tools.Where(t=>t.CategoryId==_category))
        {
            var description=T(item.Description,item.DescriptionEn,item.DescriptionFr,item.DescriptionDe);
            if(q.Length>0 && !item.Name.Contains(q,StringComparison.OrdinalIgnoreCase) && !description.Contains(q,StringComparison.OrdinalIgnoreCase))continue;
            var content=new StackPanel { Spacing=6 };
            var title=Text(item.Name,16);title.FontWeight=FontWeight.Bold;content.Children.Add(title);
            content.Children.Add(Text(description,13));
            content.Children.Add(Text(T(item.Free,item.FreeEn,item.FreeFr,item.FreeDe),12,true));
            var open=ActionButton(T("Ιστότοπος","Website","Site web","Webseite"),()=>{
                if(!UrlSafety.IsSafeWebUrl(item.Url))return;
                try { Process.Start(new ProcessStartInfo(item.Url){UseShellExecute=true}); }
                catch { _status.Text=T("Αδυναμία ανοίγματος","Cannot open link","Lien indisponible","Link konnte nicht geöffnet werden"); }
            });
            content.Children.Add(open);
            _tools.Children.Add(new Border { Width=230,Margin=new Thickness(0,0,10,10),
                BorderBrush=B("LineBrush"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(8),
                Padding=new Thickness(12),Background=B("PanelBrush"),Child=content });
        }
    }

    private void Busy(bool busy)
    {
        _busy=busy; _send.IsEnabled=!busy; _cancel.IsEnabled=busy; _model.IsEnabled=!busy;
    }
    private void UpdateUsage() => _usage.Text=_tokens.ToString("N0")+" tokens";
    private async Task DiscoverAsync()
    {
        if(_busy)return;
        Busy(true);
        using var cts=new CancellationTokenSource(TimeSpan.FromSeconds(8)); _request=cts;
        try
        {
            _localModels=await LocalCapabilities.ModelsAsync(cts.Token);
            _model.ItemsSource=_localModels;
            if(_localModels.Count>0)_model.SelectedIndex=0;
            _status.Text=_localModels.Count>0 ? _localModels.Count+" local model(s)" : T("Δεν βρέθηκε τοπικό μοντέλο","No local model found","Aucun modèle local","Kein lokales Modell");
        }
        catch(OperationCanceledException){_status.Text=T("Ακυρώθηκε","Cancelled","Annulé","Abgebrochen");}
        catch(Exception){_status.Text=T("Αποτυχία εντοπισμού","Local discovery failed","Échec de détection","Erkennung fehlgeschlagen");}
        finally{_request=null;Busy(false);}
    }
    private async Task SendAsync()
    {
        if(_busy)return;
        var prompt=(_input.Text??"").Trim();
        var model=_model.SelectedItem as string;
        if(!LocalGatewayClient.ValidModel(model)||prompt.Length is 0 or >16000)
        {
            _status.Text=T("Επίλεξε τοπικό μοντέλο και έγκυρο μήνυμα","Select a local model and valid message","Choisir un modèle local et un message valide","Lokales Modell und gültige Nachricht auswählen");
            return;
        }
        Busy(true);
        using var cts=new CancellationTokenSource(TimeSpan.FromSeconds(120)); _request=cts;
        try
        {
            var turn=new ChatTurn {Role="user",Content=prompt};
            var history=_current.History.Where(t=>t!=null&&(t.Role=="user"||t.Role=="assistant")).TakeLast(40).Append(turn).ToList();
            // The existing client accepts only the fixed loopback endpoint, no redirects/proxy.
            var project=_projects.FirstOrDefault(p=>p.Id==_current.ProjectId);
            // Project instructions are user-owned and only sent on the explicit local Send action.
            var systemPrompt="You are the local Kombos assistant.";
            if(project!=null&&!string.IsNullOrWhiteSpace(project.Instructions))
                systemPrompt+="\n\nProject instructions:\n"+project.Instructions;
            var result=await LocalGatewayClient.SendAsync(model!,systemPrompt,history,cts.Token);
            _current.History.Add(turn);
            _current.History.Add(new ChatTurn {Role="assistant",Content=result.ReplyText});
            _current.Title=string.IsNullOrWhiteSpace(_current.Title)?prompt[..Math.Min(45,prompt.Length)]:_current.Title;
            _current.UpdatedAtUtc=DateTime.UtcNow.ToString("O");
            if(!_conversations.Contains(_current))_conversations.Add(_current);
            _tokens+=result.InputTokens+result.OutputTokens;
            _input.Text=""; RenderChat(); RenderHistory(); UpdateUsage();
            ConversationStore.WriteAtomic(Path.Combine(AppPaths.Root,"conversations.json"),ConversationStore.Serialize(_conversations));
            _status.Text=T("Ελήφθη τοπική απάντηση","Local response received","Réponse locale reçue","Lokale Antwort erhalten");
        }
        catch(OperationCanceledException){_status.Text=T("Ακυρώθηκε","Cancelled","Annulé","Abgebrochen");}
        catch(Exception){_status.Text=T("Αποτυχία τοπικής κλήσης ή αποθήκευσης","Local request or local save failed","Échec de la requête ou de l’enregistrement","Lokaler Aufruf oder Speicherung fehlgeschlagen");}
        finally{_request=null;Busy(false);}
    }

    private async Task ShowPromptsAsync()
    {
        if(_busy)return;
        var w=new Window { Title=L.PromptLibraryTitle,Width=600,Height=520,WindowStartupLocation=WindowStartupLocation.CenterOwner };
        var panel=new StackPanel { Spacing=6,Margin=new Thickness(12) };
        foreach(var prompt in PromptLibrary.Items)
            panel.Children.Add(ActionButton(T(prompt.Title,prompt.TitleEn,prompt.TitleFr,prompt.TitleDe),()=>{
                _input.Text=T(prompt.Prompt,prompt.PromptEn,prompt.PromptFr,prompt.PromptDe);w.Close();
            }));
        w.Content=new ScrollViewer{Content=panel};
        await w.ShowDialog(this);
    }

    private async Task ShowResearchAsync()
    {
        if(_busy)return;
        var dialog=new ResearchWindow(_dark);
        await dialog.ShowDialog(this);
    }

    private async Task ShowLabAsync()
    {
        if(_busy)return;
        var w=new Window {Title=L.LabTitle,Width=760,Height=660,WindowStartupLocation=WindowStartupLocation.CenterOwner};
        var panel=new StackPanel {Spacing=8,Margin=new Thickness(16)};
        string? root=null;
        var path=Text(T("Επίλεξε φάκελο project","Select a project folder","Choisir un dossier","Projektordner auswählen"),13,true);
        var choose=new Button {Content=T("Φάκελος","Folder","Dossier","Ordner")};
        var templates=WorkflowTemplates.All;
        var combo=new ComboBox {ItemsSource=templates.Select(t=>t.Title).ToList(),SelectedIndex=0,HorizontalAlignment=HorizontalAlignment.Stretch};
        var inputs=new StackPanel {Spacing=6};
        var values=new Dictionary<string,TextBox>();
        var report=new TextBlock {TextWrapping=TextWrapping.Wrap};
        void BuildInputs()
        {
            inputs.Children.Clear();values.Clear();
            if(combo.SelectedIndex<0)return;
            foreach(var input in templates[combo.SelectedIndex].Inputs)
            {
                inputs.Children.Add(Text(input.Label,13));
                var field=new TextBox {Text=input.Example};values[input.Key]=field;inputs.Children.Add(field);
            }
        }
        combo.SelectionChanged+=(_,_)=>BuildInputs();
        BuildInputs();
        choose.Click+=async (_,_)=>{
            try
            {
                var folders=await w.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions{AllowMultiple=false});
                root=folders.FirstOrDefault()?.TryGetLocalPath();
                path.Text=root??"No folder selected";
            }
            catch(Exception){path.Text="Folder selection unavailable";}
        };
        var run=new Button {Content=T("Δοκιμή χωρίς εγγραφή ή κλήση","Dry run · no writes or calls","Simulation sans écriture ni appel","Probelauf ohne Schreiben oder Aufrufe")};
        run.Click+=async (_,_)=>{
            if(root==null||combo.SelectedIndex<0)return;
            var selected=templates[combo.SelectedIndex];
            var arguments=values.ToDictionary(x=>x.Key,x=>x.Value.Text??"");
            var selectedRoot=root;
            run.IsEnabled=false;choose.IsEnabled=false;
            try
            {
                var result=await Task.Run(async ()=>{
                    // Enumerate only the explicitly selected project; do not follow directory links.
                    var files=Directory.EnumerateFiles(selectedRoot,"*",new EnumerationOptions{RecurseSubdirectories=true,
                        AttributesToSkip=FileAttributes.ReparsePoint,IgnoreInaccessible=true,MaxRecursionDepth=8})
                        .Take(2001).Select(p=>Path.GetRelativePath(selectedRoot,p)).ToList();
                    if(files.Count>2000)throw new InvalidOperationException("Project file limit exceeded.");
                    var context=new WorkflowContext{ProjectRoot=selectedRoot,ProjectFiles=files};
                    return await WorkflowEngine.RunAsync(selected,new WorkflowRun{Inputs=arguments},context,dryRun:true);
                });
                report.Text=string.Join("\n\n",result.Select(r=>r.Id+" · "+r.Status+"\n"+r.Output));
            }
            catch(Exception){report.Text="Dry run failed; no write or provider call was permitted.";}
            finally{run.IsEnabled=true;choose.IsEnabled=true;}
        };
        panel.Children.Add(path);panel.Children.Add(choose);panel.Children.Add(combo);panel.Children.Add(inputs);
        panel.Children.Add(run);panel.Children.Add(report);w.Content=new ScrollViewer{Content=panel};await w.ShowDialog(this);
    }
}
