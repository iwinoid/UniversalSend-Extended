using System;
using System.Text;
using UniversalSend.Models;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media.Imaging;

namespace UniversalSend.Views
{
    public sealed partial class ReceivePage : Page
    {
        public ReceivePage()
        {
            InitializeComponent();
            RootGrid.Margin = UIManager.RootElementMargin;
        }

        private void SetIcon()
        {
            IconImage.Source = new BitmapImage(new Uri(
                App.Current.RequestedTheme == ApplicationTheme.Light
                    ? "ms-appx:///Assets/UniversalSendNew_Dark.png"
                    : "ms-appx:///Assets/UniversalSendNew.png"));
        }

        private void Page_Loaded(object sender, RoutedEventArgs e)
        {
            SetIcon();
            AliasTextBlock.Text = Settings.GetSettingContentAsString(Settings.Network_DeviceName);
            var hashtags = new StringBuilder();
            foreach (var ip in NetworkHelper.GetIPv4AddrList())
            {
                var dot = ip.LastIndexOf('.');
                if (dot >= 0 && dot + 1 < ip.Length)
                    hashtags.Append('#').Append(ip.Substring(dot + 1)).Append(' ');
            }
            HashtagTextBlock.Text = hashtags.ToString().TrimEnd();
        }

        private void HistoryButton_Click(object sender, RoutedEventArgs e)
        {
            NavigateHelper.NavigateToHistoryPage();
        }
    }
}
