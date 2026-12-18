using System.Text;
using UniversalSend.Models;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace UniversalSend.Controls
{
    public sealed partial class DeviceInfoControl : UserControl
    {
        private string DeviceName = "";
        private string IP = "";
        private int Port;

        public DeviceInfoControl()
        {
            InitializeComponent();
        }

        private void UserControl_Loaded(object sender, RoutedEventArgs e)
        {
            LocalSendRuntime.RefreshLocalDevice();
            var local = ProgramData.LocalDevice;
            DeviceName = local.Alias ?? "";
            Port = local.Port;
            var builder = new StringBuilder();
            foreach (var ip in NetworkHelper.GetIPv4AddrList())
            {
                if (builder.Length > 0)
                    builder.Append('\n');
                builder.Append(ip);
            }
            IP = builder.ToString();
            Bindings.Update();
        }
    }
}
