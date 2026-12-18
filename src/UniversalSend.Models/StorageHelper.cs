using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Windows.Storage;
using Windows.Storage.AccessCache;

namespace UniversalSend.Models
{
    public static class StorageHelper
    {
        public static async Task<List<StorageFile>> GetFilesInFolder(StorageFolder folder)
        {
            var files = new List<StorageFile>();
            if (folder == null)
                return files;
            var items = await folder.GetItemsAsync();
            foreach (var item in items)
            {
                var file = item as StorageFile;
                if (file != null)
                    files.Add(file);
                else
                {
                    var childFolder = item as StorageFolder;
                    if (childFolder != null)
                        files.AddRange(await GetFilesInFolder(childFolder));
                }
            }
            return files;
        }

        public static async Task<StorageFile> CreateTempFile(string fileName)
        {
            return await ApplicationData.Current.TemporaryFolder.CreateFileAsync(
                fileName, CreationCollisionOption.GenerateUniqueName);
        }

        public static async Task WriteBytesToFileAsync(StorageFile file, byte[] data)
        {
            if (file != null && data != null)
                await FileIO.WriteBytesAsync(file, data);
        }

        public static async Task<StorageFolder> GetReceiveStorageFolderAsync()
        {
            if (SystemHelper.GetDeviceFormFactorType() == SystemHelper.DeviceFormFactorType.Xbox)
                return ApplicationData.Current.LocalFolder;

            var folderToken = Settings.GetSettingContentAsString(Settings.Receive_SaveToFolder);
            if (String.IsNullOrEmpty(folderToken) ||
                !StorageApplicationPermissions.FutureAccessList.ContainsItem(folderToken))
                return null;
            try
            {
                return await StorageApplicationPermissions.FutureAccessList.GetFolderAsync(folderToken);
            }
            catch
            {
                return null;
            }
        }
    }
}
