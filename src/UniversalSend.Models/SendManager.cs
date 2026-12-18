using System;
using UniversalSend.Models.Data;

namespace UniversalSend.Models
{
    public static class SendManager
    {
        public static event EventHandler SendCreated;

        public static event EventHandler SendPrepared;

        public static event EventHandler SendStateChanged;

        public static void SendCreatedEvent()
        {
            SendCreated?.Invoke(null, EventArgs.Empty);
        }

        public static void SendPreparedEvent(Device device)
        {
            SendPrepared?.Invoke(device, EventArgs.Empty);
        }

        public static void SendStateChangedEvent()
        {
            SendStateChanged?.Invoke(null, EventArgs.Empty);
        }
    }
}
