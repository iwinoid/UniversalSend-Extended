using System;
using UniversalSend.Models;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace UniversalSend.Controls.SettingControls
{
    public sealed partial class ServerManageControl : UserControl
    {
        public ServerManageControl()
        {
            InitializeComponent();
        }

        private void UserControl_Loaded(object sender, RoutedEventArgs e)
        {
            SyncState();
        }

        private void SyncState()
        {
            var running = LocalSendRuntime.IsRunning;
            StopButton.IsEnabled = running;
            RestartButtonIcon.Glyph = running ? "\uE72C" : "\uE768";
        }

        private async void RestartButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                await LocalSendRuntime.RestartAsync();
            }
            catch (Exception ex)
            {
                RuntimeLog.Write("Server restart failed: " + ex.GetType().Name + ": " + ex.Message);
            }
            SyncState();
        }

        private async void StopButton_Click(object sender, RoutedEventArgs e)
        {
            await LocalSendRuntime.StopAsync();
            SyncState();
        }
    }
}
