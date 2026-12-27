using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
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
    private readonly TextBox _report=new(){AcceptsReturn=true,IsReadOnly=true,TextWrapping=TextWrapping.Wrap,MinHeight=180,MaxHeight=360};
    private readonly Button _run=new(),_cancel=new();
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
        Label(T("Η ίδια ερώτηση σε έως 5 εγκατεστημένα μοντέλα Ollama. Μόνο τοπικά, χωρίς αυτόματη αποθήκευση ή βαθμολόγηση.","Same prompt for up to 5 installed Ollama models. Local only, no automatic saving or rating.","Même question pour 5 modèles Ollama installés au maximum. Local uniquement, sans sauvegarde ni note automatique.","Dieselbe Frage an bis zu 5 installierte Ollama-Modelle. Nur lokal, keine automatische Speicherung oder Bewertung."));
        foreach(var model in models.Where(LocalGatewayClient.ValidModel).Distinct(StringComparer.Ordinal).Take(100))
        {
            var box=new CheckBox{Content=model,IsChecked=model==preferred};
            _choices.Add((model,box));_models.Children.Add(box);
        }
        if(_choices.Count==0)Label(T("Εντοπίστε πρώτα μοντέλα Ollama στο κύριο παράθυρο.","Discover Ollama models in the main window first.","Détectez d’abord les modèles Ollama dans la fenêtre principale.","Zuerst Ollama-Modelle im Hauptfenster erkennen."));
        body.Children.Add(new ScrollViewer{Content=_models,MaxHeight=180});
        Label(T("Κοινή ερώτηση","Common prompt","Question commune","Gemeinsame Frage"));body.Children.Add(_prompt);
        _consent.Content=T("Εγκρίνω τις επιλεγμένες τοπικές κλήσεις","I approve the selected local calls","J’approuve les appels locaux sélectionnés","Ich genehmige die ausgewählten lokalen Aufrufe");
        body.Children.Add(_consent);
        _run.Content=T("Σύγκριση","Compare","Comparer","Vergleichen");_run.IsEnabled=_choices.Count>0;
        _cancel.Content=T("Ακύρωση","Cancel","Annuler","Abbrechen");_cancel.IsEnabled=false;
        _run.Click+=async (_,_)=>await RunAsync();_cancel.Click+=(_,_)=>_active?.Cancel();
        var actions=new WrapPanel{Children={_run,_cancel}};body.Children.Add(actions);
        body.Children.Add(_status);body.Children.Add(_report);
        Content=new ScrollViewer{Content=body};
        Closing+=(_,e)=>{if(_active!=null){_active.Cancel();e.Cancel=true;}};
    }
    private async Task RunAsync()
    {
        if(_active!=null)return;
        var models=_choices.Where(c=>c.Box.IsChecked==true).Select(c=>c.Model).ToArray();
        var prompt=(_prompt.Text??"").Trim();
        if(models.Length is <1 or >LinuxEvaluationSession.MaxModels||prompt.Length==0||_consent.IsChecked!=true)
        {
            _status.Text=T("Επιλέξτε 1–5 μοντέλα, γράψτε ερώτηση και εγκρίνετε τις κλήσεις.","Select 1–5 models, enter a prompt and approve the calls.","Choisissez 1–5 modèles, une question et approuvez les appels.","1–5 Modelle auswählen, Frage eingeben und Aufrufe genehmigen.");return;
        }
        using var cts=new CancellationTokenSource();_active=cts;
        _results.Clear();_report.Text="";_status.Text="0 / "+models.Length;
        _run.IsEnabled=_models.IsEnabled=_prompt.IsEnabled=_consent.IsEnabled=false;_cancel.IsEnabled=true;
        try
        {
            await LinuxEvaluationSession.RunAsync(prompt,models,true,cts.Token,result=>
            {
                _results.Add(result);
            });
            _status.Text=T("Ολοκληρώθηκε","Completed","Terminé","Abgeschlossen")+" · "+_results.Count+" / "+models.Length;
        }
        catch(OperationCanceledException){_status.Text=T("Ακυρώθηκε","Cancelled","Annulé","Abgebrochen");}
        catch(Exception ex){_status.Text=T("Αποτυχία","Failed","Échec","Fehler")+" · "+ex.GetType().Name;}
        finally
        {
            _report.Text=string.Join("\n\n",_results.Select(result=>
                result.Provider+" · "+result.AtUtc.ToString("yyyy-MM-dd HH:mm:ss 'UTC'")+" · "+
                (result.Success?T("Επιτυχία","Success","Succès","Erfolg"):T("Αποτυχία","Failure","Échec","Fehler"))+
                " · "+result.Milliseconds+" ms · "+(result.InputTokens+result.OutputTokens)+" tokens\n"+result.Reply));
            _active=null;_run.IsEnabled=_models.IsEnabled=_prompt.IsEnabled=_consent.IsEnabled=true;
            _cancel.IsEnabled=false;_consent.IsChecked=false;
        }
    }
}
