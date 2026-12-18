using UniversalSend.Models;
using UniversalSend.Models.Data;
using UniversalSend.Models.Protocol;
using Windows.UI;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;

namespace UniversalSend.Controls.ContentDialogControls
{
    public sealed partial class EditFavoriteItemControl : UserControl
    {
        public Favorite Favorite { get; set; }

        public EditFavoriteItemControl(Favorite favorite)
        {
            InitializeComponent();
            Favorite = favorite;
            TitleTextBlock.Text = "编辑";
            DeviceNameTextBox.Text = Favorite.DeviceName;
            IPAddrTextBox.Text = Favorite.IPAddr;
            PortTextBox.Text = Favorite.Port.ToString();
        }

        public EditFavoriteItemControl()
        {
            InitializeComponent();
            TitleTextBlock.Text = "添加到收藏夹";
            DeleteButton.Visibility = Visibility.Collapsed;
            PortTextBox.Text = ProtocolConstants.DefaultPort.ToString();
        }

        public EditFavoriteItemControl(Device device)
        {
            InitializeComponent();
            TitleTextBlock.Text = "添加到收藏夹";
            DeleteButton.Visibility = Visibility.Collapsed;
            if (device != null)
            {
                DeviceNameTextBox.Text = device.Alias;
                IPAddrTextBox.Text = device.IP;
                PortTextBox.Text = (device.Port > 0 ? device.Port : ProtocolConstants.DefaultPort).ToString();
            }
            else
            {
                PortTextBox.Text = ProtocolConstants.DefaultPort.ToString();
            }
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            ProgramData.ContentDialogManager.HideContentDialog();
        }

        private void SaveButton_Click(object sender, RoutedEventArgs e)
        {
            var deviceName = (DeviceNameTextBox.Text ?? "").Trim();
            if (deviceName.Length == 0)
            {
                DeviceNameTextBox.BorderBrush = new SolidColorBrush(Colors.Red);
                return;
            }
            var ipAddress = (IPAddrTextBox.Text ?? "").Trim();
            if (!StringHelper.IsIpaddr(ipAddress))
            {
                IPAddrTextBox.BorderBrush = new SolidColorBrush(Colors.Red);
                return;
            }
            long port = ProtocolConstants.DefaultPort;
            if (!string.IsNullOrWhiteSpace(PortTextBox.Text))
            {
                int parsedPort;
                if (!int.TryParse(PortTextBox.Text.Trim(), out parsedPort) || parsedPort < 1 || parsedPort > 65535)
                {
                    PortTextBox.BorderBrush = new SolidColorBrush(Colors.Red);
                    return;
                }
                port = parsedPort;
            }

            if (Favorite == null)
            {
                Favorite = new Favorite(deviceName, ipAddress, port);
                FavoriteManager.AddFavorite(Favorite);
            }
            else
            {
                FavoriteManager.UpdateFavorite(Favorite, deviceName, ipAddress, port);
            }
            ProgramData.ContentDialogManager.HideContentDialog();
        }

        private void DeleteButton_Click(object sender, RoutedEventArgs e)
        {
            FavoriteManager.RemoveFavorite(Favorite);
            ProgramData.ContentDialogManager.HideContentDialog();
        }
    }
}
