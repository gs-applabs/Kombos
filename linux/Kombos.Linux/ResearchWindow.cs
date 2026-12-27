using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using Kombos.Localization;
using Kombos.Services;
using Kombos.Services.Lab;

namespace Kombos.Linux;

// The Linux presentation of the existing KOM-02 local retrieval/evidence engine.
internal sealed class ResearchWindow : Window
{
    private readonly EvidenceNotebook _notebook=new();
    private readonly TextBlock _folder=new(){TextWrapping=TextWrapping.Wrap},_status=new(){TextWrapping=TextWrapping.Wrap};
    private readonly TextBox _query=new(){MaxLength=Retrieval.MaxQueryChars},_note=new(){MaxLength=4000};
    private readonly TextBox _preview=new(){IsReadOnly=true,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,MinHeight=140,MaxHeight=220};
    private readonly ComboBox _hits=new(){HorizontalAlignment=HorizontalAlignment.Stretch},_entries=new(){HorizontalAlignment=HorizontalAlignment.Stretch};
    private readonly List<Button> _actions=new();
    private List<SearchHit> _results=new();
    private List<EvidenceEntry> _saved=new();
    private string? _root,_searchedRoot;
    private string _searchedQuery="";
    private CancellationTokenSource? _active;
    private bool _closed;
    private static string T(string el,string en,string fr,string de)=>L.PickToolText(el,en,fr,de);
    public ResearchWindow(bool dark)
    {
        Title=T("Έρευνα και τεκμήρια","Research and evidence","Recherche et preuves","Recherche und Belege");
        Width=850;Height=740;MinWidth=650;MinHeight=560;
        WindowStartupLocation=WindowStartupLocation.CenterOwner;
        RequestedThemeVariant=dark?ThemeVariant.Dark:ThemeVariant.Light;
        var body=new StackPanel{Spacing=8,Margin=new Thickness(18)};
        _folder.Text=T("Επίλεξε τοπικό φάκελο","Select a local folder","Choisir un dossier local","Lokalen Ordner auswählen");
        body.Children.Add(_folder);
        body.Children.Add(Action(T("Επιλογή φακέλου","Choose folder","Choisir le dossier","Ordner auswählen"),ChooseAsync));
        _query.PlaceholderText=T("Όροι αναζήτησης","Search terms","Termes de recherche","Suchbegriffe");
        body.Children.Add(_query);
        var search=new StackPanel{Orientation=Orientation.Horizontal,Spacing=8};
        search.Children.Add(Action(T("Αναζήτηση","Search","Rechercher","Suchen"),SearchAsync));
        var cancel=new Button{Content=T("Διακοπή","Cancel","Annuler","Abbrechen")};
        cancel.Click+=(_,_)=>_active?.Cancel();search.Children.Add(cancel);body.Children.Add(search);
        body.Children.Add(_hits);_hits.SelectionChanged+=(_,_)=>ShowHit();
        body.Children.Add(_preview);
        _note.PlaceholderText=T("Προαιρετική σημείωση","Optional note","Note facultative","Optionale Notiz");
        body.Children.Add(_note);
        var hitActions=new WrapPanel();
        hitActions.Children.Add(Action(T("Επαλήθευση","Verify","Vérifier","Prüfen"),VerifyAsync));
        hitActions.Children.Add(Action(T("Κράτησε τεκμήριο","Keep evidence","Conserver la preuve","Beleg speichern"),KeepAsync));
        body.Children.Add(hitActions);
        body.Children.Add(new TextBlock{Text=T("Σημειωματάριο τεκμηρίων","Evidence notebook","Carnet de preuves","Belegnotizbuch"),FontSize=18,FontWeight=FontWeight.Bold});
        body.Children.Add(_entries);
        var notebookActions=new WrapPanel();
        notebookActions.Children.Add(Action(T("Προβολή / επαλήθευση","View / verify","Voir / vérifier","Anzeigen / prüfen"),ViewEntryAsync));
        notebookActions.Children.Add(Action(T("Αφαίρεση επιλεγμένου","Remove selected","Retirer la sélection","Auswahl entfernen"),RemoveAsync));
        notebookActions.Children.Add(Action(T("Εξαγωγή Markdown","Export Markdown","Exporter Markdown","Markdown exportieren"),ExportAsync));
        notebookActions.Children.Add(Action(T("Διαγραφή σημειωματαρίου","Purge notebook","Effacer le carnet","Notizbuch löschen"),PurgeAsync));
        body.Children.Add(notebookActions);body.Children.Add(_status);
        Content=new ScrollViewer{Content=body};
        Closing+=(_,_)=>{_closed=true;_active?.Cancel();};
        RefreshNotebook();
    }
    private Button Action(string label,Func<Task> action)
    {
        var b=new Button{Content=label,Margin=new Thickness(0,0,6,4)};
        _actions.Add(b);
        b.Click+=async (_,_)=>{
            if(_active!=null||_closed)return;
            using var ct=new CancellationTokenSource();
            _active=ct;
            foreach(var x in _actions)x.IsEnabled=false;
            try{await action();}
            catch(OperationCanceledException){if(!_closed)_status.Text=T("Ακυρώθηκε","Cancelled","Annulé","Abgebrochen");}
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or System.Text.Json.JsonException)
            {if(!_closed)_status.Text=T("Αποτυχία: ","Operation failed: ","Échec : ","Fehler: ")+ex.GetType().Name;}
            finally{_active=null;if(!_closed)foreach(var x in _actions)x.IsEnabled=true;}
        };
        return b;
    }
    private async Task ChooseAsync()
    {
        var selected=await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions{AllowMultiple=false});
        var path=selected.FirstOrDefault()?.TryGetLocalPath();
        if(path==null||_closed)return;
        _root=path;_folder.Text=path;_searchedRoot=null;_results.Clear();_hits.ItemsSource=Array.Empty<string>();_preview.Text="";
    }
    private async Task SearchAsync()
    {
        if(_root==null||string.IsNullOrWhiteSpace(_query.Text)){_status.Text=T("Επίλεξε φάκελο και όρους","Choose folder and terms","Choisir dossier et termes","Ordner und Begriffe wählen");return;}
        var root=_root;var q=_query.Text.Trim();var ct=_active!.Token;
        _searchedRoot=null;_results.Clear();_hits.ItemsSource=Array.Empty<string>();_preview.Text="";
        var coverage=await Task.Run(()=>Retrieval.SearchWithCoverage(root,ResearchScope.Files(root,ct),q,30,ct),ct);
        ct.ThrowIfCancellationRequested();if(_closed)return;
        _searchedRoot=root;_searchedQuery=q;_results=coverage.Hits;
        _hits.ItemsSource=_results.Select(h=>h.Citation.Label).ToList();
        if(_results.Count>0)_hits.SelectedIndex=0;
        _status.Text=T("Αποτελέσματα","Results","Résultats","Ergebnisse")+": "+_results.Count+
            " · "+T("Ευρετηριασμένα","Indexed","Indexés","Indexiert")+": "+coverage.IndexedFiles+
            " · "+T("Παραλείφθηκαν μετά την επιλογή","Skipped after scope filter","Ignorés après filtre","Nach Filter übersprungen")+": "+coverage.SkippedFiles+
            (coverage.LimitReached?" · "+T("Όριο corpus","Corpus limit","Limite du corpus","Korpusgrenze"):"");
    }
    private SearchHit? SelectedHit()=>_hits.SelectedIndex>=0&&_hits.SelectedIndex<_results.Count?_results[_hits.SelectedIndex]:null;
    private EvidenceEntry? SelectedEntry()=>_entries.SelectedIndex>=0&&_entries.SelectedIndex<_saved.Count?_saved[_entries.SelectedIndex]:null;
    private void ShowHit(){var h=SelectedHit();if(h!=null)_preview.Text=h.Citation.Label+"\n\n"+h.Citation.Quote;}
    private string State(CitationState value)=>value switch
    {
        CitationState.Verified=>T("Επαληθεύτηκε","Verified","Vérifié","Verifiziert"),
        CitationState.Moved=>T("Μετακινήθηκε","Moved","Déplacé","Verschoben"),
        CitationState.Changed=>T("Άλλαξε","Changed","Modifié","Geändert"),
        _=>T("Δεν βρέθηκε","Missing","Introuvable","Fehlt")
    };
    private async Task VerifyAsync()
    {
        var hit=SelectedHit();var root=_searchedRoot;
        if(hit==null||root==null)return;
        var state=await Task.Run(()=>Retrieval.Verify(root,hit.Citation));
        if(!_closed)_status.Text=State(state);
    }
    private async Task KeepAsync()
    {
        var hit=SelectedHit();var root=_searchedRoot;
        if(hit==null||root==null)return;
        var note=_note.Text??"";var ct=_active!.Token;
        var state=await Task.Run(()=>Retrieval.Verify(root,hit.Citation));
        ct.ThrowIfCancellationRequested();
        if(_closed)return;
        if(state!=CitationState.Verified){_status.Text=State(state)+" · "+T("Κάνε νέα αναζήτηση","Search again","Relancer la recherche","Erneut suchen");return;}
        _notebook.Add(root,_searchedQuery,hit.Citation,note);RefreshNotebook();
        _status.Text=T("Αποθηκεύτηκε το τεκμήριο","Evidence saved","Preuve enregistrée","Beleg gespeichert");
    }
    private void RefreshNotebook()
    {
        try{_saved=_notebook.Load().Where(e=>e!=null&&e.Citation!=null).ToList();_entries.ItemsSource=_saved.Select(e=>e.Citation.Label+" · "+e.AddedUtc.ToString("yyyy-MM-dd")).ToList();if(_saved.Count>0)_entries.SelectedIndex=0;}
        catch(Exception ex) when(ex is IOException or System.Text.Json.JsonException or UnauthorizedAccessException){_saved.Clear();_entries.ItemsSource=Array.Empty<string>();_status.Text=T("Το σημειωματάριο δεν διαβάζεται","Notebook unreadable","Carnet illisible","Notizbuch nicht lesbar");}
    }
    private async Task ViewEntryAsync()
    {
        var e=SelectedEntry();if(e==null)return;
        var state=await Task.Run(()=>Retrieval.Verify(e.ProjectRoot,e.Citation));
        if(_closed)return;
        _preview.Text=e.Citation.Label+"\n"+State(state)+"\n\n"+e.Citation.Quote+"\n\n"+e.Note;
        _status.Text=State(state);
    }
    private async Task<bool> ConfirmAsync(string message)
    {
        var dialog=new Window{Title=Title,Width=420,Height=180,WindowStartupLocation=WindowStartupLocation.CenterOwner};
        var panel=new StackPanel{Margin=new Thickness(16),Spacing=10};
        panel.Children.Add(new TextBlock{Text=message,TextWrapping=TextWrapping.Wrap});
        var buttons=new StackPanel{Orientation=Orientation.Horizontal,Spacing=8};
        var no=new Button{Content=T("Άκυρο","Cancel","Annuler","Abbrechen")};
        var yes=new Button{Content=T("Επιβεβαίωση","Confirm","Confirmer","Bestätigen")};
        no.Click+=(_,_)=>dialog.Close(false);yes.Click+=(_,_)=>dialog.Close(true);
        buttons.Children.Add(no);buttons.Children.Add(yes);panel.Children.Add(buttons);dialog.Content=panel;
        return await dialog.ShowDialog<bool>(this);
    }
    private async Task RemoveAsync()
    {
        var e=SelectedEntry();if(e==null||!await ConfirmAsync(T("Αφαίρεση του επιλεγμένου τεκμηρίου;","Remove the selected evidence?","Retirer la preuve sélectionnée ?","Ausgewählten Beleg entfernen?")))return;
        if(_closed||_active!.IsCancellationRequested)return;
        _notebook.Remove(e.Id);RefreshNotebook();_preview.Text="";
    }
    private async Task PurgeAsync()
    {
        if(!await ConfirmAsync(T("Οριστική διαγραφή όλων των αποθηκευμένων τεκμηρίων; Τα πρωτότυπα αρχεία δεν επηρεάζονται.","Permanently remove all saved evidence? Original files are unaffected.","Effacer définitivement toutes les preuves ? Les fichiers originaux ne sont pas modifiés.","Alle gespeicherten Belege dauerhaft löschen? Originaldateien bleiben erhalten.")))return;
        if(_closed||_active!.IsCancellationRequested)return;
        _notebook.Purge();RefreshNotebook();_preview.Text="";
    }
    private async Task ExportAsync()
    {
        if(_saved.Count==0)return;
        var file=await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions{SuggestedFileName="kombos-evidence.md",DefaultExtension="md"});
        if(file==null||_closed)return;
        var text=await Task.Run(()=>_notebook.ExportMarkdown());
        _active!.Token.ThrowIfCancellationRequested();if(_closed)return;
        // Never replace an existing file without an explicit user-selected target and confirmation.
        var path=file.TryGetLocalPath();if(path==null)throw new IOException("Local export path required.");
        if(File.Exists(path)&&!await ConfirmAsync(T("Αντικατάσταση του επιλεγμένου αρχείου εξαγωγής;","Replace the selected export file?","Remplacer le fichier exporté ?","Ausgewählte Exportdatei ersetzen?")))return;
        if(_closed||_active.IsCancellationRequested)return;
        using var stream=await file.OpenWriteAsync();stream.SetLength(0);
        using var writer=new StreamWriter(stream);await writer.WriteAsync(text);
        _status.Text=T("Η εξαγωγή ολοκληρώθηκε","Export completed","Export terminé","Export abgeschlossen");
    }
}
