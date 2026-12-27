using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Controls.Shapes;
using Kombos.Localization;
using Kombos.Services.Lab;

namespace Kombos.Linux;

// Native editor of the existing validated immutable workflow draft; it never executes a workflow.
internal sealed class LinuxWorkflowGraphWindow:Window
{
    private static string T(string el,string en,string fr,string de)=>L.PickToolText(el,en,fr,de);
    private WorkflowTemplate _draft;
    private readonly Canvas _canvas=new();
    private readonly StackPanel _links=new(){Spacing=3},_args=new(){Spacing=5};
    private readonly ComboBox _kind=new(){ItemsSource=Enum.GetValues<StepKind>()},_inputPicker=new(),_inputType=new(){ItemsSource=Enum.GetValues<InputType>()};
    private readonly TextBox _title=new(){MaxLength=150},_description=new(){MaxLength=2000,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap},_key=new(){MaxLength=40},_label=new(){MaxLength=150},_example=new(){MaxLength=4000};
    private readonly ComboBox _task=new(){ItemsSource=RoutingRules.Tasks};
    private readonly TextBlock _status=new(){TextWrapping=TextWrapping.Wrap},_selectedLabel=new(){FontWeight=FontWeight.Bold,TextWrapping=TextWrapping.Wrap};
    private readonly Dictionary<string,CheckBox> _dependencies=new();
    private readonly Dictionary<string,TextBox> _arguments=new();
    private string? _selected;
    private bool _refreshing;
    private readonly IBrush _edge,_node,_selectedNode;
    public LinuxWorkflowGraphWindow(WorkflowTemplate template,bool dark)
    {
        _draft=WorkflowStore.Parse(WorkflowStore.ToJson(template));
        Title=T("Γραφικός επεξεργαστής ροής","Workflow graph editor","Éditeur visuel de flux","Visueller Ablaufeditor");
        Width=1050;Height=760;MinWidth=720;MinHeight=500;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        RequestedThemeVariant=dark?ThemeVariant.Dark:ThemeVariant.Light;
        _edge=new SolidColorBrush(Color.Parse(dark?"#94B4CD":"#56758B"));
        _node=new SolidColorBrush(Color.Parse(dark?"#263F55":"#E3EDF4"));
        _selectedNode=new SolidColorBrush(Color.Parse(dark?"#325D7A":"#C5E1F4"));
        var root=new Grid{RowDefinitions=new RowDefinitions("Auto,*,Auto"),Margin=new Thickness(16),RowSpacing=10};
        var toolbar=new WrapPanel();
        toolbar.Children.Add(Action(T("Νέος κόμβος","Add node","Ajouter un nœud","Knoten hinzufügen"),()=>Mutate(()=>WorkflowGraphDraft.AddStep(_draft),true)));
        toolbar.Children.Add(Action(T("Διαγραφή κόμβου","Remove node","Supprimer le nœud","Knoten löschen"),()=>{if(_selected!=null)Mutate(()=>WorkflowGraphDraft.RemoveStep(_draft,_selected),true);}));
        toolbar.Children.Add(Action(T("Χρήση σχεδίου","Use draft","Utiliser le brouillon","Entwurf übernehmen"),Accept));
        toolbar.Children.Add(Action(T("Άκυρο","Cancel","Annuler","Abbrechen"),()=>Close(null)));
        root.Children.Add(toolbar);
        var split=new Grid{ColumnDefinitions=new ColumnDefinitions("3*,2*"),ColumnSpacing=12};
        var graph=new ScrollViewer{Content=_canvas,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        split.Children.Add(graph);
        var inspector=new StackPanel{Spacing=6,Margin=new Thickness(6)};
        void Field(string text,Control c){inspector.Children.Add(new TextBlock{Text=text,TextWrapping=TextWrapping.Wrap});inspector.Children.Add(c);}
        Field(T("Τίτλος","Title","Titre","Titel"),_title);Field(T("Περιγραφή","Description","Description","Beschreibung"),_description);
        Field(T("Εργασία","Task","Tâche","Aufgabe"),_task);
        _title.Text=_draft.Title;_description.Text=_draft.Description;_task.SelectedItem=_draft.Task;
        inspector.Children.Add(new TextBlock{Text=T("Είσοδοι","Inputs","Entrées","Eingaben"),FontWeight=FontWeight.Bold});
        inspector.Children.Add(_inputPicker);
        var inputButtons=new WrapPanel();inputButtons.Children.Add(Action(T("Νέα είσοδος","New input","Nouvelle entrée","Neue Eingabe"),()=>{_inputPicker.SelectedIndex=-1;_key.Text=_label.Text=_example.Text="";_inputType.SelectedItem=InputType.Text;}));
        inputButtons.Children.Add(Action(T("Διαγραφή εισόδου","Remove input","Supprimer l’entrée","Eingabe löschen"),()=>{if(_inputPicker.SelectedItem is string key)Mutate(()=>WorkflowGraphDraft.RemoveInput(_draft,key));}));
        inspector.Children.Add(inputButtons);
        Field(T("Κλειδί","Key","Clé","Schlüssel"),_key);Field(T("Ετικέτα","Label","Libellé","Bezeichnung"),_label);
        Field(T("Τύπος","Type","Type","Typ"),_inputType);Field(T("Παράδειγμα","Example","Exemple","Beispiel"),_example);
        inspector.Children.Add(Action(T("Εφαρμογή εισόδου","Apply input","Appliquer l’entrée","Eingabe übernehmen"),ApplyInput));
        inspector.Children.Add(_selectedLabel);Field(T("Τύπος κόμβου","Node type","Type de nœud","Knotentyp"),_kind);
        inspector.Children.Add(new TextBlock{Text=T("Εξαρτήσεις","Dependencies","Dépendances","Abhängigkeiten")});
        inspector.Children.Add(_links);inspector.Children.Add(new TextBlock{Text=T("Ορίσματα (input/step)","Arguments (input/step)","Arguments (input/step)","Argumente (input/step)")});
        inspector.Children.Add(_args);inspector.Children.Add(Action(T("Εφαρμογή κόμβου","Apply node","Appliquer le nœud","Knoten übernehmen"),ApplyNode));
        var details=new ScrollViewer{Content=inspector,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        Grid.SetColumn(details,1);split.Children.Add(details);Grid.SetRow(split,1);root.Children.Add(split);
        Grid.SetRow(_status,2);root.Children.Add(_status);Content=root;
        _inputPicker.SelectionChanged+=(_,_)=>{if(!_refreshing)LoadInput();};
        _kind.SelectionChanged+=(_,_)=>{if(!_refreshing&&_kind.SelectedItem is StepKind kind)BuildArgs(kind,_arguments.ToDictionary(x=>x.Key,x=>x.Value.Text??""));};
        _selected=_draft.Steps.First().Id;Refresh();
    }
    private Button Action(string label,Action action)
    {
        var b=new Button{Content=label,Margin=new Thickness(0,0,6,5)};
        b.Click+=(_,_)=>{try{action();}catch(Exception ex) when(ex is IOException or ArgumentException or InvalidOperationException){_status.Text=ex.Message;}};
        return b;
    }
    private void Mutate(Func<WorkflowTemplate> change,bool selectLast=false)
    {
        _draft=change();
        if(selectLast)_selected=_draft.Steps.Last().Id;
        if(!_draft.Steps.Any(s=>s.Id==_selected))_selected=_draft.Steps.First().Id;
        _status.Text=T("Επικυρωμένο σχέδιο","Validated draft","Brouillon validé","Validierter Entwurf");Refresh();
    }
    private void Refresh()
    {
        _refreshing=true;
        try
        {
            var layers=WorkflowGraphDraft.Layers(_draft);
            var positions=new Dictionary<string,Point>();
            foreach(var group in _draft.Steps.GroupBy(s=>layers[s.Id]))
            {
                int row=0;foreach(var step in group)positions[step.Id]=new Point(20+group.Key*190,20+row++*92);
            }
            _canvas.Children.Clear();_canvas.Width=positions.Values.Max(p=>p.X)+180;_canvas.Height=positions.Values.Max(p=>p.Y)+85;
            foreach(var step in _draft.Steps)foreach(var dep in step.After)
            {
                var a=positions[dep];var b=positions[step.Id];
                _canvas.Children.Add(new Line{StartPoint=new Point(a.X+150,a.Y+31),EndPoint=new Point(b.X,b.Y+31),Stroke=_edge,StrokeThickness=2,IsHitTestVisible=false});
            }
            foreach(var step in _draft.Steps)
            {
                var id=step.Id;var at=positions[id];
                var node=Action(id+"\n"+step.Kind,()=>{_selected=id;Refresh();});
                node.Width=150;node.Height=62;node.Background=id==_selected?_selectedNode:_node;node.Margin=new Thickness(0);
                node.Content=new TextBlock{Text=id+"\n"+step.Kind,TextWrapping=TextWrapping.Wrap,TextAlignment=TextAlignment.Center,MaxWidth=135};
                Canvas.SetLeft(node,at.X);Canvas.SetTop(node,at.Y);_canvas.Children.Add(node);
            }
            var inputKey=_inputPicker.SelectedItem as string;
            _inputPicker.ItemsSource=_draft.Inputs.Select(i=>i.Key).ToArray();
            _inputPicker.SelectedItem=inputKey;LoadInput();
            var chosen=_draft.Steps.Single(s=>s.Id==_selected);
            _selectedLabel.Text=T("Κόμβος: ","Node: ","Nœud : ","Knoten: ")+chosen.Id;
            _kind.SelectedItem=chosen.Kind;_links.Children.Clear();_dependencies.Clear();
            foreach(var other in _draft.Steps.Where(s=>s.Id!=chosen.Id))
            {var check=new CheckBox{Content=other.Id,IsChecked=chosen.After.Contains(other.Id)};_dependencies.Add(other.Id,check);_links.Children.Add(check);}
            BuildArgs(chosen.Kind,chosen.Args);
        }
        finally{_refreshing=false;}
    }
    private void BuildArgs(StepKind kind,IReadOnlyDictionary<string,string> values)
    {
        _args.Children.Clear();_arguments.Clear();
        foreach(var key in WorkflowStore.ArgumentKeys(kind))
        {
            _args.Children.Add(new TextBlock{Text=key});
            var field=new TextBox{Text=values.GetValueOrDefault(key,""),AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,MaxLength=20000,MaxHeight=120};
            _arguments[key]=field;_args.Children.Add(field);
        }
    }
    private void LoadInput()
    {
        var selected=_draft.Inputs.FirstOrDefault(i=>i.Key==_inputPicker.SelectedItem as string);
        _key.Text=selected?.Key??"";_label.Text=selected?.Label??"";_example.Text=selected?.Example??"";_inputType.SelectedItem=selected?.Type??InputType.Text;
    }
    private void ApplyInput()
    {
        if(_inputType.SelectedItem is not InputType type)return;
        var input=new WorkflowInput((_key.Text??"").Trim(),(_label.Text??"").Trim(),type,_example.Text??"");
        Mutate(()=>WorkflowGraphDraft.SetInput(_draft,input));
        _inputPicker.SelectedItem=input.Key;
    }
    private void ApplyNode()
    {
        if(_selected==null||_kind.SelectedItem is not StepKind kind)return;
        var step=new WorkflowStep(_selected,kind,_dependencies.Where(x=>x.Value.IsChecked==true).Select(x=>x.Key).ToArray(),_arguments.ToDictionary(x=>x.Key,x=>x.Value.Text??""));
        Mutate(()=>WorkflowGraphDraft.SetStep(_draft,step));
    }
    private void Accept()
    {
        var candidate=_draft with{Title=(_title.Text??"").Trim(),Description=_description.Text??"",Task=_task.SelectedItem as string??_draft.Task};
        Close(WorkflowStore.Parse(WorkflowStore.ToJson(candidate)));
    }
    internal void RunSmoke()
    {
        int initial=_draft.Steps.Count;
        var original=WorkflowStore.ToJson(_draft);
        if(_canvas.Children.OfType<Button>().Count()!=initial)throw new InvalidOperationException("Graph node count mismatch.");
        Mutate(()=>WorkflowGraphDraft.AddStep(_draft),true);
        if(_canvas.Children.OfType<Button>().Count()!=initial+1)throw new InvalidOperationException("Graph add failed.");
        Mutate(()=>WorkflowGraphDraft.RemoveStep(_draft,_selected!),true);
        if(WorkflowStore.ToJson(_draft)!=original)throw new InvalidOperationException("Graph removal failed.");
    }
}
