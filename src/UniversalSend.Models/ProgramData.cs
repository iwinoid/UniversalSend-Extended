using UniversalSend.Models.Data;

namespace UniversalSend.Models
{
    public static class ProgramData
    {
        public static ContentDialogManager ContentDialogManager { get; set; } = new ContentDialogManager();

        public static Device LocalDevice { get; set; } = new Device();
    }
}
