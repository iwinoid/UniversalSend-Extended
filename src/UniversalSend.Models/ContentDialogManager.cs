using System;
using System.Threading.Tasks;
using Windows.UI.Xaml.Controls;

namespace UniversalSend.Models
{
    public class ContentDialogManager
    {
        private ContentDialog _dialog;

        public async Task ShowContentDialogAsync(object content)
        {
            try { _dialog?.Hide(); } catch { }
            var dialog = new ContentDialog { Content = content };
            _dialog = dialog;
            await dialog.ShowAsync();
        }

        public void HideContentDialog()
        {
            try { _dialog?.Hide(); } catch { }
        }
    }
}
