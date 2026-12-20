using System;
using System.Threading.Tasks;
using UniversalSend.Models;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace UniversalSend.Controls.SettingControls
{
    public sealed partial class PinSettingsControl : UserControl
    {
        private bool _suppressToggled;

        public PinSettingsControl()
        {
            InitializeComponent();
        }

        private void UserControl_Loaded(object sender, RoutedEventArgs e)
        {
            SyncState();
        }

        private void SyncState()
        {
            _suppressToggled = true;
            try
            {
                MainToggleSwitch.IsOn = !string.IsNullOrEmpty(
                    Settings.GetSettingContentAsString(Settings.Receive_Pin));
            }
            finally
            {
                _suppressToggled = false;
            }
            StatusTextBlock.Text = LocalizeManager.GetLocalizedString(MainToggleSwitch.IsOn
                ? "PinSettingsControl_StatusOn"
                : "PinSettingsControl_StatusOff");
        }

        private async void MainToggleSwitch_Toggled(object sender, RoutedEventArgs e)
        {
            if (_suppressToggled)
                return;
            if (MainToggleSwitch.IsOn)
            {
                var pin = await PromptPinAsync();
                if (string.IsNullOrEmpty(pin))
                {
                    SyncState();
                    return;
                }
                Settings.SetSetting(Settings.Receive_Pin, pin);
            }
            else
            {
                Settings.SetSetting(Settings.Receive_Pin, "");
            }
            if (LocalSendRuntime.IsRunning)
            {
                try
                {
                    await LocalSendRuntime.RestartAsync();
                }
                catch (Exception ex)
                {
                    RuntimeLog.Write("Restart after PIN change failed: " + ex.GetType().Name + ": " + ex.Message);
                }
            }
            SyncState();
        }

        private async Task<string> PromptPinAsync()
        {
            var box = new TextBox
            {
                PlaceholderText = LocalizeManager.GetLocalizedString("PinSettingsControl_PinPlaceholder"),
            };
            var panel = new StackPanel();
            panel.Children.Add(new TextBlock
            {
                Text = LocalizeManager.GetLocalizedString("PinSettingsControl_DialogHint"),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 8),
            });
            panel.Children.Add(box);
            var dialog = new ContentDialog
            {
                Title = LocalizeManager.GetLocalizedString("PinSettingsControl_DialogTitle"),
                Content = panel,
                PrimaryButtonText = LocalizeManager.GetLocalizedString("Common_Confirm"),
                CloseButtonText = LocalizeManager.GetLocalizedString("Common_Cancel"),
                DefaultButton = ContentDialogButton.Primary,
            };
            var result = await dialog.ShowAsync();
            if (result != ContentDialogResult.Primary)
                return null;
            var pin = box.Text ?? "";
            return pin.Length == 0 ? null : pin;
        }
    }
}
