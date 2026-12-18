using System;
using System.IO;
using System.Threading.Tasks;
using UniversalSend.Controls.ItemControls;
using UniversalSend.Models;
using Windows.Storage;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace UniversalSend.Controls.ContentDialogControls
{
    public sealed partial class StorageItemPropertiesControl : UserControl
    {
        private readonly IStorageItem _storageItem;

        public ViewStorageItem ViewStorageItem { get; }

        public StorageItemPropertiesControl(IStorageItem storageItem)
        {
            InitializeComponent();
            _storageItem = storageItem;
            ViewStorageItem = new ViewStorageItem(storageItem);
        }

        private async void UserControl_Loaded(object sender, RoutedEventArgs e)
        {
            try
            {
                await UpdateViewAsync();
            }
            catch
            {
                // A file can disappear while its properties dialog is open; leave the dialog usable.
            }
        }

        private async Task UpdateViewAsync()
        {
            NameTextBlock.Text = _storageItem.Name;
            var properties = await _storageItem.GetBasicPropertiesAsync();
            var location = Path.GetDirectoryName(_storageItem.Path);
            PropertiesStackPanel.Children.Add(new StorageItemPropertyItemControl(
                "位置", string.IsNullOrEmpty(location) ? _storageItem.Path : location));
            PropertiesStackPanel.Children.Add(new StorageItemPropertyItemControl(
                "大小", StringHelper.GetByteUnit((long)properties.Size)));
            PropertiesStackPanel.Children.Add(new StorageItemPropertyItemControl(
                "创建时间", properties.ItemDate.ToString()));
            PropertiesStackPanel.Children.Add(new StorageItemPropertyItemControl(
                "修改时间", properties.DateModified.ToString()));
        }
    }
}
