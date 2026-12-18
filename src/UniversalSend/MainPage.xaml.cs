using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UniversalSend.Models;
using UniversalSend.Models.Tasks;
using UniversalSend.Views;
using Windows.ApplicationModel.DataTransfer;
using Windows.ApplicationModel.DataTransfer.ShareTarget;
using Windows.Storage;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;

namespace UniversalSend
{
    public sealed partial class MainPage : Page
    {
        private bool _normalLaunch = true;

        public MainPage()
        {
            InitializeComponent();
        }

        protected override async void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            var shareOperation = e.Parameter as ShareOperation;
            if (shareOperation == null)
                return;

            _normalLaunch = false;
            var sendTasks = await ProcessShareActivatedAsync(shareOperation);
            if (sendTasks.Count == 0)
                return;
            SendTaskManager.SendTasks.AddRange(sendTasks);
            SendManager.SendCreatedEvent();
        }

        private void Init()
        {
            Settings.InitUserSettings();
            HistoryManager.InitHistoriesList();
            FavoriteManager.InitFavoritesData();
            UIManager.InitRootElementMargin();
            LocalSendRuntime.RefreshLocalDevice();
        }

        private void NavigateToRootPage()
        {
            var version = ulong.Parse(Windows.System.Profile.AnalyticsInfo.VersionInfo.DeviceFamilyVersion);
            var build = (version & 0x00000000FFFF0000L) >> 16;
            if (build >= 16299)
                Frame.Navigate(typeof(RootPage));
            else
                Frame.Navigate(typeof(RootPage15063));
        }

        private void Page_Loaded(object sender, RoutedEventArgs e)
        {
            Init();
            if (_normalLaunch)
                NavigateToRootPage();
            else
                Frame.Navigate(typeof(SendPage), "ShareActivated");
        }

        private static async Task<List<SendTask>> ProcessShareActivatedAsync(ShareOperation shareOperation)
        {
            var sendTasks = new List<SendTask>();
            try
            {
                var data = shareOperation.Data;
                if (data.Contains(StandardDataFormats.Text))
                {
                    sendTasks.Add(SendTaskManager.CreateSendTask(await data.GetTextAsync()));
                }
                else if (data.Contains(StandardDataFormats.ApplicationLink))
                {
                    var uri = await data.GetApplicationLinkAsync();
                    sendTasks.Add(SendTaskManager.CreateSendTask(uri.ToString()));
                }
                else if (data.Contains(StandardDataFormats.Bitmap))
                {
                    var bitmapReference = await data.GetBitmapAsync();
                    using (var bitmapStream = await bitmapReference.OpenReadAsync())
                    using (var source = bitmapStream.AsStreamForRead())
                    using (var buffer = new MemoryStream())
                    {
                        await source.CopyToAsync(buffer);
                        var fileName = Guid.NewGuid().ToString("N") +
                                       GetImageExtension(bitmapStream.ContentType);
                        var storageFile = await StorageHelper.CreateTempFile(fileName);
                        await StorageHelper.WriteBytesToFileAsync(storageFile, buffer.ToArray());
                        sendTasks.Add(await SendTaskManager.CreateSendTask(storageFile));
                    }
                }
                else if (data.Contains(StandardDataFormats.Html))
                {
                    sendTasks.Add(SendTaskManager.CreateSendTask(await data.GetHtmlFormatAsync()));
                }
                else if (data.Contains(StandardDataFormats.Rtf))
                {
                    sendTasks.Add(SendTaskManager.CreateSendTask(await data.GetRtfAsync()));
                }
                else if (data.Contains(StandardDataFormats.StorageItems))
                {
                    var items = await data.GetStorageItemsAsync();
                    foreach (var file in items.OfType<StorageFile>())
                        sendTasks.Add(await SendTaskManager.CreateSendTask(file));
                }
                else if (data.Contains(StandardDataFormats.WebLink))
                {
                    var uri = await data.GetWebLinkAsync();
                    sendTasks.Add(SendTaskManager.CreateSendTask(uri.ToString()));
                }
                shareOperation.ReportCompleted();
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Share activation failed: " + ex);
                try { shareOperation.ReportError("无法读取分享内容"); } catch { }
            }
            return sendTasks;
        }

        private static string GetImageExtension(string contentType)
        {
            var mediaType = (contentType ?? "").Split(';')[0].Trim().ToLowerInvariant();
            switch (mediaType)
            {
                case "image/png": return ".png";
                case "image/jpeg": return ".jpg";
                case "image/gif": return ".gif";
                case "image/bmp": return ".bmp";
                case "image/webp": return ".webp";
                default: return ".img";
            }
        }
    }
}
