using Windows.UI.Xaml.Controls;

namespace UniversalSend.Controls.ContentDialogControls
{
    public sealed partial class ManualSendControl : UserControl
    {
        public int Mode = 0;

        public ManualSendControl()
        {
            InitializeComponent();
        }

        private void MainPivot_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            Mode = MainPivot.SelectedIndex;
        }
    }
}
