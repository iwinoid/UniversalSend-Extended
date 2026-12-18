using Windows.UI.Xaml.Controls;

namespace UniversalSend.Controls.SendPage
{
    public sealed partial class SendItemButtonControl : UserControl
    {
        public string IconGlyph { get; set; }

        public string Label { get; set; }
        public SendItemButtonControl(string iconGlyph, string label)
        {
            InitializeComponent();
            IconGlyph = iconGlyph;
            Label = label;
        }
    }
}
