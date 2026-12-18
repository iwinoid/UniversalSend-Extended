using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace UniversalSend.Controls
{
    public sealed partial class SettingsItemControl : UserControl
    {
        public FrameworkElement SettingControl { get; private set; }

        public string Header { get; private set; }
        public SettingsItemControl(string header,FrameworkElement settingControl)
        {
            InitializeComponent();
            Header = header;
            SettingControl = settingControl;
        }

        private void UserControl_Loaded(object sender, RoutedEventArgs e)
        {
            SettingControlGrid.Children.Clear();
            SettingControlGrid.Children.Add(SettingControl);
        }
    }
}
