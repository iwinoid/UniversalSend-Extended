using System;
using UniversalSend.Models;
using UniversalSend.Models.Data;
using Windows.ApplicationModel.DataTransfer;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;

namespace UniversalSend.Views
{
    public sealed partial class ReceivedTextPage : Page
    {
        public ReceivedTextPage()
        {
            InitializeComponent();
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            var history = e.Parameter as History;
            if (history != null)
            {
                SenderNameTextBlock.Text = history.Device != null && !string.IsNullOrEmpty(history.Device.Alias)
                    ? history.Device.Alias
                    : LocalizeManager.GetLocalizedString("Common_UnknownDevice");
                ContentTextBox.Text = history.File == null ? "" : history.File.Text ?? "";
                return;
            }
            var file = e.Parameter as UniversalSendFile;
            SenderNameTextBlock.Text = LocalizeManager.GetLocalizedString("Common_UnknownDevice");
            ContentTextBox.Text = file == null ? "" : file.Text ?? "";
        }

        private void CopyButton_Click(object sender, RoutedEventArgs e)
        {
            var dataPackage = new DataPackage();
            dataPackage.SetText(ContentTextBox.Text ?? "");
            Clipboard.SetContent(dataPackage);
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            Frame.GoBack();
        }
    }
}
