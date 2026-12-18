using System;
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
        private string _knownFingerprint;
        private bool _closed;

        public EditFavoriteItemControl(Favorite favorite)
        {
            InitializeComponent();
            Favorite = favorite;
            _knownFingerprint = favorite == null ? null : favorite.Fingerprint;
            TitleTextBlock.Text = LocalizeManager.GetLocalizedString("EditFavoriteItemControl_EditTitle");
            DeviceNameTextBox.Text = Favorite.DeviceName;
            IPAddrTextBox.Text = Favorite.IPAddr;
            PortTextBox.Text = Favorite.Port.ToString();
        }

        public EditFavoriteItemControl()
        {
            InitializeComponent();
            TitleTextBlock.Text = LocalizeManager.GetLocalizedString("EditFavoriteItemControl_AddTitle");
            DeleteButton.Visibility = Visibility.Collapsed;
            PortTextBox.Text = ProtocolConstants.DefaultPort.ToString();
        }

        public EditFavoriteItemControl(Device device)
        {
            InitializeComponent();
            TitleTextBlock.Text = LocalizeManager.GetLocalizedString("EditFavoriteItemControl_AddTitle");
            DeleteButton.Visibility = Visibility.Collapsed;
            _knownFingerprint = device == null ? null : device.Fingerprint;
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
            _closed = true;
            ProgramData.ContentDialogManager.HideContentDialog();
        }

        private async void SaveButton_Click(object sender, RoutedEventArgs e)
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

            var addressChanged = Favorite != null &&
                                 (!string.Equals(Favorite.IPAddr, ipAddress, StringComparison.OrdinalIgnoreCase) ||
                                  Favorite.Port != port);
            var fingerprint = _knownFingerprint ?? "";
            if (string.IsNullOrWhiteSpace(fingerprint) || addressChanged)
            {
                SaveButton.IsEnabled = false;
                try
                {
                    var resolved = await DeviceManager.FindDeviceByIPAsync(ipAddress, (int)port);
                    fingerprint = resolved == null || string.IsNullOrEmpty(resolved.Fingerprint)
                        ? ""
                        : resolved.Fingerprint;
                }
                catch
                {
                    fingerprint = "";
                }
                finally
                {
                    if (!_closed)
                        SaveButton.IsEnabled = true;
                }
                if (_closed)
                    return;
            }
            _closed = true;
            if (Favorite == null)
            {
                Favorite = new Favorite(deviceName, ipAddress, port, fingerprint);
                FavoriteManager.AddFavorite(Favorite);
            }
            else
            {
                FavoriteManager.UpdateFavorite(Favorite, deviceName, ipAddress, port, fingerprint);
            }
            ProgramData.ContentDialogManager.HideContentDialog();
        }

        private void DeleteButton_Click(object sender, RoutedEventArgs e)
        {
            _closed = true;
            FavoriteManager.RemoveFavorite(Favorite);
            ProgramData.ContentDialogManager.HideContentDialog();
        }
    }
}
