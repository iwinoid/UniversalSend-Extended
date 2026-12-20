using System;
using System.Linq;
using System.Threading.Tasks;
using UniversalSend.Models;
using UniversalSend.Models.Tasks;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;

namespace UniversalSend.Views
{
    public sealed partial class WebSharePage : Page
    {
        private bool _leaving;
        private bool _sharing;

        public WebSharePage()
        {
            InitializeComponent();
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            _ = StartSharingAsync();
        }

        protected override void OnNavigatedFrom(NavigationEventArgs e)
        {
            _leaving = true;
            if (_sharing)
            {
                _sharing = false;
                _ = StopSharingAsync();
            }
            base.OnNavigatedFrom(e);
        }

        private async Task StartSharingAsync()
        {
            StatusTextBlock.Text = LocalizeManager.GetLocalizedString("WebSharePage_Starting");
            try
            {
                var tasks = SendTaskManager.SendTasks.ToList();
                await LocalSendRuntime.StartWebShareAsync(tasks);
                _sharing = true;
                if (_leaving)
                {
                    _sharing = false;
                    await StopSharingAsync();
                    return;
                }
                var addresses = NetworkHelper.GetIPv4AddrList();
                AddressComboBox.ItemsSource = addresses;
                if (addresses.Count == 0)
                {
                    StatusTextBlock.Text = LocalizeManager.GetLocalizedString("WebSharePage_NoAddress");
                    return;
                }
                AddressComboBox.SelectedIndex = 0;
                StatusTextBlock.Text = LocalizeManager.GetLocalizedString("WebSharePage_Ready");
            }
            catch (Exception ex)
            {
                if (!_leaving)
                    StatusTextBlock.Text = string.Format(
                        LocalizeManager.GetLocalizedString("WebSharePage_StartFailed"), ex.Message);
            }
        }

        private void AddressComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var address = AddressComboBox.SelectedItem as string;
            var port = LocalSendRuntime.WebSharePort;
            if (string.IsNullOrEmpty(address) || port <= 0)
                return;
            var url = "http://" + address + ":" + port + "/";
            UrlTextBlock.Text = url;
            try
            {
                var bitmap = QrCodeRenderer.Render(url);
                QrCodeImage.Source = bitmap;
                QrCodeImage.Width = bitmap.PixelWidth;
                QrCodeImage.Height = bitmap.PixelHeight;
                QrCodeImage.Visibility = Visibility.Visible;
            }
            catch (Exception ex)
            {
                QrCodeImage.Source = null;
                QrCodeImage.Visibility = Visibility.Collapsed;
                RuntimeLog.Write("WebShare QR render failed: " + ex.GetType().Name + ": " + ex.Message);
            }
        }

        private async Task StopSharingAsync()
        {
            try
            {
                await LocalSendRuntime.StopWebShareAsync();
            }
            catch (Exception ex)
            {
                RuntimeLog.Write("Stopping web share failed: " + ex.GetType().Name + ": " + ex.Message);
            }
        }

        private void StopButton_Click(object sender, RoutedEventArgs e)
        {
            if (Frame.CanGoBack)
                Frame.GoBack();
        }
    }
}
