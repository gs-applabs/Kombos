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

internal sealed class LinuxEvaluationWindow:Window
{
    private static string T(string el,string en,string fr,string de)=>L.PickToolText(el,en,fr,de);
    private readonly TextBox _prompt=new(){AcceptsReturn=true,MinHeight=80,MaxHeight=180,MaxLength=16000,TextWrapping=TextWrapping.Wrap};
    private readonly StackPanel _models=new(){Spacing=3};
    private readonly CheckBox _consent=new(){IsChecked=false};
    private readonly TextBlock _status=new(){TextWrapping=TextWrapping.Wrap};
    private readonly TextBlock _plan=new(){TextWrapping=TextWrapping.Wrap};
    private readonly TextBox _report=new(){AcceptsReturn=true,IsReadOnly=true,TextWrapping=TextWrapping.Wrap,MinHeight=180,MaxHeight=360};
    private readonly Button _run=new(),_cancel=new(),_export=new();
    private readonly ProgressBar _progress=new(){Minimum=0,Height=8};
    private readonly StackPanel _ratings=new(){Spacing=6};
    private readonly StackPanel _summary=new(){Spacing=6};
    private bool _exporting;
    private readonly List<(string Model,CheckBox Box)> _choices=new();
    private readonly List<EvalResult> _results=new();
    private CancellationTokenSource? _active;
    public LinuxEvaluationWindow(bool dark,IReadOnlyList<string> models,string? preferred)
    {
        Title=T("Σύγκριση τοπικών μοντέλων","Local model comparison","Comparaison de modèles locaux","Lokaler Modellvergleich");
        Width=780;Height=740;MinWidth=480;MinHeight=460;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        RequestedThemeVariant=dark?ThemeVariant.Dark:ThemeVariant.Light;
        var body=new StackPanel{Spacing=8,Margin=new Thickness(18)};
        void Label(string text)=>body.Children.Add(new TextBlock{Text=text,TextWrapping=TextWrapping.Wrap});
        Label(T("Ίδιες ερωτήσεις σε έως 5 εγκατεστημένα μοντέλα Ollama, έως 10 ερωτήσεις και 50 κλήσεις. Μόνο τοπικά, χωρίς αυτόματη αποθήκευση ή βαθμολόγηση.","Same prompts for up to 5 installed Ollama models, up to 10 prompts and 50 calls. Local only, no automatic saving or rating.","Mêmes questions pour 5 modèles Ollama au maximum, jusqu’à 10 questions et 50 appels. Local uniquement, sans sauvegarde ni note automatique.","Dieselben Fragen an bis zu 5 Ollama-Modelle, bis zu 10 Fragen und 50 Aufrufe. Nur lokal, keine automatische Speicherung oder Bewertung."));
        foreach(var model in models.Where(LocalGatewayClient.ValidModel).Distinct(StringComparer.Ordinal).Take(100))
        {
            var box=new CheckBox{Content=model,IsChecked=model==preferred};
            _choices.Add((model,box));_models.Children.Add(box);
            box.IsCheckedChanged+=(_,_)=>UpdatePlan();
        }
        if(_choices.Count==0)Label(T("Εντοπίστε πρώτα μοντέλα Ollama στο κύριο παράθυρο.","Discover Ollama models in the main window first.","Détectez d’abord les modèles Ollama dans la fenêtre principale.","Zuerst Ollama-Modelle im Hauptfenster erkennen."));
        body.Children.Add(new ScrollViewer{Content=_models,MaxHeight=180});
        Label(T("Κοινές ερωτήσεις (μία ανά γραμμή)","Common prompts (one per line)","Questions communes (une par ligne)","Gemeinsame Fragen (eine pro Zeile)"));body.Children.Add(_prompt);
        _prompt.TextChanged+=(_,_)=>UpdatePlan();body.Children.Add(_plan);
        _consent.Content=T("Εγκρίνω τις επιλεγμένες τοπικές κλήσεις","I approve the selected local calls","J’approuve les appels locaux sélectionnés","Ich genehmige die ausgewählten lokalen Aufrufe");
        body.Children.Add(_consent);
        _run.Content=T("Σύγκριση","Compare","Comparer","Vergleichen");_run.IsEnabled=_choices.Count>0;
        _cancel.Content=T("Ακύρωση","Cancel","Annuler","Abbrechen");_cancel.IsEnabled=false;
        _run.Click+=async (_,_)=>await RunAsync();_cancel.Click+=(_,_)=>_active?.Cancel();
        _export.Content=T("Εξαγωγή CSV","Export CSV","Exporter CSV","CSV exportieren");_export.IsEnabled=false;
        _export.Click+=async (_,_)=>await ExportAsync();
        var actions=new WrapPanel{Children={_run,_cancel,_export}};body.Children.Add(actions);
        body.Children.Add(_progress);body.Children.Add(_status);
        Label(T("Συγκριτικά στοιχεία","Comparison metrics","Mesures comparatives","Vergleichsmetriken"));
        body.Children.Add(_summary);body.Children.Add(_report);
        Label(T("Χειροκίνητη αξιολόγηση: 0 = χωρίς βαθμό, 1–5 = δική σας βαθμολογία.","Manual rating: 0 = unrated, 1–5 = your rating.","Note manuelle : 0 = sans note, 1–5 = votre note.","Manuelle Bewertung: 0 = unbewertet, 1–5 = Ihre Bewertung."));
        body.Children.Add(_ratings);
        Content=new ScrollViewer{Content=body};UpdatePlan();
        Closing+=(_,e)=>{if(_active!=null){_active.Cancel();e.Cancel=true;}else if(_exporting)e.Cancel=true;};
    }
    private string[] Prompts()=>(_prompt.Text??"").Split('\n').Select(x=>x.Trim()).Where(x=>x.Length>0).ToArray();
    private void UpdatePlan()
    {
        var count=Prompts().Length;
        var models=_choices.Count(c=>c.Box.IsChecked==true);
        _plan.Text=T("Προβλεπόμενες κλήσεις","Planned calls","Appels prévus","Geplante Aufrufe")+": "+count+" × "+models+" = "+(count*models);
        _consent.IsChecked=false;
        if(_active==null&&!_exporting)_run.IsEnabled=count is >=1 and <=LinuxEvaluationSession.MaxPrompts&&models is >=1 and <=LinuxEvaluationSession.MaxModels;
    }
    private async Task RunAsync()
    {
        if(_active!=null||_exporting)return;
        var models=_choices.Where(c=>c.Box.IsChecked==true).Select(c=>c.Model).ToArray();
        var prompts=Prompts();
        int total=prompts.Length*models.Length;
        if(models.Length is <1 or >LinuxEvaluationSession.MaxModels||prompts.Length is <1 or >LinuxEvaluationSession.MaxPrompts||_consent.IsChecked!=true)
        {
            _status.Text=T("Επιλέξτε 1–5 μοντέλα, 1–10 ερωτήσεις και εγκρίνετε τις κλήσεις.","Select 1–5 models, 1–10 prompts and approve the calls.","Choisissez 1–5 modèles, 1–10 questions et approuvez les appels.","1–5 Modelle, 1–10 Fragen und Aufrufgenehmigung erforderlich.");return;
        }
        using var cts=new CancellationTokenSource();_active=cts;
        _results.Clear();_report.Text="";_ratings.Children.Clear();_summary.Children.Clear();_status.Text="0 / "+models.Length;
        _progress.Maximum=total;_progress.Value=0;_export.IsEnabled=false;
        _run.IsEnabled=_models.IsEnabled=_prompt.IsEnabled=_consent.IsEnabled=false;_cancel.IsEnabled=true;
        try
        {
            await LinuxEvaluationSession.RunBatchAsync(prompts,models,true,cts.Token,result=>
            {
                _results.Add(result);
                _progress.Value=_results.Count;
                _status.Text=_results.Count+" / "+total;
                RenderResults();RenderSummary();
            });
            _status.Text=T("Ολοκληρώθηκε","Completed","Terminé","Abgeschlossen")+" · "+_results.Count+" / "+total;
        }
        catch(OperationCanceledException){_status.Text=T("Ακυρώθηκε","Cancelled","Annulé","Abgebrochen");}
        catch(Exception ex){_status.Text=T("Αποτυχία","Failed","Échec","Fehler")+" · "+ex.GetType().Name;}
        finally
        {
            RenderResults();RenderSummary();
            BuildRatings();
            _active=null;_run.IsEnabled=_models.IsEnabled=_prompt.IsEnabled=_consent.IsEnabled=true;
            _cancel.IsEnabled=false;_consent.IsChecked=false;_export.IsEnabled=_results.Count>0;
        }
    }

