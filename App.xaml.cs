using System.Windows;

namespace Kombos
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            if (e.Args.Length > 0 && e.Args[0] == "--installer-intro")
            {
                StartupUri = null;
                ShutdownMode = ShutdownMode.OnMainWindowClose;
                base.OnStartup(e);
                try { MainWindow = new IntroWindow(e.Args.Length > 1 ? e.Args[1] : null); MainWindow.Show(); }
                catch { Environment.ExitCode = IntroWindow.Rejected; Shutdown(IntroWindow.Rejected); }
                return;
            }
            base.OnStartup(e);
        }

        protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
        {
            base.OnSessionEnding(e);
            // Αν δεν ακυρωθεί, το WPF κάνει αμέσως Shutdown και αγνοεί το e.Cancel των παραθύρων.
            if (!e.Cancel && MainWindow is global::Kombos.MainWindow window) window.PrepareForSessionEnd();
        }
    }
}
