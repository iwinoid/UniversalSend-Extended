using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UniversalSend.Controls.ContentDialogControls;
using UniversalSend.Models;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;
using Windows.Storage.Pickers.Provider;
using Windows.System;
using Windows.UI;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Navigation;

namespace UniversalSend.Views
{
    public sealed partial class ExplorerPage : Page
    {
        private enum ViewMode
        {
            List,
            Grid,
        }

        private readonly ContentDialogManager _contentDialogManager = new ContentDialogManager();
        private readonly List<StorageFolder> _folderStack = new List<StorageFolder>();
        private readonly List<ViewStorageItem> _viewItems = new List<ViewStorageItem>();
        private HashSet<string> _allowedFileTypes;
        private FileOpenPickerUI _fileOpenPickerUI;
        private FileSavePickerUI _fileSavePickerUI;
        private IStorageItem _rightTabedItem;
        private IStorageItem _clipboardItem;
        private bool _cutMode;
        private ViewMode _currentViewMode = ViewMode.Grid;

        public ExplorerPage()
        {
            InitializeComponent();
            var savedMode = Settings.GetSettingContentAsString(Settings.ExplorerPage_ViewMode);
            _currentViewMode = string.Equals(savedMode, "List", StringComparison.OrdinalIgnoreCase)
                ? ViewMode.List
                : ViewMode.Grid;
            ApplyViewMode();
        }

        protected override async void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            var openPicker = e.Parameter as FileOpenPickerUI;
            if (openPicker != null)
            {
                _fileOpenPickerUI = openPicker;
                _allowedFileTypes = new HashSet<string>(openPicker.AllowedFileTypes, StringComparer.OrdinalIgnoreCase);
            }
            var savePicker = e.Parameter as FileSavePickerUI;
            if (savePicker != null)
            {
                _fileSavePickerUI = savePicker;
                _allowedFileTypes = new HashSet<string>(savePicker.AllowedFileTypes, StringComparer.OrdinalIgnoreCase);
                savePicker.TargetFileRequested += FileSavePickerUI_TargetFileRequested;
            }
            await UpdateViewAsync(await GetInitialFolderAsync());
        }

        protected override void OnNavigatedFrom(NavigationEventArgs e)
        {
            if (_fileSavePickerUI != null)
                _fileSavePickerUI.TargetFileRequested -= FileSavePickerUI_TargetFileRequested;
            base.OnNavigatedFrom(e);
        }

        private static async Task<StorageFolder> GetInitialFolderAsync()
        {
            return await StorageHelper.GetReceiveStorageFolderAsync() ?? ApplicationData.Current.LocalFolder;
        }

        private async Task<StorageFolder> GetCurrentFolderAsync()
        {
            if (_folderStack.Count > 0)
                return _folderStack[_folderStack.Count - 1];
            return await GetInitialFolderAsync();
        }

        private async Task UpdateViewAsync(StorageFolder folder)
        {
            if (folder == null)
                return;
            LoadingProgressBar.Visibility = Visibility.Visible;
            lvFiles.IsEnabled = false;
            BackButton.IsEnabled = _folderStack.Count > 0;
            try
            {
                var items = await folder.GetItemsAsync();
                _viewItems.Clear();
                foreach (var item in items)
                {
                    if (_allowedFileTypes != null && _allowedFileTypes.Count > 0 &&
                        !_allowedFileTypes.Contains("*"))
                    {
                        var file = item as StorageFile;
                        if (file != null && !_allowedFileTypes.Contains(file.FileType))
                            continue;
                    }
                    _viewItems.Add(new ViewStorageItem(item));
                }
                EmptyFolderTip.Visibility = _viewItems.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
                lvFiles.ItemsSource = null;
                lvFiles.ItemsSource = _viewItems;
                UpdateFolderPathTextBlock();
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Explorer refresh failed: " + ex.Message);
                _viewItems.Clear();
                lvFiles.ItemsSource = null;
                EmptyFolderTip.Visibility = Visibility.Visible;
            }
            finally
            {
                lvFiles.IsEnabled = true;
                LoadingProgressBar.Visibility = Visibility.Collapsed;
            }
        }

