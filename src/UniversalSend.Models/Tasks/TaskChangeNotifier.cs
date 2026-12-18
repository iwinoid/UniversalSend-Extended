using System.ComponentModel;
using Windows.ApplicationModel.Core;
using Windows.UI.Core;

namespace UniversalSend.Models.Tasks
{
    internal static class TaskChangeNotifier
    {
        public static void Raise(PropertyChangedEventHandler handler, object sender, string propertyName)
        {
            if (handler == null)
                return;
            try
            {
                var dispatcher = CoreApplication.MainView.CoreWindow.Dispatcher;
                if (dispatcher.HasThreadAccess)
                {
                    handler(sender, new PropertyChangedEventArgs(propertyName));
                    return;
                }
                _ = dispatcher.RunAsync(CoreDispatcherPriority.Normal,
                    () => handler(sender, new PropertyChangedEventArgs(propertyName)));
            }
            catch
            {
                try { handler(sender, new PropertyChangedEventArgs(propertyName)); } catch { }
            }
        }
    }
}
