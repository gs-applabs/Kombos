using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Kombos.Localization;
using Kombos.Services;

namespace Kombos.Linux;

internal sealed class LinuxGatewayWindow:Window
{
    private static string T(string el,string en,string fr,string de)=>L.PickToolText(el,en,fr,de);
    private readonly LinuxGatewaySession _session;
    private readonly string? _model;
    private readonly NumericUpDown _port=new(){Minimum=1024,Maximum=65535,Value=17351};
    private readonly NumericUpDown _limit=new(){Minimum=1,Maximum=1000,Value=60};
    private readonly TextBlock _status=new(){TextWrapping=TextWrapping.Wrap},_counts=new(){TextWrapping=TextWrapping.Wrap},_error=new(){TextWrapping=TextWrapping.Wrap};
    private readonly TextBox _endpoint=new(){IsReadOnly=true},_token=new(){IsReadOnly=true,IsVisible=false};
    private readonly Button _start,_stop,_reveal;
    private readonly DispatcherTimer _timer=new(){Interval=TimeSpan.FromSeconds(1)};
    public LinuxGatewayWindow(LinuxGatewaySession session,string? model,bool dark)
    {
        _session=session;_model=model;
        Title=T("Τοπική πύλη Κόμβου","Kombos local gateway","Passerelle locale Kombos","Lokales Kombos-Gateway");
        Width=680;Height=570;MinWidth=480;MinHeight=400;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        RequestedThemeVariant=dark?ThemeVariant.Dark:ThemeVariant.Light;
        var body=new StackPanel{Spacing=8,Margin=new Thickness(18)};
        void Label(string s)=>body.Children.Add(new TextBlock{Text=s,TextWrapping=TextWrapping.Wrap});
        Button Make(string label,Action action){var b=new Button{Content=label};b.Click+=(_,_)=>action();return b;}
        Label(T("Μόνο 127.0.0.1, υποχρεωτικό token συνεδρίας και το επιλεγμένο τοπικό Ollama. Δεν χρησιμοποιούνται απομακρυσμένοι πάροχοι. Η πύλη κλείνει μαζί με την εφαρμογή.","127.0.0.1 only, mandatory session token and selected local Ollama. No remote providers. The gateway stops when the app closes.","127.0.0.1 uniquement, jeton de session obligatoire et Ollama local sélectionné. Aucun fournisseur distant. Arrêt avec l’application.","Nur 127.0.0.1, Sitzungstoken und gewähltes lokales Ollama. Keine entfernten Anbieter. Ende beim Schließen der App."));
        Label(T("Θύρα","Port","Port","Port"));body.Children.Add(_port);
        Label(T("Μέγιστες απόπειρες ανά ώρα","Maximum attempts per hour","Tentatives maximales par heure","Maximale Versuche pro Stunde"));body.Children.Add(_limit);
        var row=new WrapPanel();
        _start=Make(T("Ενεργοποίηση","Start","Démarrer","Starten"),()=>{
            if(!_session.Start((int)(_port.Value??0),_model??"",(int)(_limit.Value??0),out _))
                _error.Text=T("Η εκκίνηση απέτυχε. Ελέγξτε μοντέλο και διαθέσιμη θύρα.","Start failed. Check model and available port.","Échec du démarrage. Vérifiez le modèle et le port.","Start fehlgeschlagen. Modell und Port prüfen.");
            else _error.Text="";
            HideToken();Refresh();
        });
        _stop=Make(T("Διακοπή και ανάκληση token","Stop and revoke token","Arrêter et révoquer","Stoppen und Token widerrufen"),()=>{_session.Stop();HideToken();Refresh();});
        row.Children.Add(_start);row.Children.Add(_stop);body.Children.Add(row);
        body.Children.Add(_status);body.Children.Add(_counts);body.Children.Add(_error);
        Label("Base URL");body.Children.Add(_endpoint);Label("Model: kombos-local");
        _reveal=Make(T("Εμφάνιση token συνεδρίας","Show session token","Afficher le jeton","Sitzungstoken anzeigen"),()=>{
            if(_token.IsVisible)HideToken();
            else if(_session.Token is {} token){_token.Text=token;_token.IsVisible=true;_reveal.Content=T("Απόκρυψη token","Hide token","Masquer le jeton","Token ausblenden");}
        });
        body.Children.Add(_reveal);body.Children.Add(_token);
        Label(T("Το token δεν αποθηκεύεται. Νέα εκκίνηση δημιουργεί νέο token. Το κλείσιμο του παραθύρου δεν διακόπτει την πύλη.","The token is not saved. Restart creates a new token. Closing this dialog does not stop the gateway.","Le jeton n’est pas enregistré. Un nouveau démarrage crée un nouveau jeton. Fermer cette fenêtre ne coupe pas la passerelle.","Token wird nicht gespeichert. Neustart erzeugt ein neues Token. Schließen dieses Fensters stoppt das Gateway nicht."));
        Content=new ScrollViewer{Content=body};
        if(session.Running){_port.Value=session.Port;_limit.Value=session.HourlyLimit;}
        _timer.Tick+=(_,_)=>Refresh();
        Deactivated+=(_,_)=>HideToken();
        Closed+=(_,_)=>{_timer.Stop();HideToken();};
        Refresh();_timer.Start();
    }
    private void HideToken(){_token.Text="";_token.IsVisible=false;_reveal.Content=T("Εμφάνιση token συνεδρίας","Show session token","Afficher le jeton","Sitzungstoken anzeigen");}
    private void Refresh()
    {
        bool running=_session.Running;
        _start.IsEnabled=!running&&LocalGatewayClient.ValidModel(_model);
        _stop.IsEnabled=_reveal.IsEnabled=running;
        _port.IsEnabled=_limit.IsEnabled=!running;
        if(running){_port.Value=_session.Port;_limit.Value=_session.HourlyLimit;}
        _endpoint.Text=running?$"http://127.0.0.1:{_session.Port}/v1":"";
        _status.Text=(running?T("Ενεργή","Running","Active","Aktiv"):T("Ανενεργή","Stopped","Arrêtée","Gestoppt"))+" · "+(_session.Model??_model??"—");
        var c=_session.Counts;
        _counts.Text=T("Επιτυχείς / αποτυχημένες κλήσεις: ","Successful / failed calls: ","Appels réussis / échoués : ","Erfolgreiche / fehlgeschlagene Aufrufe: ")+c.Success+" / "+c.Failure;
        if(!running&&_token.IsVisible)HideToken();
    }
}
