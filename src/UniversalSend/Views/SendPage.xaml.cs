using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using UniversalSend.Controls.ContentDialogControls;
using UniversalSend.Controls.SendPage;
using UniversalSend.Models;
using UniversalSend.Models.Data;
using UniversalSend.Models.Protocol;
using UniversalSend.Models.Tasks;
using Windows.Storage;
using Windows.UI;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Navigation;

namespace UniversalSend.Views
{
    public sealed partial class SendPage : Page
    {
        private const int AnnounceSettleDelayMs = 1000;

        private bool _inited;
        private bool _sendPreparedSubscribed;
        private bool _isSearching;
        private bool _navigatingToSend;
        private bool _navigatingToWebShare;

        public SendPage()
        {
            InitializeComponent();
            NavigationCacheMode = NavigationCacheMode.Required;
            RootGrid.Margin = UIManager.RootElementMargin;
            ProcessProgressBar.Margin = new Thickness(
                -UIManager.RootElementMargin.Left, -UIManager.RootElementMargin.Top,
                -UIManager.RootElementMargin.Right, 0);
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            DeviceManager.KnownDevicesChanged += DeviceManager_KnownDevicesChanged;
            SendManager.SendCreated += SendManager_SendCreated;
            if (ReferenceEquals(Frame, Window.Current.Content))
            {
                // This instance is the root frame's SendPage (share activation), not the copy
                // hosted inside RootPage's MainFrame, so it owns the send navigation itself.
                SendManager.SendPrepared += SendManager_SendPrepared;
                _sendPreparedSubscribed = true;
            }
        }

        protected override void OnNavigatedFrom(NavigationEventArgs e)
        {
            if (!_navigatingToSend && !_navigatingToWebShare && ShareOperationSession.IsActive)
                ShareOperationSession.Cancel();
            _navigatingToSend = false;
            _navigatingToWebShare = false;
            DeviceManager.KnownDevicesChanged -= DeviceManager_KnownDevicesChanged;
            SendManager.SendCreated -= SendManager_SendCreated;
            if (_sendPreparedSubscribed)
            {
                SendManager.SendPrepared -= SendManager_SendPrepared;
                _sendPreparedSubscribed = false;
            }
            base.OnNavigatedFrom(e);
        }

        private async void SendManager_SendCreated(object sender, EventArgs e)
        {
            await Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Normal, UpdateView);
        }

