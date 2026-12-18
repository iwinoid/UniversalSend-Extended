using Windows.ApplicationModel;
using Windows.UI.Xaml.Controls;

namespace UniversalSend.Controls.SettingControls
{
    public sealed partial class AboutControl : UserControl
    {
        public AboutControl()
        {
            InitializeComponent();
            var version = Package.Current.Id.Version;
            About_AppMessageTextBlock.Text = string.Format("{0}.{1}.{2}.{3}",
                version.Major, version.Minor, version.Build, version.Revision);
        }
    }
}
