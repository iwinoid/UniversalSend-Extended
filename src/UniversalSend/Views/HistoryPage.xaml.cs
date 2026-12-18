using System;
using System.IO;
using System.Threading.Tasks;
using UniversalSend.Models;
using Windows.Storage;
using Windows.Storage.AccessCache;
using Windows.System;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Navigation;

namespace UniversalSend.Views
{
    public sealed partial class HistoryPage : Page
    {
        private bool UseInternalExplorer { get; set; }

        public HistoryPage()
        {
            InitializeComponent();
            UseInternalExplorer = Convert.ToBoolean(
                Settings.GetSettingContentAsString(Settings.Lab_UseInternalExplorer) ?? "False");
        }

        protected override async void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            await InitAsync();
        }

        private async Task InitAsync()
        {
            try
            {
                var storageFolder = await StorageHelper.GetReceiveStorageFolderAsync();
                if (storageFolder == null)
                    LaunchFolderButton.IsEnabled = false;
            }
            catch
            {
                LaunchFolderButton.IsEnabled = false;
            }
            UpdateUI();
        }

        private void UpdateUI()
        {
            var list = HistoryManager.GetHistoriesSnapshot();
            list.Reverse();
            MainListView.ItemsSource = list;
        }

        private async void LaunchFolderButton_Click(object sender, RoutedEventArgs e)
        {
            if (UseInternalExplorer)
            {
                Frame.Navigate(typeof(ExplorerPage));
                return;
            }
            var folder = await StorageHelper.GetReceiveStorageFolderAsync();
            if (folder == null)
            {
                await MessageDialogManager.FileIsNotExistAsync();
                return;
            }
            await Launcher.LaunchFolderAsync(folder, new FolderLauncherOptions());
        }

        private void ClearHistoryButton_Click(object sender, RoutedEventArgs e)
        {
            HistoryManager.Clear();
            UpdateUI();
        }

        private async void MainListView_ItemClick(object sender, ItemClickEventArgs e)
        {
            var history = e.ClickedItem as History;
            if (history == null)
                return;
            if (string.IsNullOrEmpty(history.FutureAccessListToken))
                Frame.Navigate(typeof(ReceivedTextPage), history);
            else
                await LaunchFileAsync(history);
        }

        private async Task LaunchFileAsync(History history)
        {
            if (history == null || string.IsNullOrEmpty(history.FutureAccessListToken) ||
                !StorageApplicationPermissions.FutureAccessList.ContainsItem(history.FutureAccessListToken))
            {
                await MessageDialogManager.FileIsNotExistAsync();
                return;
            }
            try
            {
                var storageFile = await StorageApplicationPermissions.FutureAccessList.GetFileAsync(history.FutureAccessListToken);
                await Launcher.LaunchFileAsync(storageFile);
            }
            catch
            {
                await MessageDialogManager.FileIsNotExistAsync();
            }
        }

        private History RightTabedHistoryItem { get; set; }

        private void MainListView_RightTapped(object sender, RightTappedRoutedEventArgs e)
        {
            SetContextTarget(e.OriginalSource as FrameworkElement);
        }

        private void MainListView_ContextRequested(UIElement sender, ContextRequestedEventArgs args)
        {
            SetContextTarget(args.OriginalSource as FrameworkElement);
            if (RightTabedHistoryItem == null)
            {
                args.Handled = true;
                return;
            }
        }

        private void SetContextTarget(FrameworkElement element)
        {
            RightTabedHistoryItem = element == null ? null : element.DataContext as History;
            if (RightTabedHistoryItem == null)
                return;
            var hasFile = !string.IsNullOrEmpty(RightTabedHistoryItem.FutureAccessListToken);
            MenuFlyout_OpenFile.Visibility = hasFile ? Visibility.Visible : Visibility.Collapsed;
            MenuFlyout_OpenFilePath.Visibility = hasFile ? Visibility.Visible : Visibility.Collapsed;
            if (MenuFlyout_OpenFilePath != null)
                MenuFlyout_OpenFilePath.IsEnabled = !UseInternalExplorer;
        }

        private void MenuFlyout_Delete_Click(object sender, RoutedEventArgs e)
        {
            if (RightTabedHistoryItem == null)
                return;
            HistoryManager.Remove(RightTabedHistoryItem);
            UpdateUI();
        }

        private async void MenuFlyout_OpenFilePath_Click(object sender, RoutedEventArgs e)
        {
            var history = RightTabedHistoryItem;
            if (history == null || string.IsNullOrEmpty(history.FutureAccessListToken) ||
                !StorageApplicationPermissions.FutureAccessList.ContainsItem(history.FutureAccessListToken))
                return;
            try
            {
                var file = await StorageApplicationPermissions.FutureAccessList.GetFileAsync(history.FutureAccessListToken);
                var folderPath = Path.GetDirectoryName(file.Path);
                if (string.IsNullOrEmpty(folderPath))
                {
                    await MessageDialogManager.FileIsNotExistAsync();
                    return;
                }
                await Launcher.LaunchFolderPathAsync(folderPath);
            }
            catch
            {
                await MessageDialogManager.FileIsNotExistAsync();
            }
        }

        private async void MenuFlyout_OpenFile_Click(object sender, RoutedEventArgs e)
        {
            await LaunchFileAsync(RightTabedHistoryItem);
        }

        private void Page_Loaded(object sender, RoutedEventArgs e)
        {
            if (UseInternalExplorer && MenuFlyout_OpenFilePath != null)
                MenuFlyout_OpenFilePath.IsEnabled = false;
        }
    }
}
