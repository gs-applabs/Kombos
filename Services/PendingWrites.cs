using System;
using System.Threading.Tasks;

namespace Kombos.Services
{
    /// <summary>Παρακολουθεί τις εγγραφές παρασκηνίου ώστε η έξοδος να περιμένει και όσες ξεκίνησαν νωρίτερα,
    /// όχι μόνο την τελευταία. Χρήση από ένα thread (UI).</summary>
    internal sealed class PendingWrites
    {
        private Task _all = Task.CompletedTask;

        public void Track(Task write) => _all = _all.IsCompleted ? write : Task.WhenAll(_all, write);

        /// <summary>false αν κάτι δεν ολοκληρώθηκε μέσα στο όριο ή απέτυχε.</summary>
        public bool Wait(TimeSpan timeout)
        {
            try { return _all.Wait(timeout); }
            catch (AggregateException) { return false; }
        }
    }
}
