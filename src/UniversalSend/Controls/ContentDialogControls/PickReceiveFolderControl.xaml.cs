using System;
using System.Threading.Tasks;
using UniversalSend.Models;
using Windows.Storage;
using Windows.Storage.AccessCache;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace UniversalSend.Controls.ContentDialogControls
{
    public sealed partial class PickReceiveFolderControl : UserControl
    {
        public PickReceiveFolderControl()
        {
            InitializeComponent();
        }

        private async void OpenPickerButton_Click(object sender, RoutedEventArgs e)
        {
            await PickFolderAsync();
        }

        private async Task PickFolderAsync()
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
            var folderToken = StorageApplicationPermissions.FutureAccessList.Add(folder);
            Settings.SetSetting(Settings.Receive_SaveToFolder, folderToken);
            ProgramData.ContentDialogManager.HideContentDialog();
        }
    }
}
