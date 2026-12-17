using System.Windows;

namespace Kombos
{
    public partial class App : Application
    {
        protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
        {
            base.OnSessionEnding(e);
            // Αν δεν ακυρωθεί, το WPF κάνει αμέσως Shutdown και αγνοεί το e.Cancel των παραθύρων.
            if (!e.Cancel && MainWindow is global::Kombos.MainWindow window) window.PrepareForSessionEnd();
        }
    }
}