    private void RenderResults()
    {
        _report.Text=string.Join("\n\n",_results.Select(result=>
                "#"+result.Prompt+" · "+result.Provider+" · "+result.AtUtc.ToString("yyyy-MM-dd HH:mm:ss 'UTC'")+" · "+
                (result.Success?T("Επιτυχία","Success","Succès","Erfolg"):T("Αποτυχία","Failure","Échec","Fehler"))+
                " · "+result.Milliseconds+" ms · "+(result.InputTokens+result.OutputTokens)+" tokens\n"+result.Reply));
    }
    private void RenderSummary()
    {
        _summary.Children.Clear();
        var rows=Evaluation.Summarize(_results);
        var maxTime=Math.Max(1L,rows.Where(r=>r.Succeeded>0).Select(r=>r.MedianMilliseconds).DefaultIfEmpty(0).Max());
        foreach(var row in rows)
        {
            var time=row.Succeeded==0?"—":row.MedianMilliseconds+" ms";
            var score=row.AverageRating is {} rating?rating.ToString("0.0")+"/5":"—";
            _summary.Children.Add(new TextBlock{Text=row.Provider+" · "+row.Succeeded+"/"+row.Runs+" · "+time+
                " · "+row.Tokens+" tokens · "+T("Βαθμός","Rating","Note","Bewertung")+": "+score,TextWrapping=TextWrapping.Wrap});
            _summary.Children.Add(new TextBlock{Text=T("Επιτυχείς κλήσεις","Successful calls","Appels réussis","Erfolgreiche Aufrufe")+" · "+row.Succeeded+"/"+row.Runs});
            _summary.Children.Add(new ProgressBar{Minimum=0,Maximum=Math.Max(1,row.Runs),Value=row.Succeeded,Height=7});
            if(row.Succeeded>0)
            {
                _summary.Children.Add(new TextBlock{Text=T("Διάμεσος χρόνος","Median latency","Latence médiane","Median-Latenz")+" · "+time});
                _summary.Children.Add(new ProgressBar{Minimum=0,Maximum=maxTime,Value=row.MedianMilliseconds,Height=7});
            }
        }
    }
    private void BuildRatings()
    {
        _ratings.Children.Clear();
        foreach(var result in _results.Where(r=>r.Success))
        {
            var row=new StackPanel{Spacing=3};
            row.Children.Add(new TextBlock{Text="#"+result.Prompt+" · "+result.Provider,TextWrapping=TextWrapping.Wrap});
            var rating=new NumericUpDown{Minimum=0,Maximum=5,Increment=1,Value=result.Rating};
            rating.ValueChanged+=(_,_)=>{result.Rating=Math.Clamp((int)(rating.Value??0),0,5);RenderSummary();};
            row.Children.Add(rating);_ratings.Children.Add(row);
        }
    }
    private async Task ExportAsync()
    {
        if(_active!=null||_exporting||_results.Count==0)return;
        _exporting=true;_run.IsEnabled=_export.IsEnabled=_ratings.IsEnabled=false;
        try
        {
            var file=await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
                {SuggestedFileName="kombos-local-comparison.csv",DefaultExtension="csv"});
            if(file==null)return;
            var path=file.TryGetLocalPath();
            if(path==null)throw new IOException("Local export path required.");
            var bytes=System.Text.Encoding.UTF8.GetBytes(Evaluation.ToCsv(_results));
            // No existing document is replaced, even if the file chooser permits it.
            using var stream=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None);
            await stream.WriteAsync(bytes);
            _status.Text=T("Εξήχθη τοπικό CSV","Local CSV exported","CSV local exporté","Lokale CSV exportiert");
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException)
        {
            _status.Text=T("Η εξαγωγή απέτυχε. Επιλέξτε νέο όνομα αρχείου.","Export failed. Choose a new file name.","Échec de l’export. Choisissez un nouveau nom.","Export fehlgeschlagen. Neuen Dateinamen wählen.");
        }
        finally{_exporting=false;_export.IsEnabled=_ratings.IsEnabled=true;UpdatePlan();}
    }
}
