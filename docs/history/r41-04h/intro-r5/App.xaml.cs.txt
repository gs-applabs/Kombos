using System.Windows;

namespace Kombos
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            // Optional post-install introduction (installer [Run]): only the video window - no main window, tray, settings or network.
            var introIdx = System.Array.IndexOf(e.Args, "--installer-intro");
            if (introIdx >= 0)
            {
                StartupUri = null;
                try
                {
                    MainWindow = new IntroWindow(introIdx + 1 < e.Args.Length ? e.Args[introIdx + 1] : null);
                    ShutdownMode = ShutdownMode.OnMainWindowClose;
                    MainWindow.Show();
                }
                catch { Shutdown(); }
                return;
            }
            base.OnStartup(e);
        }
    }
}
