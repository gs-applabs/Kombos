using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

using Kombos.Localization;

namespace Kombos
{
    /// <summary>Kombos Anywhere (v4.5.0) - tray-activated (global shortcuts intentionally disabled)
    /// mini quick-capture bar. Στέλνει ΜΙΑ αυτόνομη ερώτηση στον κεντρικό agent χωρίς να αγγίζει την
    /// τρέχουσα κύρια συζήτηση (βλ. MainWindow.QuickAskAsync) - πατώντας "Προσθήκη στη συζήτηση" το Q&amp;A
    /// καταγράφεται κανονικά στο ιστορικό. Κλείνει με Esc ή μόλις χάσει το focus (σαν launcher, όχι
    /// κανονικό παράθυρο).</summary>
    public partial class AnywhereBarWindow : Window
    {
        private readonly MainWindow _owner;
        private CancellationTokenSource? _cts;
        private bool _closed;
        private bool _hasReply;
        private string _lastPrompt = "";
        private string _lastReply = "";

        public AnywhereBarWindow(MainWindow owner)
        {
            InitializeComponent();
            _owner = owner;

            AnywhereHintText.Text = L.AnywhereHint;
            AnywhereAddToChatButton.Content = L.AnywhereAddToChat;
            AnywhereCopyButton.Content = L.CopyAsPlainText;
            AnywhereStopButton.Content = L.StopButton;
            AnywhereSendButton.Content = L.SendButton;
            AnywhereInputBox.TextChanged += (_, _) => UpdateSubmitState();
            UpdateSubmitState();

            var workArea = SystemParameters.WorkArea;
            Width = Math.Min(Width, Math.Max(1, workArea.Width - 24));
            MaxHeight = Math.Max(1, workArea.Height - 24);
            Left = workArea.Left + (workArea.Width - Width) / 2;
            Top = workArea.Top + 12;
            SizeChanged += (_, _) => Top = Math.Max(workArea.Top, Math.Min(workArea.Top + 120, workArea.Bottom - ActualHeight));

            Loaded += (s, e) => AnywhereInputBox.Focus();
        }

        protected override void OnClosed(EventArgs e)
        {
            _closed = true;
            _hasReply = false;
            try { _cts?.Cancel(); }
            finally { base.OnClosed(e); }
        }

        private void AnywhereBarWindow_Deactivated(object sender, EventArgs e)
        {
            if (!_closed) Close();
        }

        private void AnywhereBarWindow_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape && Keyboard.Modifiers == ModifierKeys.None && !e.IsRepeat) { e.Handled = true; Close(); }
        }

        internal const int MaxPromptLength = 16000;
        public static bool CanSubmitQuickAsk(bool closed, bool busy, string? prompt) =>
            !closed && !busy && prompt is { Length: <= MaxPromptLength } && !string.IsNullOrWhiteSpace(prompt);

        private void UpdateSubmitState() =>
            AnywhereSendButton.IsEnabled = CanSubmitQuickAsk(_closed, _cts != null, AnywhereInputBox.Text);

        private async void AnywhereInputBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Enter || Keyboard.Modifiers != ModifierKeys.None || e.IsRepeat) return;
            e.Handled = true;
            await SubmitAsync();
        }

        private async void AnywhereSendButton_Click(object sender, RoutedEventArgs e) => await SubmitAsync();

        private async Task SubmitAsync()
        {
            if (!CanSubmitQuickAsk(_closed, _cts != null, AnywhereInputBox.Text)) return;
            var prompt = AnywhereInputBox.Text.Trim();
            AnywhereInputBox.IsEnabled = false;
            AnywhereSendButton.IsEnabled = false;
            AnywhereResultBorder.Visibility = Visibility.Visible;
            AnywhereResultText.Text = L.AnywhereThinking;
            AnywhereHintText.Text = L.AnywhereHint;
            AnywhereAddToChatButton.Visibility = Visibility.Collapsed;
            AnywhereCopyButton.Visibility = Visibility.Collapsed;
            AnywhereStopButton.Visibility = Visibility.Visible;
            AnywhereStopButton.IsEnabled = true;

            _hasReply = false;
            _lastPrompt = _lastReply = "";
            using var request = new CancellationTokenSource();
            _cts = request;
            try
            {
                var reply = await _owner.QuickAskAsync(prompt, request.Token);
                if (_closed || request.IsCancellationRequested) return;
                _hasReply = true;
                _lastPrompt = prompt;
                _lastReply = reply;
                AnywhereResultText.Text = reply;
                AnywhereAddToChatButton.Visibility = Visibility.Visible;
                AnywhereCopyButton.Visibility = Visibility.Visible;
            }
            catch (OperationCanceledException) when (_closed || request.IsCancellationRequested) { }
            catch (Exception)
            {
                if (!_closed && !request.IsCancellationRequested) AnywhereResultText.Text = L.SomethingWentWrong("");
            }
            finally
            {
                _cts = null;
                if (!_closed)
                {
                    AnywhereStopButton.Visibility = Visibility.Collapsed;
                    if (request.IsCancellationRequested) AnywhereResultText.Text = L.AnywhereCancelled;
                    AnywhereInputBox.IsEnabled = true;
                    UpdateSubmitState();
                    AnywhereInputBox.Focus();
                }
            }
        }

        private void AnywhereStopButton_Click(object sender, RoutedEventArgs e)
        {
            if (_closed || _cts == null) return;
            AnywhereStopButton.IsEnabled = false;
            _cts.Cancel();
        }

        private void AnywhereCopyButton_Click(object sender, RoutedEventArgs e)
        {
            if (_closed || !_hasReply || string.IsNullOrEmpty(_lastReply)) return;
            try { Clipboard.SetText(_lastReply); AnywhereHintText.Text = L.CopiedLabel; }
            catch (System.Runtime.InteropServices.ExternalException) { AnywhereHintText.Text = L.AnywhereClipboardUnavailable; }
        }

        private void AnywhereAddToChatButton_Click(object sender, RoutedEventArgs e)
        {
            if (_closed || !_hasReply) return;
            if (!_owner.TryAppendQuickAskToConversation(_lastPrompt, _lastReply))
            {
                // Keep the result available so the user can retry after the main response.
                AnywhereHintText.Text = L.AnywhereAppendUnavailable;
                return;
            }
            _hasReply = false;
            Close();
            _owner.ShowAndActivate();
        }
    }
}