        private void ApplyViewMode()
        {
            if (_currentViewMode == ViewMode.List)
            {
                lvFiles.ItemTemplate = ListViewModeItemTemplate;
                lvFiles.ItemContainerStyle = ListViewModeListViewItemStyle;
                lvFiles.ItemsPanel = ListViewModeItemsPanelTemplate;
                ViewModeButtonIcon.Glyph = "\uEA37";
                ViewModeButton.Label = LocalizeManager.GetLocalizedString("ExplorerPage_GridViewLabel");
            }
            else
            {
                lvFiles.ItemTemplate = GridViewModeItemTemplate;
                lvFiles.ItemContainerStyle = GridViewModeListViewItemStyle;
                lvFiles.ItemsPanel = GridViewModeItemsPanelTemplate;
                ViewModeButtonIcon.Glyph = "\uF0E2";
                ViewModeButton.Label = LocalizeManager.GetLocalizedString("ExplorerPage_ListViewLabel");
            }
        }

        private void UpdateFolderPathTextBlock()
        {
            var path = new StringBuilder(LocalizeManager.GetLocalizedString("ExplorerPage_RootFolder"));
            foreach (var folder in _folderStack)
                path.Append('/').Append(folder.Name);
            FolderPathTextBlock.Text = path.ToString();
        }

        private async void FileSavePickerUI_TargetFileRequested(FileSavePickerUI sender, TargetFileRequestedEventArgs args)
        {
            var deferral = args.Request.GetDeferral();
            try
            {
                var folder = await GetCurrentFolderAsync();
                if (folder == null)
                    throw new InvalidOperationException("No destination folder is available.");
                args.Request.TargetFile = await folder.CreateFileAsync(
                    sender.FileName, CreationCollisionOption.GenerateUniqueName);
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Save picker target creation failed: " + ex);
            }
            finally
            {
                deferral.Complete();
            }
        }

