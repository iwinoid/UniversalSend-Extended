using System;
using System.Threading.Tasks;
using UniversalSend.Controls.ContentDialogControls;
using UniversalSend.Models;
using UniversalSend.Models.Protocol;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media.Animation;
using Windows.UI.Xaml.Navigation;

namespace UniversalSend.Views
{
    public sealed partial class RootPage15063 : Page
    {
        private bool _isInited;

        public RootPage15063()
        {
            InitializeComponent();
            NavigationCacheMode = NavigationCacheMode.Required;
        }

        private void BottomAppBarSettingsButton_Click(object sender, RoutedEventArgs e)
        {
            MainFrame.Navigate(typeof(SettingsPage));
        }

        private void BottomAppBarSendButton_Click(object sender, RoutedEventArgs e)
        {
            MainFrame.Navigate(typeof(SendPage));
        }

        private void BottomAppBarReceiveButton_Click(object sender, RoutedEventArgs e)
        {
            MainFrame.Navigate(typeof(ReceivePage));
        }

        private async void Page_Loaded(object sender, RoutedEventArgs e)
        {
            if (!_isInited)
            {
                _isInited = true;
                MainFrame.Navigate(typeof(ReceivePage));
                _ = StartHttpServerAsync();
                LocalSendRuntime.IncomingUploadRequested += LocalSendRuntime_IncomingUploadRequested;
                LocalSendRuntime.IncomingUploadAutoAccepted += LocalSendRuntime_IncomingUploadAutoAccepted;
                SendManager.SendPrepared += SendManager_SendPrepared;
                NavigateHelper.NavigateToHistoryPageEvent += NavigateHelper_NavigateToHistoryPageEvent;
            }
            while (await StorageHelper.GetReceiveStorageFolderAsync() == null)
            {
                await ProgramData.ContentDialogManager.ShowContentDialogAsync(new PickReceiveFolderControl());
            }
        }

        private async void NavigateHelper_NavigateToHistoryPageEvent(object sender, EventArgs e)
        {
            await Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Normal, () =>
            {
                Frame.Navigate(typeof(HistoryPage), null, new DrillInNavigationTransitionInfo());
            });
        }

        private async void SendManager_SendPrepared(object sender, EventArgs e)
        {
            await Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Normal, () =>
            {
                Frame.Navigate(typeof(FileSendingPage), sender);
            });
        }

        private async void LocalSendRuntime_IncomingUploadRequested(PendingUploadPreparation pending)
        {
            await Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Normal, () =>
            {
                if (Frame.CurrentSourcePageType != typeof(ConfirmReceiptPage))
                    Frame.Navigate(typeof(ConfirmReceiptPage), pending);
            });
        }

        private async void LocalSendRuntime_IncomingUploadAutoAccepted()
        {
            await Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Normal, () =>
            {
                var backStack = Frame.BackStack;
                if (backStack.Count > 0 && backStack[backStack.Count - 1].SourcePageType == typeof(ConfirmReceiptPage))
                    backStack.RemoveAt(backStack.Count - 1);
                if (Frame.CurrentSourcePageType != typeof(FileReceivingPage))
                    Frame.Navigate(typeof(FileReceivingPage));
            });
        }

        private async Task StartHttpServerAsync()
        {
            try
            {
                await LocalSendRuntime.StartAsync();
            }
            catch (Exception ex)
            {
                RuntimeLog.Write("Server start failed: " + ex.GetType().Name + ": " + ex.Message);
            }
        }
    }
}
