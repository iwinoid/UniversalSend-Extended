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
        private bool _navigated;
        private Task<List<SendTask>> _shareTask;

        public MainPage()
        {
            InitializeComponent();
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            var shareOperation = e.Parameter as ShareOperation;
            if (shareOperation == null)
                return;

            _normalLaunch = false;
            _shareTask = ProcessShareActivatedAsync(shareOperation);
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

        private async void Page_Loaded(object sender, RoutedEventArgs e)
        {
            if (_navigated)
                return;
            _navigated = true;
            Init();
            if (_normalLaunch)
            {
                NavigateToRootPage();
                return;
            }
            List<SendTask> sendTasks = null;
            try
            {
                if (_shareTask != null)
                    sendTasks = await _shareTask;
            }
            catch { }
            if (sendTasks == null || sendTasks.Count == 0)
            {
                NavigateToRootPage();
                return;
            }
            SendTaskManager.SendTasks.Clear();
            SendTaskManager.SendTasks.AddRange(sendTasks);
            SendManager.SendCreatedEvent();
            Frame.Navigate(typeof(SendPage), "ShareActivated");
        }

        private static async Task<List<SendTask>> ProcessShareActivatedAsync(ShareOperation shareOperation)
        {
            var sendTasks = new List<SendTask>();
            ShareOperationSession.Begin(shareOperation);
            try
            {
                var data = shareOperation.Data;
                if (data.Contains(StandardDataFormats.StorageItems))
                {
                    var items = await data.GetStorageItemsAsync();
                    foreach (var item in items)
                    {
                        var file = item as StorageFile;
                        if (file != null)
                        {
                            sendTasks.Add(await SendTaskManager.CreateSendTask(file));
                            continue;
                        }
                        var folder = item as StorageFolder;
                        if (folder != null)
                        {
                            foreach (var child in await StorageHelper.GetFilesInFolder(folder))
                                sendTasks.Add(await SendTaskManager.CreateSendTask(child));
                        }
                    }
                }
                if (sendTasks.Count == 0 && data.Contains(StandardDataFormats.Text))
                {
                    var text = await data.GetTextAsync();
                    if (!string.IsNullOrWhiteSpace(text))
                        sendTasks.Add(SendTaskManager.CreateSendTask(text));
                }
                if (sendTasks.Count == 0 && data.Contains(StandardDataFormats.WebLink))
                {
                    var uri = await data.GetWebLinkAsync();
                    if (uri != null)
                        sendTasks.Add(SendTaskManager.CreateSendTask(uri.ToString()));
                }
                if (sendTasks.Count == 0 && data.Contains(StandardDataFormats.ApplicationLink))
                {
                    var uri = await data.GetApplicationLinkAsync();
                    if (uri != null)
                        sendTasks.Add(SendTaskManager.CreateSendTask(uri.ToString()));
                }
                if (sendTasks.Count == 0 && data.Contains(StandardDataFormats.Bitmap))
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
                if (sendTasks.Count == 0 && data.Contains(StandardDataFormats.Html))
                {
                    var html = await data.GetHtmlFormatAsync();
                    if (!string.IsNullOrWhiteSpace(html))
                        sendTasks.Add(SendTaskManager.CreateSendTask(html));
                }
                if (sendTasks.Count == 0 && data.Contains(StandardDataFormats.Rtf))
                {
                    var rtf = await data.GetRtfAsync();
                    if (!string.IsNullOrWhiteSpace(rtf))
                        sendTasks.Add(SendTaskManager.CreateSendTask(rtf));
                }
                if (sendTasks.Count == 0)
                    ShareOperationSession.Fail(LocalizeManager.GetLocalizedString("Share_NoContent"));
                else
                    ShareOperationSession.DataRetrieved();
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Share activation failed: " + ex.GetType().Name);
                ShareOperationSession.Fail(LocalizeManager.GetLocalizedString("Share_ReadError"));
                return new List<SendTask>();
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
