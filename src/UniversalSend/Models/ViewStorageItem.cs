using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Windows.Storage;
using Windows.Storage.Streams;
using Windows.UI.Xaml.Media.Imaging;

namespace UniversalSend.Models
{
    public class ViewStorageItem : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

        private readonly IStorageItem _storageItem;
        private BitmapImage _itemIcon;

        protected void OnPropertyChanged([CallerMemberName] string propertyName = "")
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        public ViewStorageItem(IStorageItem item)
        {
            _storageItem = item;
            _ = GetIconAsync();
        }

        public string Name { get { return _storageItem == null ? null : _storageItem.Name; } }

        public IStorageItem Item { get { return _storageItem; } }

        public BitmapImage Icon
        {
            get { return _itemIcon; }
            private set
            {
                if (value != _itemIcon)
                {
                    _itemIcon = value;
                    OnPropertyChanged();
                }
            }
        }

        private async Task GetIconAsync()
        {
            try
            {
                IRandomAccessStream stream = null;
                var file = _storageItem as StorageFile;
                if (file != null)
                    stream = await file.GetThumbnailAsync(Windows.Storage.FileProperties.ThumbnailMode.SingleItem);
                else
                {
                    var folder = _storageItem as StorageFolder;
                    if (folder != null)
                        stream = await folder.GetThumbnailAsync(Windows.Storage.FileProperties.ThumbnailMode.SingleItem);
                }
                if (stream == null)
                    return;
                using (stream)
                {
                    var image = new BitmapImage { DecodePixelWidth = 100 };
                    await image.SetSourceAsync(stream);
                    Icon = image;
                }
            }
            catch
            {
                // Missing thumbnails leave the icon empty; they must not break folder browsing.
            }
        }
    }
}
