using System;
using UniversalSend.Models;
using UniversalSend.Models.Protocol;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;

namespace UniversalSend.Views
{
    public sealed class VerifyPageParameters
    {
        public string PeerAlias { get; set; } = "";
        public string PeerFingerprint { get; set; } = "";
        public string PeerProtocol { get; set; } = "";
    }

    public sealed partial class VerifyPage : Page
    {
        public VerifyPage()
        {
            InitializeComponent();
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            LocalSendRuntime.RefreshLocalDevice();
            var parameters = e.Parameter as VerifyPageParameters;
            var local = ProgramData.LocalDevice == null ? "" : ProgramData.LocalDevice.Fingerprint;
            var localProtocol = ProgramData.LocalDevice == null ? "" : ProgramData.LocalDevice.HttpProtocol;
            var isHttps = parameters != null &&
                          string.Equals(localProtocol, "https", StringComparison.OrdinalIgnoreCase) &&
                          string.Equals(parameters.PeerProtocol, "https", StringComparison.OrdinalIgnoreCase);
            var combined = isHttps
                ? VerificationFingerprint.Combine(local, parameters.PeerFingerprint)
                : "";
            var available = combined.Length > 0;
            FingerprintTextBlock.Text = combined;
            FingerprintLabelTextBlock.Visibility = available ? Visibility.Visible : Visibility.Collapsed;
            FingerprintTextBlock.Visibility = available ? Visibility.Visible : Visibility.Collapsed;
            QuestionTextBlock.Visibility = available ? Visibility.Visible : Visibility.Collapsed;
            UnavailableTextBlock.Visibility = available ? Visibility.Collapsed : Visibility.Visible;
        }

        private void BackButton_Click(object sender, RoutedEventArgs e)
        {
            if (Frame.CanGoBack)
                Frame.GoBack();
        }
    }
}
