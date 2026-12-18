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
                LocalizeManager.GetLocalizedString("StorageItemPropertiesControl_Location"),
                string.IsNullOrEmpty(location) ? _storageItem.Path : location));
            PropertiesStackPanel.Children.Add(new StorageItemPropertyItemControl(
                LocalizeManager.GetLocalizedString("StorageItemPropertiesControl_Size"),
                StringHelper.GetByteUnit((long)properties.Size)));
            PropertiesStackPanel.Children.Add(new StorageItemPropertyItemControl(
                LocalizeManager.GetLocalizedString("StorageItemPropertiesControl_CreatedAt"),
                properties.ItemDate.ToString()));
            PropertiesStackPanel.Children.Add(new StorageItemPropertyItemControl(
                LocalizeManager.GetLocalizedString("StorageItemPropertiesControl_ModifiedAt"),
                properties.DateModified.ToString()));
        }
    }
}
