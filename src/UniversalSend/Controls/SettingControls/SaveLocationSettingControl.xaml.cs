using System;
using System.Threading.Tasks;
using UniversalSend.Models;
using Windows.Storage;
using Windows.Storage.AccessCache;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace UniversalSend.Controls.SettingControls
{
    public sealed partial class SaveLocationSettingControl : UserControl
    {
        public SaveLocationSettingControl()
        {
            InitializeComponent();
        }

        private async void UserControl_Loaded(object sender, RoutedEventArgs e)
        {
            await RefreshAsync();
        }

        private async Task RefreshAsync()
        {
            var folder = await StorageHelper.GetReceiveStorageFolderAsync();
            PathTextBlock.Text = folder != null ? "路径：" + folder.Path : "请重新选择文件夹！";
        }

        private async void MainButton_Click(object sender, RoutedEventArgs e)
        {
            await SelectFolderAsync();
        }

        private async Task SelectFolderAsync()
        {
            var picker = new Windows.Storage.Pickers.FolderPicker();
            picker.ViewMode = Windows.Storage.Pickers.PickerViewMode.Thumbnail;
            picker.SuggestedStartLocation = Windows.Storage.Pickers.PickerLocationId.Desktop;
            picker.FileTypeFilter.Add("*");

            var folder = await picker.PickSingleFolderAsync();
            if (folder == null)
                return;
            var folderToken = StorageApplicationPermissions.FutureAccessList.Add(folder);
            Settings.SetSetting(Settings.Receive_SaveToFolder, folderToken);
            PathTextBlock.Text = "路径：" + folder.Path;
        }
    }
}
