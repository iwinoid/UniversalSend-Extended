using System;
using UniversalSend.Models;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace UniversalSend.Controls.SettingControls
{
    public sealed partial class ToggleSwitchSettingsControl : UserControl
    {
        private readonly string _key;
        private bool _suppressToggled = true;

        public event EventHandler<bool> Toggled;

        public ToggleSwitchSettingsControl(string key)
        {
            InitializeComponent();
            _key = key;
        }

        private void MainToggleSwitch_Toggled(object sender, RoutedEventArgs e)
        {
            if (_suppressToggled)
                return;
            Settings.SetSetting(_key, MainToggleSwitch.IsOn);
            Toggled?.Invoke(this, MainToggleSwitch.IsOn);
        }

        private void UserControl_Loaded(object sender, RoutedEventArgs e)
        {
            bool isOn;
            if (string.IsNullOrEmpty(_key) ||
                !bool.TryParse(Settings.GetSettingContentAsString(_key), out isOn))
            {
                MainToggleSwitch.IsEnabled = false;
                return;
            }
            try
            {
                MainToggleSwitch.IsOn = isOn;
            }
            finally
            {
                _suppressToggled = false;
            }
        }
    }
}
