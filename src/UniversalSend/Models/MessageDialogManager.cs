using System;
using System.Threading.Tasks;
using Windows.UI.Popups;

namespace UniversalSend.Models
{
    public static class MessageDialogManager
    {
        public static async Task<IUICommand> EmptySendTaskAsync()
        {
            var messageDialog = new MessageDialog("请至少选择一个文件", "未选择文件");
            return await messageDialog.ShowAsync();
        }

        public static async Task<IUICommand> FileIsNotExistAsync()
        {
            var messageDialog = new MessageDialog("文件可能被移动、改名或删除", "找不到该文件");
            return await messageDialog.ShowAsync();
        }

        public static async Task<IUICommand> ShowUnsupportedFolderPasteAsync()
        {
            var messageDialog = new MessageDialog("文件夹暂不支持剪切与复制操作", "不支持的操作");
            return await messageDialog.ShowAsync();
        }
    }
}
