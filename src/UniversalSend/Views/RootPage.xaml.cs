using System;
using System.Diagnostics;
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
    public sealed partial class RootPage : Page
    {
        bool isInited = false;

        public RootPage()
        {
            this.InitializeComponent();
            this.NavigationCacheMode = NavigationCacheMode.Required;
        }

        private void MainNavigationView_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
        {
            switch (((NavigationViewItem)sender.SelectedItem).Tag.ToString())
            {
                case "Receive":
                    MainFrame.Navigate(typeof(ReceivePage));
                    break;
                case "Send":
                    MainFrame.Navigate(typeof(SendPage));
                    break;
                case "Settings":
                    MainFrame.Navigate(typeof(SettingsPage));
                    break;
            }
        }

        private async void Page_Loaded(object sender, RoutedEventArgs e)
        {
            if (!isInited)
            {
                isInited = true;
                ((NavigationViewItem)MainNavigationView.SettingsItem).Tag = "Settings";
                MainNavigationView.SelectedItem = ReceivePageItem;
                StartHttpServerAsync();
                LocalSendRuntime.IncomingUploadRequested += LocalSendRuntime_IncomingUploadRequested;
                LocalSendRuntime.IncomingUploadAutoAccepted += LocalSendRuntime_IncomingUploadAutoAccepted;
                SendManager.SendPrepared += SendManager_SendPrepared;
                NavigateHelper.NavigateToHistoryPageEvent += NavigateHelper_NavigateToHistoryPageEvent;
            }
            while (await StorageHelper.GetReceiveStoageFolderAsync() == null)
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

        async Task StartHttpServerAsync()
        {
            try
            {
                await LocalSendRuntime.StartAsync();
            }
            catch (Exception ex)
            {
                Debug.WriteLine("LocalSend server failed to start: " + ex.Message);
            }
        }
    }
}
