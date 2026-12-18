using Windows.ApplicationModel.Resources;

namespace UniversalSend.Models
{
    public static class LocalizeManager
    {
        public static string GetLocalizedString(string uid)
        {
            return ResourceLoader.GetForViewIndependentUse().GetString(uid);
        }
    }
}
