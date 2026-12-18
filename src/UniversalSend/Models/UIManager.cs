using Windows.UI.Xaml;

namespace UniversalSend.Models
{
    public static class UIManager
    {
        public static Thickness RootElementMargin { get; private set; } = new Thickness(24);
        public static Thickness RootElementMarginWithoutTop { get; private set; } = new Thickness(24, 0, 24, 24);

        public static void InitRootElementMargin()
        {
            if (SystemHelper.GetDeviceFormFactorType() == SystemHelper.DeviceFormFactorType.Phone)
            {
                RootElementMargin = new Thickness(12);
                RootElementMarginWithoutTop = new Thickness(12, 0, 12, 12);
            }
        }
    }
}
