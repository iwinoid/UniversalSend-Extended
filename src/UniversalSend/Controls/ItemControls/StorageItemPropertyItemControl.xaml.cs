using Windows.UI.Xaml.Controls;

namespace UniversalSend.Controls.ItemControls
{
    public sealed partial class StorageItemPropertyItemControl : UserControl
    {
        private string TitleText { get; set; }
        private string ContentText { get; set; }

        public StorageItemPropertyItemControl(string titleText, string contentText)
        {
            InitializeComponent();
            TitleText = titleText;
            ContentText = contentText;
        }
    }
}