        private async void SendManager_SendPrepared(object sender, EventArgs e)
        {
            _navigatingToSend = true;
            await Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Normal, () =>
            {
                Frame.Navigate(typeof(FileSendingPage), sender);
            });
        }

        private async void DeviceManager_KnownDevicesChanged(object sender, EventArgs e)
        {
            await Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Normal, RefreshKnownDevices);
        }

        private void RefreshKnownDevices()
        {
            if (KnownDeviceListView == null)
                return;
            KnownDeviceListView.ItemsSource = null;
            KnownDeviceListView.ItemsSource = DeviceManager.GetKnownDevicesSnapshot();
        }

        private void Page_Loaded(object sender, RoutedEventArgs e)
        {
            if (!_inited)
            {
                _inited = true;
                InitButton();
                _ = RunSearchAsync(false);
            }
            RefreshKnownDevices();
            UpdateView();
        }

        private void InitButton()
        {
            var textButton = new SendItemButtonControl("\uEA37", LocalizeManager.GetLocalizedString("SendPage_PickerText"));
            textButton.RootButton.Click += TextButton_Click;
            var fileButton = new SendItemButtonControl("\uE7C3", LocalizeManager.GetLocalizedString("SendPage_PickerFile"));
            fileButton.RootButton.Click += FileButton_Click;
            var folderButton = new SendItemButtonControl("\uE8B7", LocalizeManager.GetLocalizedString("SendPage_PickerFolder"));
            folderButton.RootButton.Click += FolderButton_Click;
            SelectSendItemButtonsStackPanel.Children.Add(textButton);
            SelectSendItemButtonsStackPanel.Children.Add(fileButton);
            SelectSendItemButtonsStackPanel.Children.Add(folderButton);

            var addTextButton = new SendItemButtonControl("\uEA37", LocalizeManager.GetLocalizedString("SendPage_PickerText"));
            addTextButton.RootButton.Click += TextButton_Click;
            var addFileButton = new SendItemButtonControl("\uE7C3", LocalizeManager.GetLocalizedString("SendPage_PickerFile"));
            addFileButton.RootButton.Click += FileButton_Click;
            var addFolderButton = new SendItemButtonControl("\uE8B7", LocalizeManager.GetLocalizedString("SendPage_PickerFolder"));
            addFolderButton.RootButton.Click += FolderButton_Click;
            AddFlyoutVariableSizedWrapGrid.Children.Add(addTextButton);
            AddFlyoutVariableSizedWrapGrid.Children.Add(addFileButton);
            AddFlyoutVariableSizedWrapGrid.Children.Add(addFolderButton);
        }

        private void AddItemsToSendQueue(IEnumerable<SendTask> tasks)
        {
            var added = false;
            foreach (var task in tasks)
            {
                if (task == null)
                    continue;
                SendTaskManager.SendTasks.Add(task);
                added = true;
            }
            if (added)
                UpdateView();
        }

        private void UpdateView()
        {
            if (SendTaskManager.SendTasks.Count != 0)
            {
                SelectSendItemButtons.Visibility = Visibility.Collapsed;
                SendQueueStackPanel.Visibility = Visibility.Visible;
                long totalSize = 0;
                SendQueueItemsStackpanel.Children.Clear();
                foreach (var item in SendTaskManager.SendTasks)
                {
                    SendQueueItemsStackpanel.Children.Add(new Border
                    {
                        Background = new SolidColorBrush(Colors.DarkGray),
                        Height = 45,
                        Width = 45,
                        Margin = new Thickness(2),
                    });
                    totalSize += item.File.Size;
                }
                FileCountTextBlock.Text = LocalizeManager.GetLocalizedString("SendPage_FileCount") +
                                          SendTaskManager.SendTasks.Count;
                FileSizeTextBlock.Text = LocalizeManager.GetLocalizedString("SendPage_FileSize") +
                                         StringHelper.GetByteUnit(totalSize);
            }
            else
            {
                SelectSendItemButtons.Visibility = Visibility.Visible;
                SendQueueStackPanel.Visibility = Visibility.Collapsed;
                SendQueueItemsStackpanel.Children.Clear();
            }
        }

        private async void FileButton_Click(object sender, RoutedEventArgs e)
        {
            await OpenFileAsync();
        }

        private async Task OpenFileAsync()
        {
            ProcessProgressBar.Visibility = Visibility.Visible;
            SelectSendItemButtons.IsEnabled = false;
            try
            {
                var picker = new Windows.Storage.Pickers.FileOpenPicker
                {
                    ViewMode = Windows.Storage.Pickers.PickerViewMode.Thumbnail,
                    SuggestedStartLocation = Windows.Storage.Pickers.PickerLocationId.Desktop,
                };
                picker.FileTypeFilter.Add("*");
                var picked = await picker.PickMultipleFilesAsync();
                if (picked == null)
                    return;
                var tasks = new List<SendTask>();
                foreach (var file in picked)
                {
                    if (file != null)
                        tasks.Add(await SendTaskManager.CreateSendTask(file));
                }
                AddItemsToSendQueue(tasks);
            }
            finally
            {
                SelectSendItemButtons.IsEnabled = true;
                ProcessProgressBar.Visibility = Visibility.Collapsed;
            }
        }

        public async void TextButton_Click(object sender, RoutedEventArgs e)
        {
            await TypeTextAsync();
        }

        private async Task TypeTextAsync()
        {
            var control = new CreateTextSendTaskControl();
            control.CancelButton.Click += (sender, e) => ProgramData.ContentDialogManager.HideContentDialog();
            control.ConfirmButton.Click += (sender, e) =>
            {
                if (!string.IsNullOrEmpty(control.MainTextBox.Text))
                    AddItemsToSendQueue(new[] { SendTaskManager.CreateSendTask(control.MainTextBox.Text) });
                ProgramData.ContentDialogManager.HideContentDialog();
            };
            await ProgramData.ContentDialogManager.ShowContentDialogAsync(control);
        }

        private async void FolderButton_Click(object sender, RoutedEventArgs e)
        {
            await OpenFolderAsync();
        }

        private async Task OpenFolderAsync()
        {
            ProcessProgressBar.Visibility = Visibility.Visible;
            SelectSendItemButtons.IsEnabled = false;
            try
            {
                var picker = new Windows.Storage.Pickers.FolderPicker
                {
                    ViewMode = Windows.Storage.Pickers.PickerViewMode.Thumbnail,
                    SuggestedStartLocation = Windows.Storage.Pickers.PickerLocationId.Desktop,
                };
                picker.FileTypeFilter.Add("*");
                var folder = await picker.PickSingleFolderAsync();
                if (folder == null)
                    return;
                var files = await StorageHelper.GetFilesInFolder(folder);
                var tasks = new List<SendTask>();
                foreach (var file in files)
                    tasks.Add(await SendTaskManager.CreateSendTask(file));
                AddItemsToSendQueue(tasks);
            }
            finally
            {
                SelectSendItemButtons.IsEnabled = true;
                ProcessProgressBar.Visibility = Visibility.Collapsed;
            }
        }

        private async void KnownDeviceListView_ItemClick(object sender, ItemClickEventArgs e)
        {
            if (SendTaskManager.SendTasks.Count == 0)
            {
                await MessageDialogManager.EmptySendTaskAsync();
                return;
            }
            var device = e.ClickedItem as Device;
            if (device != null)
                SendManager.SendPreparedEvent(device);
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            if (ShareOperationSession.IsActive)
                ShareOperationSession.Cancel();
            SendTaskManager.SendTasks.Clear();
            UpdateView();
        }

        private async void ShareViaLinkButton_Click(object sender, RoutedEventArgs e)
        {
            if (SendTaskManager.SendTasks.Count == 0)
            {
                await MessageDialogManager.EmptySendTaskAsync();
                return;
            }
            _navigatingToWebShare = true;
            Frame.Navigate(typeof(WebSharePage));
        }

        private async void ManualSendButton_Click(object sender, RoutedEventArgs e)
        {
            if (SendTaskManager.SendTasks.Count == 0)
            {
                await MessageDialogManager.EmptySendTaskAsync();
                return;
            }
            await ManualSendAsync();
        }

        private async Task ManualSendAsync()
        {
            var control = new ManualSendControl();
            control.ConfirmButton.Click += async (sender, e) =>
            {
                await ConfirmManualSendAsync(control);
            };
            control.CancelButton.Click += (sender, e) => ProgramData.ContentDialogManager.HideContentDialog();
            await ProgramData.ContentDialogManager.ShowContentDialogAsync(control);
        }

        private async Task ConfirmManualSendAsync(ManualSendControl control)
        {
            control.ConfirmButton.IsEnabled = false;
            control.ErrorMessageTextBlock.Text = "";
            control.LoadingProgressBar.Visibility = Visibility.Visible;
            try
            {
                Device device;
                if (control.Mode == 1)
                {
                    var ip = (control.IPAddressTextBox.Text ?? "").Trim();
                    if (!StringHelper.IsIpaddr(ip))
                    {
                        control.ErrorMessageTextBlock.Text =
                            LocalizeManager.GetLocalizedString("SendPage_ManualSendInvalidIp");
                        return;
                    }
                    device = await DeviceManager.FindDeviceByIPAsync(ip);
                    if (device == null)
                    {
                        control.ErrorMessageTextBlock.Text = string.Format(
                            LocalizeManager.GetLocalizedString("SendPage_ManualSendDeviceNotFound"),
                            ip, ProtocolConstants.DefaultPort);
                        return;
                    }
                }
                else
                {
                    var tag = (control.HashTagTextBox.Text ?? "").Trim();
                    int lastOctet;
                    if (!int.TryParse(tag, out lastOctet) || lastOctet < 1 || lastOctet > 254)
                    {
                        control.ErrorMessageTextBlock.Text =
                            LocalizeManager.GetLocalizedString("SendPage_ManualSendInvalidTag");
                        return;
                    }
                    control.ErrorMessageTextBlock.Text =
                        LocalizeManager.GetLocalizedString("SendPage_ManualSendSearchingForTag");
                    device = await DeviceManager.FindDeviceByHashTagAsync(tag);
                    if (device == null)
                    {
                        control.ErrorMessageTextBlock.Text = string.Format(
                            LocalizeManager.GetLocalizedString("SendPage_ManualSendTagNotFound"), tag);
                        return;
                    }
                }
                SendManager.SendPreparedEvent(device);
                ProgramData.ContentDialogManager.HideContentDialog();
            }
            catch (Exception ex)
            {
                control.ErrorMessageTextBlock.Text = string.Format(
                    LocalizeManager.GetLocalizedString("SendPage_ManualSendLookupFailed"), ex.Message);
            }
            finally
            {
                control.LoadingProgressBar.Visibility = Visibility.Collapsed;
                control.ConfirmButton.IsEnabled = true;
            }
        }

        private async void SearchDevicesButton_Click(object sender, RoutedEventArgs e)
        {
            await RunSearchAsync(true);
        }

        private async Task RunSearchAsync(bool includeSubnetScan)
        {
            if (_isSearching)
                return;
            _isSearching = true;
            SearchDevicesButtonIcon.Visibility = Visibility.Collapsed;
            SearchDevicesButtonProgressRing.Visibility = Visibility.Visible;
            try
            {
                DeviceManager.ClearKnownDevices();
                await LocalSendRuntime.AnnounceAsync();
                var favoritesTask = ProbeFavoritesAsync();
                await Task.Delay(AnnounceSettleDelayMs);
                if (includeSubnetScan && DeviceManager.GetKnownDevicesSnapshot().Count == 0)
                    await DeviceManager.SearchKnownDevicesAsync();
                await favoritesTask;
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Device search failed: " + ex.Message);
            }
            finally
            {
                RefreshKnownDevices();
                SearchDevicesButtonIcon.Visibility = Visibility.Visible;
                SearchDevicesButtonProgressRing.Visibility = Visibility.Collapsed;
                _isSearching = false;
            }
        }

        private async Task ProbeFavoritesAsync()
        {
            var favorites = FavoriteManager.GetSnapshot()
                .Where(favorite => favorite != null && !string.IsNullOrWhiteSpace(favorite.IPAddr))
                .ToList();
            await Task.WhenAll(favorites.Select(async favorite =>
            {
                var port = favorite.Port > 0 && favorite.Port <= 65535
                    ? (int)favorite.Port
                    : ProtocolConstants.DefaultPort;
                var device = await DeviceManager.FindDeviceByIPAsync(favorite.IPAddr, port, favorite.Fingerprint);
                if (device == null)
                    return;
                if (string.IsNullOrEmpty(favorite.Fingerprint) && !string.IsNullOrEmpty(device.Fingerprint))
                    FavoriteManager.RememberFingerprint(favorite, device.Fingerprint);
                DeviceManager.AddKnownDevices(device);
            }));
        }

        private async void FavoriteButton_Click(object sender, RoutedEventArgs e)
        {
            await ProgramData.ContentDialogManager.ShowContentDialogAsync(new FavoritesControl());
        }

        private async void KnownDeviceItemFavoriteButton_Click(object sender, RoutedEventArgs e)
        {
            var button = sender as Button;
            var device = button == null ? null : button.DataContext as Device;
            if (device == null)
                return;
            await ProgramData.ContentDialogManager.ShowContentDialogAsync(new EditFavoriteItemControl(device));
        }

        private void KnownDeviceItemVerifyButton_Click(object sender, RoutedEventArgs e)
        {
            var button = sender as Button;
            var device = button == null ? null : button.DataContext as Device;
            if (device == null || !device.CanVerify)
                return;
            Frame.Navigate(typeof(VerifyPage), new VerifyPageParameters
            {
                PeerAlias = device.Alias,
                PeerFingerprint = device.Fingerprint,
                PeerProtocol = device.HttpProtocol,
            });
        }
    }
}
