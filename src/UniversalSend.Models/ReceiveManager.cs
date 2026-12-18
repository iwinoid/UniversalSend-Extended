namespace UniversalSend.Models
{
    public static class ReceiveManager
    {
        public enum QuickSaveMode
        {
            Off,
            Favorites,
            On,
        }

        private static QuickSaveMode _quickSave = QuickSaveMode.Off;

        public static QuickSaveMode QuickSave
        {
            get { return _quickSave; }
            set
            {
                _quickSave = value;
                if (Settings.UserSettings != null)
                    Settings.SetSetting(Settings.Receive_QuickSave, (int)value);
            }
        }
    }
}
