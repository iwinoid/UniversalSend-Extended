using UniversalSend.Models;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace UniversalSend.Controls.SettingControls
{
    public sealed partial class TextSettingControl : UserControl
    {
        public string SettingKey { get; set; }

        public TextSettingControl(string key)
        {
            InitializeComponent();
            SettingKey = key;
        }

        private void MainTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (!string.IsNullOrEmpty(SettingKey))
                Settings.SetSetting(SettingKey, MainTextBox.Text);
        }

        private void UserControl_Loaded(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(SettingKey))
                return;
            var settingValue = Settings.GetSettingContentAsString(SettingKey);
            if (string.IsNullOrEmpty(settingValue))
            {
                MainTextBox.Text = LocalizeManager.GetLocalizedString("Common_Unavailable");
                MainTextBox.IsEnabled = false;
                return;
            }
            MainTextBox.Text = settingValue;
        }
    }
}
