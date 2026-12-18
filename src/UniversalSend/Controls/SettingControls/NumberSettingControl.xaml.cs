using System.Globalization;
using UniversalSend.Models;
using Windows.UI;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;

namespace UniversalSend.Controls.SettingControls
{
    public sealed partial class NumberSettingControl : UserControl
    {
        private readonly int _minValue;
        private readonly int _maxValue;
        private bool _loading;

        public string SettingKey { get; set; }

        public NumberSettingControl(string key, int minValue = int.MinValue, int maxValue = int.MaxValue)
        {
            InitializeComponent();
            SettingKey = key;
            _minValue = minValue;
            _maxValue = maxValue;
        }

        private void MainTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_loading)
                return;
            MainTextBox.BorderBrush = IsValid() ? DefaultTextBox.BorderBrush : new SolidColorBrush(Colors.Red);
        }

        private void MainTextBox_LostFocus(object sender, RoutedEventArgs e)
        {
            if (_loading || string.IsNullOrEmpty(SettingKey) || !IsValid())
                return;
            Settings.SetSetting(SettingKey, int.Parse(MainTextBox.Text, NumberStyles.None, CultureInfo.InvariantCulture));
            MainTextBox.BorderBrush = DefaultTextBox.BorderBrush;
        }

        private bool IsValid()
        {
            int value;
            return int.TryParse(MainTextBox.Text, NumberStyles.None, CultureInfo.InvariantCulture, out value) &&
                   value >= _minValue && value <= _maxValue;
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
            _loading = true;
            MainTextBox.Text = settingValue;
            _loading = false;
        }
    }
}
