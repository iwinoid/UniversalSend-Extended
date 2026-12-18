using System;

namespace UniversalSend.Models
{
    public static class NavigateHelper
    {
        public static event EventHandler NavigateToHistoryPageEvent;

        public static void NavigateToHistoryPage()
        {
            NavigateToHistoryPageEvent?.Invoke(null, EventArgs.Empty);
        }
    }
}
