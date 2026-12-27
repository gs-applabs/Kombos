using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Kombos.Localization;

namespace Kombos.Linux;

/// <summary>One native tray icon per desktop lifetime. Reuses the existing
/// window commands, localization and application icon.</summary>
internal sealed class LinuxTrayService : IDisposable
{
    private readonly Application _app;
    private readonly TrayIcon _icon;
    private readonly NativeMenuItem _open=new(),_chat=new(),_gateway=new(),_exit=new();
    private bool _disposed;

    internal LinuxTrayService(Application app,WindowIcon icon,Action open,Action chat,Action gateway,Action exit)
    {
        _app=app;
        var menu=new NativeMenu();
        void Dispatch(Action command)=>Dispatcher.UIThread.Post(()=>{if(!_disposed)command();});
        _open.Click+=(_,_)=>Dispatch(open);
        _chat.Click+=(_,_)=>Dispatch(chat);
        _gateway.Click+=(_,_)=>Dispatch(gateway);
        _exit.Click+=(_,_)=>Dispatch(exit);
        menu.Items.Add(_open);menu.Items.Add(_chat);menu.Items.Add(_gateway);
        menu.Items.Add(new NativeMenuItemSeparator());menu.Items.Add(_exit);
        _icon=new TrayIcon{Icon=icon,Menu=menu,IsVisible=true};
        _icon.Clicked+=(_,_)=>Dispatch(open);
        ApplyTexts();
        // Avalonia owns the registered native icon. Do not register another
        // collection on theme/language refresh.
        try{TrayIcon.SetIcons(_app,new TrayIcons{_icon});}
        catch{_icon.Dispose();throw;}
    }

    private static string T(string el,string en,string fr,string de)=>L.PickToolText(el,en,fr,de);
    internal void ApplyTexts()
    {
        if(_disposed)return;
        _icon.ToolTipText=L.HeaderTitle;
        _open.Header=T("Άνοιγμα Κόμβου","Open Kombos","Ouvrir Kombos","Kombos öffnen");
        _chat.Header=L.NewChatButton;
        _gateway.Header="Gateway";
        _exit.Header=T("Έξοδος","Exit","Quitter","Beenden");
    }

    public void Dispose()
    {
        if(_disposed)return;
        _disposed=true;
        // Releasing the registered collection disposes its icon via Avalonia.
        TrayIcon.SetIcons(_app,null);
    }
}
