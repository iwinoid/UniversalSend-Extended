using System.Collections.Generic;
using Windows.Networking;
using Windows.Networking.Connectivity;

namespace UniversalSend.Models
{
    public static class NetworkHelper
    {
        public static List<string> GetIPv4AddrList()
        {
            var addresses = new List<string>();
            foreach (var hostName in NetworkInformation.GetHostNames())
            {
                if (hostName.Type != HostNameType.Ipv4)
                    continue;
                var information = hostName.IPInformation;
                var adapter = information == null ? null : information.NetworkAdapter;
                if (adapter == null)
                    continue;
                var interfaceType = adapter.IanaInterfaceType;
                if (interfaceType == 71 || interfaceType == 6)
                    addresses.Add(hostName.DisplayName);
            }
            return addresses;
        }
    }
}
