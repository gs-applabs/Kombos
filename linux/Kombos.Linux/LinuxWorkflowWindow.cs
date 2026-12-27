using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using Avalonia.Threading;
using Kombos.Localization;
using Kombos.Models;
using Kombos.Services;
using Kombos.Services.Lab;

namespace Kombos.Linux;

internal sealed class LinuxWorkflowWindow:Window
{
    private static string T(string el,string en,string fr,string de)=>L.PickToolText(el,en,fr,de);
    private IReadOnlyList<WorkflowTemplate> _templates=WorkflowTemplates.All;
    private readonly WorkflowStore _store=new();
    private readonly ComboBox _picker=new(){HorizontalAlignment=HorizontalAlignment.Stretch};
    private readonly StackPanel _fields=new(){Spacing=6},_steps=new(){Spacing=4};
    private readonly Dictionary<string,TextBox> _values=new();
    private readonly TextBlock _folder=new(){TextWrapping=TextWrapping.Wrap},_contract=new(){TextWrapping=TextWrapping.Wrap},_status=new(){TextWrapping=TextWrapping.Wrap};
    private readonly TextBox _report=new(){IsReadOnly=true,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,MinHeight=140,MaxHeight=300};
    private readonly NumericUpDown _cap=new(){Minimum=0,Maximum=10,Value=3};
    private readonly ProgressBar _progress=new(){Minimum=0,Height=8};
    private readonly TextBlock _count=new(){TextWrapping=TextWrapping.Wrap};
    private readonly Button _cancel=new(){IsEnabled=false};
    private readonly List<Button> _actions=new();
    private readonly string? _model;
    private string? _root;
    private CancellationTokenSource? _active;
    private bool _closed;
    public LinuxWorkflowWindow(bool dark,string? model)
    {
        _model=model;Title=L.LabTitle;Width=900;Height=800;MinWidth=650;MinHeight=500;
        WindowStartupLocation=WindowStartupLocation.CenterOwner;RequestedThemeVariant=dark?ThemeVariant.Dark:ThemeVariant.Light;
        var body=new StackPanel{Spacing=8,Margin=new Thickness(18)};
        _folder.Text=T("Επίλεξε τοπικό φάκελο","Choose a local folder","Choisir un dossier local","Lokalen Ordner auswählen");
        body.Children.Add(_folder);body.Children.Add(Button(T("Φάκελος","Folder","Dossier","Ordner"),ChooseAsync));
        body.Children.Add(_picker);
        body.Children.Add(Button(T("Γραφικός επεξεργαστής","Visual editor","Éditeur visuel","Visueller Editor"),EditGraphAsync));
        body.Children.Add(_contract);body.Children.Add(_fields);
        body.Children.Add(new TextBlock{Text=T("Τοπικό μοντέλο: ","Local model: ","Modèle local : ","Lokales Modell: ")+(_model??"—"),TextWrapping=TextWrapping.Wrap});
        body.Children.Add(new TextBlock{Text=T("Όριο κλήσεων","Call limit","Limite d’appels","Aufruflimit")});body.Children.Add(_cap);
        var controls=new WrapPanel();
        controls.Children.Add(Button(T("Δοκιμή","Dry run","Simulation","Probelauf"),()=>ExecuteAsync(true,false)));
        controls.Children.Add(Button(T("Εκτέλεση / συνέχεια","Run / resume","Exécuter / reprendre","Ausführen / fortsetzen"),()=>ExecuteAsync(false,false)));
        controls.Children.Add(Button(T("Νέα εκτέλεση","Start over","Recommencer","Neu beginnen"),()=>ExecuteAsync(false,true)));
        _cancel.Content=T("Διακοπή","Cancel","Annuler","Abbrechen");_cancel.Click+=(_,_)=>_active?.Cancel();controls.Children.Add(_cancel);
        body.Children.Add(controls);body.Children.Add(_count);body.Children.Add(_progress);body.Children.Add(_steps);body.Children.Add(_status);body.Children.Add(_report);
        Content=new ScrollViewer{Content=body};
        _picker.SelectionChanged+=(_,_)=>BuildInputs();ReloadTemplates();
        Closing+=(_,e)=>{if(_active!=null){_active.Cancel();e.Cancel=true;}else _closed=true;};
    }
    private Button Button(string label,Func<Task> action)
    {
        var b=new Button{Content=label,Margin=new Thickness(0,0,6,4)};_actions.Add(b);
        b.Click+=async (_,_)=>{
            if(_active!=null||_closed)return;
            try{await action();}
            catch(Exception ex){if(!_closed)_status.Text=T("Αποτυχία: ","Failed: ","Échec : ","Fehler: ")+ex.GetType().Name;}
        };return b;
    }
    private async Task ChooseAsync()
    {
        var folders=await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions{AllowMultiple=false});
        var path=folders.FirstOrDefault()?.TryGetLocalPath();if(path==null||_closed)return;
        _root=path;_folder.Text=path;
    }
    private void ReloadTemplates(string? id=null,int version=0)
    {
        _templates=WorkflowTemplates.All.Concat(_store.Load()).ToArray();
        _picker.ItemsSource=_templates.Select(t=>t.Title+" · v"+t.Version+(WorkflowTemplates.All.Any(b=>b.Id==t.Id)?"":" · "+t.Id)).ToList();
        _picker.SelectedIndex=Math.Max(0,_templates.ToList().FindIndex(t=>t.Id==id&&t.Version==version));
    }
    private async Task EditGraphAsync()
    {
        if(_picker.SelectedIndex<0)return;
        var editor=new LinuxWorkflowGraphWindow(_templates[_picker.SelectedIndex],RequestedThemeVariant==ThemeVariant.Dark);
        var draft=await editor.ShowDialog<WorkflowTemplate?>(this);
        if(draft==null||_closed)return;
        if(!await ConfirmAsync(T("Αποθήκευση επικυρωμένου σχεδίου ως νέα έκδοση;","Save validated draft as a new version?","Enregistrer le brouillon validé comme nouvelle version ?","Validierten Entwurf als neue Version speichern?")))return;
        var saved=_store.Save(WorkflowStore.ToJson(draft));
        ReloadTemplates(saved.Id,saved.Version);
    }
    private void BuildInputs()
    {
        _fields.Children.Clear();_values.Clear();if(_picker.SelectedIndex<0)return;
        var t=_templates[_picker.SelectedIndex];var permissions=WorkflowStore.Permissions(t);
        _contract.Text=t.Description+"\n"+T("Ανάγνωση / τοπικός agent / εγγραφή: ","Read / local agent / write: ","Lecture / agent local / écriture : ","Lesen / lokaler Agent / Schreiben: ")+
            (permissions.Reads?"✓":"—")+" / "+(permissions.Sends?"✓":"—")+" / "+(permissions.Writes.Count>0?"✓":"—");
        foreach(var input in t.Inputs){_fields.Children.Add(new TextBlock{Text=input.Label,TextWrapping=TextWrapping.Wrap});
            var field=new TextBox{Text=input.Example,MaxLength=4000};_values[input.Key]=field;_fields.Children.Add(field);}
    }
    private async Task<bool> ConfirmAsync(string message)
    {
        if(_closed)return false;
        var dialog=new Window{Title=Title,Width=480,Height=230,WindowStartupLocation=WindowStartupLocation.CenterOwner};
        var panel=new StackPanel{Margin=new Thickness(16),Spacing=10};
        panel.Children.Add(new TextBlock{Text=message,TextWrapping=TextWrapping.Wrap});
        var row=new StackPanel{Orientation=Orientation.Horizontal,Spacing=8};
        var no=new Button{Content=T("Όχι","No","Non","Nein")};var yes=new Button{Content=T("Ναι","Yes","Oui","Ja")};
        no.Click+=(_,_)=>dialog.Close(false);yes.Click+=(_,_)=>dialog.Close(true);
        row.Children.Add(no);row.Children.Add(yes);panel.Children.Add(row);dialog.Content=panel;
        return await dialog.ShowDialog<bool>(this);
    }
    private static string StepStatus(string status)=>status switch
    {
        "ok"=>T("Ολοκληρώθηκε","Completed","Terminé","Abgeschlossen"),
        "checkpoint"=>T("Ανάκτηση checkpoint","Checkpoint reused","Point de reprise réutilisé","Prüfpunkt wiederverwendet"),
        "planned"=>T("Προεπισκόπηση","Preview","Simulation","Vorschau"),
        "blocked"=>T("Αποκλεισμένο","Blocked","Bloqué","Blockiert"),
        "not approved"=>T("Χωρίς έγκριση","Not approved","Non approuvé","Nicht genehmigt"),
        "failed"=>T("Αποτυχία","Failed","Échec","Fehler"),
        _=>T("Εκκρεμεί","Pending","En attente","Ausstehend")
    };
    private async Task ExecuteAsync(bool dry,bool fresh)
    {
        if(_root==null||_picker.SelectedIndex<0){_status.Text=T("Επίλεξε φάκελο","Choose a folder","Choisir un dossier","Ordner auswählen");return;}
        var template=_templates[_picker.SelectedIndex];var root=_root;
        var args=_values.ToDictionary(x=>x.Key,x=>x.Value.Text??"");int cap=(int)(_cap.Value??0);
        WorkflowEngine.CheckInputs(template,args);
        if(!dry&&fresh&&!await ConfirmAsync(T("Νέα εκτέλεση; Τα υπάρχοντα αρχεία δεν αντικαθίστανται.","Start a new run? Existing files are not overwritten.","Nouvelle exécution ? Les fichiers existants sont conservés.","Neuer Lauf? Bestehende Dateien werden nicht überschrieben.")))return;
        if(!dry&&template.Steps.Any(s=>s.Kind==StepKind.Ask))
        {
            if(!LocalGatewayClient.ValidModel(_model)||cap==0){_status.Text=T("Απαιτείται τοπικό μοντέλο και όριο κλήσεων","Local model and call limit required","Modèle local et limite requis","Lokales Modell und Aufruflimit erforderlich");return;}
            if(!await ConfirmAsync(T("Το περιεχόμενο έργου θα σταλεί μόνο στον επιλεγμένο τοπικό Ollama. Συνέχεια;","Project text will be sent only to the selected local Ollama. Continue?","Le texte sera envoyé uniquement à Ollama local. Continuer ?","Projekttext wird nur an lokales Ollama gesendet. Fortfahren?")))return;
        }
        using var cts=new CancellationTokenSource();_active=cts;
        foreach(var b in _actions)b.IsEnabled=false;_picker.IsEnabled=_fields.IsEnabled=_cap.IsEnabled=false;_cancel.IsEnabled=true;
        _steps.Children.Clear();_report.Text="";_status.Text="";_progress.Maximum=Math.Max(1,template.Steps.Count);_progress.Value=0;
        _count.Text=$"0 / {template.Steps.Count}";
        var states=new Dictionary<string,TextBlock>();
        var ordered=WorkflowEngine.Order(template);
        foreach(var step in ordered)
        {
            var state=new TextBlock{Text=StepStatus(""),TextWrapping=TextWrapping.Wrap};
            states.Add(step.Id,state);
            var card=new StackPanel{Spacing=3};
            card.Children.Add(new TextBlock{Text=step.Id+" · "+step.Kind,FontWeight=FontWeight.SemiBold,TextWrapping=TextWrapping.Wrap});
            card.Children.Add(new TextBlock{Text=step.After.Length==0?T("Αρχικό βήμα","Entry step","Étape initiale","Startschritt"):
                T("Εξαρτάται από: ","Depends on: ","Dépend de : ","Abhängig von: ")+string.Join(", ",step.After),TextWrapping=TextWrapping.Wrap});
            card.Children.Add(state);
            _steps.Children.Add(new Border{Padding=new Thickness(10),CornerRadius=new CornerRadius(5),BorderThickness=new Thickness(1),
                BorderBrush=Brushes.Gray,Child=card});
        }
        var completed=new Dictionary<string,StepReport>();
        void ShowReport(StepReport r)
        {
            if(!states.TryGetValue(r.Id,out var state))return;
            state.Text=StepStatus(r.Status);completed[r.Id]=r;
            _progress.Value=completed.Count;_count.Text=$"{completed.Count} / {ordered.Count}";
            _report.Text=string.Join("\n\n",ordered.Where(step=>completed.ContainsKey(step.Id)).Select(step=>
            {
                var item=completed[step.Id];
                return item.Id+" · "+StepStatus(item.Status)+"\n"+item.Output[..Math.Min(3000,item.Output.Length)];
            }));
        }
        var progress=new Progress<StepReport>(r=>{if(_active!=cts||_closed)return;ShowReport(r);});
        try
        {
            Func<string,string,CancellationToken,Task<string>>? ask=LocalGatewayClient.ValidModel(_model)?async (_,prompt,ct)=>
            {
                using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);timeout.CancelAfter(TimeSpan.FromSeconds(120));
                return (await LocalGatewayClient.SendAsync(_model!,"You are the local Kombos workflow assistant.",
                    new List<ChatTurn>{new(){Role="user",Content=prompt}},timeout.Token)).ReplyText;
            }:null;
            bool Approve(string plan)=>Dispatcher.UIThread.InvokeAsync<Task<bool>>(async ()=>
                !cts.IsCancellationRequested&&await ConfirmAsync(T("Έγκριση εγγραφής;","Approve write?","Autoriser l’écriture ?","Schreiben genehmigen?")+"\n\n"+plan)).GetTask().Unwrap().GetAwaiter().GetResult();
            var results=await Task.Run(()=>LinuxWorkflowSession.ExecuteAsync(template,root,args,_model??"",cap,dry,fresh,ask,Approve,progress,cts.Token),cts.Token);
            foreach(var r in results)ShowReport(r);
            _status.Text=results.Any(r=>r.Status is "failed" or "blocked" or "not approved")?T("Μερική εκτέλεση / αποκλεισμένα βήματα","Partial run / blocked steps","Exécution partielle / étapes bloquées","Teillauf / blockierte Schritte"):T("Ολοκληρώθηκε","Completed","Terminé","Abgeschlossen");
        }
        catch(OperationCanceledException){_status.Text=T("Ακυρώθηκε· διατηρούνται τα checkpoints","Cancelled; checkpoints retained","Annulé ; points de reprise conservés","Abgebrochen; Prüfpunkte bleiben erhalten");}
        catch(WorkflowCheckpointException){_status.Text=T("Αποτυχία αποθήκευσης checkpoint. Η ροή σταμάτησε· ελέγξτε τα υπάρχοντα αποτελέσματα πριν την επανάληψη.",
            "Checkpoint save failed. Workflow stopped; check existing outputs before running again.",
            "Échec de sauvegarde du point de reprise. Flux arrêté ; vérifiez les sorties avant de relancer.",
            "Prüfpunkt konnte nicht gespeichert werden. Ablauf gestoppt; vor erneutem Start Ausgaben prüfen.");}
        catch(InvalidDataException){_status.Text=T("Μη έγκυρο σημείο συνέχισης ή δεδομένα. Ελέγξτε τις εισόδους· για νέο checkpoint επιλέξτε ρητά Νέα εκτέλεση.",
            "Invalid checkpoint or data. Check inputs; explicitly choose Start over for a new checkpoint.",
            "Point de reprise ou données invalides. Vérifiez les entrées ; choisissez Recommencer pour un nouveau point.",
            "Ungültiger Prüfpunkt oder Daten. Eingaben prüfen; für einen neuen Prüfpunkt Neu beginnen wählen.");}
        finally{_active=null;foreach(var b in _actions)b.IsEnabled=true;_picker.IsEnabled=_fields.IsEnabled=_cap.IsEnabled=true;_cancel.IsEnabled=false;}
    }
}
