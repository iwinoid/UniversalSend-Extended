using System;
using System.Collections.ObjectModel;
using System.Linq;
using UniversalSend.Models;
using UniversalSend.Models.Protocol;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;

namespace UniversalSend.Views
{
    public sealed class ConfirmFileItem
    {
        public string FileId { get; set; }
        public string FileName { get; set; }
        public string SizeText { get; set; }
        public bool IsSelected { get; set; } = true;
    }

    public sealed partial class ConfirmReceiptPage : Page
    {
        public PendingUploadPreparation Pending { get; private set; }
        public ObservableCollection<ConfirmFileItem> Files { get; } = new ObservableCollection<ConfirmFileItem>();

        public ConfirmReceiptPage()
        {
            this.InitializeComponent();
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            Pending = e.Parameter as PendingUploadPreparation;
            if (Pending == null)
            {
                SenderAliasTextBlock.Text = LocalizeManager.GetLocalizedString("ConfirmReceiptPage_RequestExpired");
                return;
            }
            SenderAliasTextBlock.Text = Pending.Sender == null || string.IsNullOrEmpty(Pending.Sender.Alias)
                ? LocalizeManager.GetLocalizedString("Common_UnknownDevice")
                : Pending.Sender.Alias;
            var model = Pending.Sender == null ? "" : Pending.Sender.DeviceModel;
            string message;
            if (LocalSendMessages.TryGetMessagePreview(Pending.Files, out message))
            {
                MessageTextBlock.Text = message;
                MessagePanel.Visibility = Visibility.Visible;
                FilesListView.Visibility = Visibility.Collapsed;
                AcceptButtonText.Text = LocalizeManager.GetLocalizedString("ConfirmReceiptPage_AcceptMessageButton");
                SenderDetailTextBlock.Text = string.IsNullOrEmpty(model)
                    ? LocalizeManager.GetLocalizedString("ConfirmReceiptPage_WantsToSendMessage")
                    : string.Format(LocalizeManager.GetLocalizedString("ConfirmReceiptPage_SenderWantsToSendMessage"), model);
            }
            else
            {
                SenderDetailTextBlock.Text = string.IsNullOrEmpty(model)
                    ? string.Format(LocalizeManager.GetLocalizedString("ConfirmReceiptPage_WantsToSendFiles"), Pending.Files.Count)
                    : string.Format(LocalizeManager.GetLocalizedString("ConfirmReceiptPage_SenderWantsToSendFiles"), model, Pending.Files.Count);
            }
            VerifySenderButton.Visibility = Pending.Sender != null &&
                                             string.Equals(Pending.Sender.Protocol, "https", StringComparison.OrdinalIgnoreCase) &&
                                             !string.IsNullOrWhiteSpace(Pending.Sender.Fingerprint)
                ? Visibility.Visible
                : Visibility.Collapsed;
            Files.Clear();
            foreach (var file in Pending.Files.Values)
            {
                Files.Add(new ConfirmFileItem
                {
                    FileId = file.Id,
                    FileName = file.FileName,
                    SizeText = StringHelper.GetByteUnit(file.Size),
                });
            }
            FilesListView.ItemsSource = Files;
        }

        private void VerifySenderButton_Click(object sender, RoutedEventArgs e)
        {
            if (Pending == null || Pending.Sender == null)
                return;
            Frame.Navigate(typeof(VerifyPage), new VerifyPageParameters
            {
                PeerAlias = Pending.Sender.Alias ?? "",
                PeerFingerprint = Pending.Sender.Fingerprint ?? "",
                PeerProtocol = Pending.Sender.Protocol ?? "",
            });
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            if (Pending != null)
                LocalSendRuntime.RejectIncomingUpload(Pending.SessionId);
            if (Frame.CanGoBack)
                Frame.GoBack();
        }

        private void AcceptButton_Click(object sender, RoutedEventArgs e)
        {
            if (Pending == null)
            {
                if (Frame.CanGoBack) Frame.GoBack();
                return;
            }
            string message;
            if (LocalSendMessages.TryGetMessagePreview(Pending.Files, out message))
            {
                var history = LocalSendRuntime.AcceptIncomingMessage(Pending);
                if (history == null)
                {
                    if (Frame.CanGoBack) Frame.GoBack();
                    return;
                }
                RuntimeLog.Write("Confirm accept message; backstack-before=" + FormatBackStack());
                Frame.Navigate(typeof(ReceivedTextPage), history);
                var messageBackStack = Frame.BackStack;
                if (messageBackStack.Count > 0 &&
                    messageBackStack[messageBackStack.Count - 1].SourcePageType == typeof(ConfirmReceiptPage))
                    messageBackStack.RemoveAt(messageBackStack.Count - 1);
                return;
            }
            var accepted = Files.Where(file => file.IsSelected).Select(file => file.FileId).ToList();
            if (accepted.Count == 0)
            {
                HintTextBlock.Text = LocalizeManager.GetLocalizedString("ConfirmReceiptPage_SelectionHint");
                return;
            }
            if (!LocalSendRuntime.AcceptIncomingUpload(Pending.SessionId, accepted))
            {
                if (Frame.CanGoBack)
                    Frame.GoBack();
                return;
            }
            // Do not rely on the root page reacting to an event after the UI thread
            // unwinds; navigate directly from the page that owns the Accept click.
            RuntimeLog.Write("Confirm accept; backstack-before=" + FormatBackStack());
            Frame.Navigate(typeof(FileReceivingPage));
            // Frame.BackStack contains only pages before the current one. Navigate first,
            // then remove the ConfirmReceiptPage entry that this navigation just pushed,
            // so "完成"/Back from the receiving page returns to RootPage, not to this page.
            var backStack = Frame.BackStack;
            if (backStack.Count > 0 && backStack[backStack.Count - 1].SourcePageType == typeof(ConfirmReceiptPage))
                backStack.RemoveAt(backStack.Count - 1);
            RuntimeLog.Write("Confirm accept navigated; current=" + Frame.CurrentSourcePageType.Name +
                              "; backstack=" + FormatBackStack());
        }

        private string FormatBackStack()
        {
            return string.Join(">", Frame.BackStack.Select(entry => entry.SourcePageType.Name));
        }
    }
}
