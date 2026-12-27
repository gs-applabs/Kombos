using System.Windows;

namespace Kombos
{
    public partial class App : Application
    {
        private bool _installerIntro;
        private IntroWindow? _introProcess;

        protected override void OnStartup(StartupEventArgs e)
        {
            if (e.Args.Length > 0 && e.Args[0] == "--installer-intro")
            {
                _installerIntro = true;
                StartupUri = null;
                ShutdownMode = ShutdownMode.OnMainWindowClose;
                base.OnStartup(e);
                try { _introProcess = new IntroWindow(e.Args.Length > 1 ? e.Args[1] : null); MainWindow = _introProcess; _introProcess.Show(); }
                catch { Environment.ExitCode = IntroWindow.Rejected; Shutdown(IntroWindow.Rejected); }
                return;
            }
            base.OnStartup(e);
        }

        protected override void OnExit(ExitEventArgs e)
        {
            base.OnExit(e);
            if (_installerIntro) e.ApplicationExitCode = _introProcess?.Outcome ?? IntroWindow.Rejected;
        }

        protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
        {
            base.OnSessionEnding(e);
            // Αν δεν ακυρωθεί, το WPF κάνει αμέσως Shutdown και αγνοεί το e.Cancel των παραθύρων.
            if (!e.Cancel && MainWindow is global::Kombos.MainWindow window) window.PrepareForSessionEnd();
        }
    }
}