        private void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_fileOpenPickerUI == null)
                return;
            foreach (var removed in e.RemovedItems.OfType<ViewStorageItem>())
            {
                if (_fileOpenPickerUI.ContainsFile(removed.Name))
                    _fileOpenPickerUI.RemoveFile(removed.Name);
            }
            foreach (var added in e.AddedItems.OfType<ViewStorageItem>())
            {
                var file = added.Item as StorageFile;
                if (file != null && _fileOpenPickerUI.CanAddFile(file))
                    _fileOpenPickerUI.AddFile(added.Name, file);
            }
        }

        private async void lvFiles_ItemClick(object sender, ItemClickEventArgs e)
        {
            var item = e.ClickedItem as ViewStorageItem;
            if (item == null)
                return;
            var folder = item.Item as StorageFolder;
            if (folder != null)
            {
                _folderStack.Add(folder);
                await UpdateViewAsync(folder);
                return;
            }
            var file = item.Item as StorageFile;
            if (file != null && _fileOpenPickerUI == null && _fileSavePickerUI == null)
                await Launcher.LaunchFileAsync(file);
        }

        private async void BackButton_Click(object sender, RoutedEventArgs e)
        {
            if (_folderStack.Count == 0)
                return;
            _folderStack.RemoveAt(_folderStack.Count - 1);
            await UpdateViewAsync(await GetCurrentFolderAsync());
        }

        private async void HomeButton_Click(object sender, RoutedEventArgs e)
        {
            _folderStack.Clear();
            await UpdateViewAsync(await GetInitialFolderAsync());
        }

        private async void CreateFolderButton_Click(object sender, RoutedEventArgs e)
        {
            var control = new CreateNewFolderControl();
            control.CancelButton.Click += (a, b) => _contentDialogManager.HideContentDialog();
            control.OKButton.Click += async (a, b) =>
            {
                var name = (control.NameTextBox.Text ?? "").Trim();
                if (!StringHelper.IsValidFileName(name))
                {
                    control.NameTextBox.BorderBrush = new SolidColorBrush(Colors.Red);
                    return;
                }
                try
                {
                    var folder = await GetCurrentFolderAsync();
                    if (await folder.TryGetItemAsync(name) != null)
                    {
                        control.NameTextBox.BorderBrush = new SolidColorBrush(Colors.Red);
                        return;
                    }
                    await folder.CreateFolderAsync(name);
                    _contentDialogManager.HideContentDialog();
                    await UpdateViewAsync(folder);
                }
                catch (Exception ex)
                {
                    Debug.WriteLine("Create folder failed: " + ex.Message);
                    control.NameTextBox.BorderBrush = new SolidColorBrush(Colors.Red);
                }
            };
            await _contentDialogManager.ShowContentDialogAsync(control);
        }

        private void lvFiles_RightTapped(object sender, RightTappedRoutedEventArgs e)
        {
            SetContextTarget(e.OriginalSource as FrameworkElement);
        }

        private void lvFiles_ContextRequested(UIElement sender, ContextRequestedEventArgs args)
        {
            SetContextTarget(args.OriginalSource as FrameworkElement);
            if (_rightTabedItem == null && _clipboardItem == null)
            {
                args.Handled = true;
                return;
            }
        }

        private void SetContextTarget(FrameworkElement element)
        {
            var viewItem = element == null ? null : element.DataContext as ViewStorageItem;
            _rightTabedItem = viewItem == null ? null : viewItem.Item;
        }

        private async void ListViewFlyout_Open_Click(object sender, RoutedEventArgs e)
        {
            var file = _rightTabedItem as StorageFile;
            if (file != null)
            {
                await Launcher.LaunchFileAsync(file);
                return;
            }
            var folder = _rightTabedItem as StorageFolder;
            if (folder != null)
            {
                _folderStack.Add(folder);
                await UpdateViewAsync(folder);
            }
        }

        private async void ListViewFlyout_OpenFilePath_Click(object sender, RoutedEventArgs e)
        {
            var file = _rightTabedItem as StorageFile;
            if (file != null)
            {
                var folderPath = System.IO.Path.GetDirectoryName(file.Path);
                if (!string.IsNullOrEmpty(folderPath))
                    await Launcher.LaunchFolderPathAsync(folderPath);
                return;
            }
            var folder = _rightTabedItem as StorageFolder;
            if (folder != null)
                await Launcher.LaunchFolderAsync(folder);
        }

        private void ListViewFlyout_CopyFilePath_Click(object sender, RoutedEventArgs e)
        {
            IStorageItem item = _rightTabedItem;
            if (item == null)
                return;
            var dataPackage = new DataPackage();
            dataPackage.SetText(item.Path);
            Clipboard.SetContent(dataPackage);
        }

        private void ListViewFlyout_Opened(object sender, object e)
        {
            var hasItem = _rightTabedItem != null;
            if (!hasItem && _clipboardItem == null)
            {
                ListViewFlyout.Hide();
                return;
            }
            ListViewFlyout_Open.Visibility = hasItem ? Visibility.Visible : Visibility.Collapsed;
            ListViewFlyout_Paste.Visibility = _clipboardItem != null ? Visibility.Visible : Visibility.Collapsed;
            if (_rightTabedItem is StorageFile)
                ListViewFlyout_OpenFilePath.Text = LocalizeManager.GetLocalizedString("ExplorerPage_OpenFileLocation");
            else if (_rightTabedItem is StorageFolder)
                ListViewFlyout_OpenFilePath.Text = LocalizeManager.GetLocalizedString("ExplorerPage_OpenFolderLocation");
        }

        private void ListViewFlyout_Cut_Click(object sender, RoutedEventArgs e)
        {
            _cutMode = true;
            _clipboardItem = _rightTabedItem;
        }

        private void ListViewFlyout_Copy_Click(object sender, RoutedEventArgs e)
        {
            _cutMode = false;
            _clipboardItem = _rightTabedItem;
        }

        private async void ListViewFlyout_Paste_Click(object sender, RoutedEventArgs e)
        {
            if (_clipboardItem == null)
                return;
            try
            {
                var currentFolder = await GetCurrentFolderAsync();
                var file = _clipboardItem as StorageFile;
                if (file == null)
                {
                    await MessageDialogManager.ShowUnsupportedFolderPasteAsync();
                    return;
                }
                var option = NameCollisionOption.GenerateUniqueName;
                if (_cutMode)
                {
                    await file.MoveAsync(currentFolder, file.Name, option);
                    _clipboardItem = null;
                    _cutMode = false;
                }
                else
                {
                    await file.CopyAsync(currentFolder, file.Name, option);
                }
                await UpdateViewAsync(await GetCurrentFolderAsync());
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Paste failed: " + ex.Message);
            }
        }

        private async void ListViewFlyout_Delete_Click(object sender, RoutedEventArgs e)
        {
            if (_rightTabedItem == null)
                return;
            var dialog = new ContentDialog
            {
                Title = string.Format(LocalizeManager.GetLocalizedString("ExplorerPage_DeleteConfirmTitle"), _rightTabedItem.Name),
                PrimaryButtonText = LocalizeManager.GetLocalizedString("Common_No"),
                SecondaryButtonText = LocalizeManager.GetLocalizedString("Common_Yes"),
                DefaultButton = ContentDialogButton.Primary,
            };
            var result = await dialog.ShowAsync();
            if (result != ContentDialogResult.Secondary)
                return;
            try
            {
                var file = _rightTabedItem as StorageFile;
                if (file != null)
                    await file.DeleteAsync();
                else
                {
                    var folder = _rightTabedItem as StorageFolder;
                    if (folder != null)
                        await folder.DeleteAsync();
                }
                await UpdateViewAsync(await GetCurrentFolderAsync());
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Delete failed: " + ex.Message);
            }
        }

        private async void ListViewFlyout_Rename_Click(object sender, RoutedEventArgs e)
        {
            var item = _rightTabedItem;
            if (item == null)
                return;
            var control = new RenameStorageItemControl();
            control.NameTextBox.Text = item.Name;
            control.CancelButton.Click += (a, b) => _contentDialogManager.HideContentDialog();
            control.OKButton.Click += async (a, b) =>
            {
                var name = (control.NameTextBox.Text ?? "").Trim();
                if (!StringHelper.IsValidFileName(name))
                {
                    control.NameTextBox.BorderBrush = new SolidColorBrush(Colors.Red);
                    return;
                }
                try
                {
                    var file = item as StorageFile;
                    if (file != null)
                        await file.RenameAsync(name, NameCollisionOption.FailIfExists);
                    else
                    {
                        var folder = item as StorageFolder;
                        if (folder == null)
                            return;
                        await folder.RenameAsync(name, NameCollisionOption.FailIfExists);
                    }
                    _contentDialogManager.HideContentDialog();
                    await UpdateViewAsync(await GetCurrentFolderAsync());
                }
                catch (Exception ex)
                {
                    Debug.WriteLine("Rename failed: " + ex.Message);
                    control.NameTextBox.BorderBrush = new SolidColorBrush(Colors.Red);
                }
            };
            await _contentDialogManager.ShowContentDialogAsync(control);
        }

        private async void ListViewFlyout_Properties_Click(object sender, RoutedEventArgs e)
        {
            if (_rightTabedItem == null)
                return;
            var control = new StorageItemPropertiesControl(_rightTabedItem);
            control.CancelButton.Click += (a, b) => _contentDialogManager.HideContentDialog();
            await _contentDialogManager.ShowContentDialogAsync(control);
        }

        private async void RefreshButton_Click(object sender, RoutedEventArgs e)
        {
            await UpdateViewAsync(await GetCurrentFolderAsync());
        }

        private void ViewModeButton_Click(object sender, RoutedEventArgs e)
        {
            _currentViewMode = _currentViewMode == ViewMode.Grid ? ViewMode.List : ViewMode.Grid;
            ApplyViewMode();
            Settings.SetSetting(Settings.ExplorerPage_ViewMode, _currentViewMode.ToString());
        }
    }
}
