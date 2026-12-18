using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;

namespace UniversalSend.Controls.ContentDialogControls
{
    public sealed partial class CreateNewFolderControl : UserControl
    {
        public CreateNewFolderControl()
        {
            InitializeComponent();
        }

        private void NameTextBox_Tapped(object sender, TappedRoutedEventArgs e)
        {
            ((TextBox)sender).Focus(FocusState.Pointer);
        }
    }
}
