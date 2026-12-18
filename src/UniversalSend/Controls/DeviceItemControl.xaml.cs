using UniversalSend.Models.Data;
using Windows.UI.Xaml.Controls;

namespace UniversalSend.Controls
{
    public sealed partial class DeviceItemControl : UserControl
    {
        private Device Device { get; set; }

        public DeviceItemControl(Device device)
        {
            InitializeComponent();
            Device = device;
            var ip = device == null ? "" : device.IP ?? "";
            var dot = ip.LastIndexOf('.');
            HashTagTextBlock.Text = dot >= 0 && dot + 1 < ip.Length ? "#" + ip.Substring(dot + 1) : "";
        }
    }
}
