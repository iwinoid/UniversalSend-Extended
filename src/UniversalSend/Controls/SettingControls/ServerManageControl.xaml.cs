using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading.Tasks;
using UniversalSend.Models;
using Windows.Foundation;
using Windows.Foundation.Collections;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Data;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Navigation;

//https://go.microsoft.com/fwlink/?LinkId=234236 上介绍了“用户控件”项模板

namespace UniversalSend.Controls.SettingControls
{
    public sealed partial class ServerManageControl : UserControl
    {
        public ServerManageControl()
        {
            this.InitializeComponent();
        }

        private async void RestartButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                await LocalSendRuntime.RestartAsync();
                StopButton.IsEnabled = true;
                RestartButtonIcon.Glyph = "\uE72C";
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("Restart LocalSend server failed: " + ex.Message);
            }
        }

        private async void StopButton_Click(object sender, RoutedEventArgs e)
        {
            await LocalSendRuntime.StopAsync();
            StopButton.IsEnabled = false;
            RestartButtonIcon.Glyph = "\uE768";
        }
    }
}
