using System;
using System.Threading.Tasks;
using Windows.UI.Popups;

namespace UniversalSend.Models
{
    public static class MessageDialogManager
    {
        public static async Task<IUICommand> EmptySendTaskAsync()
        {
            var messageDialog = new MessageDialog(
                LocalizeManager.GetLocalizedString("MessageDialogManager_NoFilesSelectedMessage"),
                LocalizeManager.GetLocalizedString("MessageDialogManager_NoFilesSelectedTitle"));
            return await messageDialog.ShowAsync();
        }

        public static async Task<IUICommand> FileIsNotExistAsync()
        {
            var messageDialog = new MessageDialog(
                LocalizeManager.GetLocalizedString("MessageDialogManager_FileMissingMessage"),
                LocalizeManager.GetLocalizedString("MessageDialogManager_FileNotFoundTitle"));
            return await messageDialog.ShowAsync();
        }

        public static async Task<IUICommand> ShowUnsupportedFolderPasteAsync()
        {
            var messageDialog = new MessageDialog(
                LocalizeManager.GetLocalizedString("MessageDialogManager_FolderPasteUnsupportedMessage"),
                LocalizeManager.GetLocalizedString("MessageDialogManager_UnsupportedOperationTitle"));
            return await messageDialog.ShowAsync();
        }
    }
}
