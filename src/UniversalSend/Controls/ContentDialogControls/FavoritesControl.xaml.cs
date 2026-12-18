using System;
using System.Threading.Tasks;
using UniversalSend.Models;
using UniversalSend.Models.Data;
using UniversalSend.Models.Protocol;
using UniversalSend.Models.Tasks;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace UniversalSend.Controls.ContentDialogControls
{
    public sealed partial class FavoritesControl : UserControl
    {
        public FavoritesControl()
        {
            InitializeComponent();
            BindFavorites();
        }

        private void BindFavorites()
        {
            FavoritesListView.ItemsSource = null;
            FavoritesListView.ItemsSource = FavoriteManager.Favorites;
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            ProgramData.ContentDialogManager.HideContentDialog();
        }

        private async void AddButton_Click(object sender, RoutedEventArgs e)
        {
            await ProgramData.ContentDialogManager.ShowContentDialogAsync(new EditFavoriteItemControl());
            BindFavorites();
        }

        private async void FavoritesListView_ItemClick(object sender, ItemClickEventArgs e)
        {
            await ListViewItemClickAsync(e.ClickedItem as Favorite);
        }

        private async Task ListViewItemClickAsync(Favorite item)
        {
            if (item == null)
                return;
            if (SendTaskManager.SendTasks.Count == 0)
            {
                await MessageDialogManager.EmptySendTaskAsync();
                return;
            }
            var port = item.Port > 0 && item.Port <= 65535
                ? (int)item.Port
                : ProtocolConstants.DefaultPort;
            FindDeviceProgressBar.Visibility = Visibility.Visible;
            MessageTextBlock.Visibility = Visibility.Collapsed;
            Device device = null;
            try
            {
                device = await DeviceManager.FindDeviceByIPAsync(item.IPAddr, port, item.Fingerprint);
            }
            finally
            {
                FindDeviceProgressBar.Visibility = Visibility.Collapsed;
            }
            if (device != null && string.IsNullOrEmpty(item.Fingerprint) &&
                !string.IsNullOrEmpty(device.Fingerprint))
                FavoriteManager.RememberFingerprint(item, device.Fingerprint);
            if (device == null)
            {
                MessageTextBlock.Visibility = Visibility.Visible;
                MessageTextBlock.Text = string.Format(
                    LocalizeManager.GetLocalizedString("FavoritesControl_DeviceNotFound"), item.DeviceName, item.IPAddr);
            }
            else
            {
                SendManager.SendPreparedEvent(device);
                ProgramData.ContentDialogManager.HideContentDialog();
            }
        }

        private async void EditButton_Click(object sender, RoutedEventArgs e)
        {
            var favorite = ((Button)sender).DataContext as Favorite;
            await ProgramData.ContentDialogManager.ShowContentDialogAsync(new EditFavoriteItemControl(favorite));
            BindFavorites();
        }
    }
}
