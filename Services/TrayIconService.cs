using System;
using System.Reflection;
using System.Windows.Forms;

namespace Kombos.Services
{
    /// <summary>Εικονίδιο στην περιοχή ειδοποιήσεων των Windows (system tray) - επιτρέπει στο Kombos να "τρέχει
    /// στο παρασκήνιο" (κλείσιμο του παραθύρου = απόκρυψη, όχι έξοδος) με γρήγορη πρόσβαση μέσω δεξί-κλικ/διπλό
    /// κλικ. Ξεχωριστό αρχείο ώστε το `using System.Windows.Forms;` να μην συγκρούεται με τα WPF ομώνυμα
    /// (MessageBox, Clipboard κ.ά.) που ήδη χρησιμοποιεί το MainWindow.</summary>
    public class TrayIconService : IDisposable
    {
        private readonly NotifyIcon _icon;
        private readonly ToolStripMenuItem _openItem;
        private readonly ToolStripMenuItem _newChatItem;
        private readonly ToolStripMenuItem _accountsItem;
        private readonly ToolStripMenuItem _exitItem;
        private ToolStripMenuItem? _anywhereItem;
        private ToolStripMenuItem? _guideItem;
        private ToolStripMenuItem? _suiteItem;
        private Action? _balloonAction;
        private bool _disposed;

        public event Action? OpenRequested;
        public event Action? NewChatRequested;
        public event Action? AccountsRequested;
        public event Action? ExitRequested;

        public TrayIconService(string tooltip, string openText, string newChatText, string accountsText, string exitText)
        {
            System.Drawing.Icon appIcon;
            try
            {
                appIcon = System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location)
                          ?? System.Drawing.SystemIcons.Application;
            }
            catch { appIcon = System.Drawing.SystemIcons.Application; }

            _openItem = new ToolStripMenuItem(openText);
            _newChatItem = new ToolStripMenuItem(newChatText);
            _accountsItem = new ToolStripMenuItem(accountsText);
            _exitItem = new ToolStripMenuItem(exitText);
            _openItem.Click += (s, e) => OpenRequested?.Invoke();
            _newChatItem.Click += (s, e) => NewChatRequested?.Invoke();
            _accountsItem.Click += (s, e) => AccountsRequested?.Invoke();
            _exitItem.Click += (s, e) => ExitRequested?.Invoke();

            var menu = new ContextMenuStrip();
            menu.Items.Add(_openItem);
            menu.Items.Add(_newChatItem);
            menu.Items.Add(_accountsItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(_exitItem);

            _icon = new NotifyIcon
            {
                Icon = appIcon,
                Text = Truncate(tooltip),
                Visible = true,
                ContextMenuStrip = menu
            };
            _icon.DoubleClick += (s, e) => OpenRequested?.Invoke();
            _icon.BalloonTipClosed += (s, e) => _balloonAction = null;
            _icon.BalloonTipClicked += (s, e) =>
            {
                var action = _balloonAction; _balloonAction = null;
                if (action != null) action(); else OpenRequested?.Invoke();
            };
        }

        /// <summary>Ειδοποίηση (balloon) όταν φτάνει απάντηση ενώ το παράθυρο δεν είναι στο προσκήνιο - κλικ
        /// πάνω της φέρνει το Kombos μπροστά, ίδια λογική με διπλό κλικ στο εικονίδιο.</summary>
        public void ShowNotification(string title, string text, Action? onClick = null)
            => TryShowNotification(title, text, onClick);

        // Accepted means submitted to Windows, not observed on screen.
        public bool TryShowNotification(string title, string text, Action? onClick = null)
        {
            if (_disposed || !_icon.Visible || _icon.Icon == null ||
                string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(text)) return false;
            var previous = _balloonAction;
            try
            {
                _balloonAction = onClick;
                _icon.ShowBalloonTip(4000, Truncate(title), Truncate(text, 240), ToolTipIcon.Info);
                return true;
            }
            catch
            {
                _balloonAction = previous;
                return false;
            }
        }

        /// <summary>Προσθέτει στο μενού του tray τα "Οδηγός καλωσορίσματος" και "Η οικογένεια Opsis" (πριν το Έξοδος).</summary>
        public void SetExtraItems(string guideText, string suiteText, Action onGuide, Action onSuite)
        {
            if (_guideItem != null) { SetExtraTexts(guideText, suiteText); return; }
            _guideItem = new ToolStripMenuItem(guideText);
            _suiteItem = new ToolStripMenuItem(suiteText);
            _guideItem.Click += (s, e) => onGuide();
            _suiteItem.Click += (s, e) => onSuite();
            var items = _icon.ContextMenuStrip!.Items;
            int at = items.IndexOf(_exitItem) - 1; // πριν τον διαχωριστή του Έξοδος
            items.Insert(at, _guideItem);
            items.Insert(at + 1, _suiteItem);
        }

        public void SetAnywhereItem(string text, Action onOpen)
        {
            if (_anywhereItem != null) { _anywhereItem.Text = text; return; }
            _anywhereItem = new ToolStripMenuItem(text);
            _anywhereItem.Click += (s, e) => onOpen();
            _icon.ContextMenuStrip!.Items.Insert(1, _anywhereItem);
        }

        public void SetAnywhereText(string text)
        {
            if (_anywhereItem != null) _anywhereItem.Text = text;
        }

        public void SetExtraTexts(string guideText, string suiteText)
        {
            if (_guideItem != null) _guideItem.Text = guideText;
            if (_suiteItem != null) _suiteItem.Text = suiteText;
        }

        /// <summary>Ενημέρωση κειμένων μετά από αλλαγή γλώσσας.</summary>
        public void ApplyTexts(string tooltip, string openText, string newChatText, string accountsText, string exitText)
        {
            _icon.Text = Truncate(tooltip);
            _openItem.Text = openText;
            _newChatItem.Text = newChatText;
            _accountsItem.Text = accountsText;
            _exitItem.Text = exitText;
        }

        // Το NotifyIcon.Text έχει ιστορικό όριο 63 χαρακτήρων σε παλιότερα Windows - κόβουμε προληπτικά.
        private static string Truncate(string s, int max = 63)
        {
            if (s.Length <= max) return s;
            int length = max - 1;
            if (length > 0 && char.IsHighSurrogate(s[length - 1])) length--;
            return s[..length] + "…";
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _balloonAction = null;
            _icon.Visible = false;
            _icon.Dispose();
        }
    }
}
