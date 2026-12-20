using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UniversalSend.Models.Protocol;

namespace UniversalSend.Models.Data
{
    public class Device
    {
        public string Alias { get; set; } = "";
        public string HttpProtocol { get; set; } = "http";
        public string ProtocolVersion { get; set; } = "";
        public string DeviceModel { get; set; } = "";
        public string DeviceType { get; set; } = "";
        public string Fingerprint { get; set; } = "";

        public string IP { get; set; } = "";
        public int Port { get; set; } = -1;

        public bool CanVerify
        {
            get
            {
                return string.Equals(HttpProtocol, "https", StringComparison.OrdinalIgnoreCase) &&
                       !string.IsNullOrWhiteSpace(Fingerprint);
            }
        }
    }

    public static class DeviceManager
    {
        public const int DiscoveryProbeTimeoutMs = 500;
        public const int DiscoveryConcurrency = 50;

        private static readonly object Gate = new object();
        private static readonly List<Device> KnownDevices = new List<Device>();

        public static event EventHandler KnownDevicesChanged;

        public static void AddKnownDevices(Device device)
        {
            if (device == null || string.IsNullOrEmpty(device.Fingerprint))
                return;
            var added = false;
            lock (Gate)
            {
                added = AddLocked(device);
            }
            if (added)
                RaiseChanged();
        }

        public static List<Device> GetKnownDevicesSnapshot()
        {
            lock (Gate)
            {
                return new List<Device>(KnownDevices);
            }
        }

        public static void ClearKnownDevices()
        {
            var changed = false;
            lock (Gate)
            {
                changed = KnownDevices.Count > 0;
                KnownDevices.Clear();
            }
            if (changed)
                RaiseChanged();
        }

        public static async Task SearchKnownDevicesAsync(List<string> ipList)
        {
            if (ipList == null || ipList.Count == 0)
                return;
            var candidates = ipList.Where(ip => !string.IsNullOrWhiteSpace(ip))
                .Distinct(StringComparer.Ordinal).ToList();
            var results = await FindDevicesConcurrentAsync(candidates, DiscoveryProbeTimeoutMs);
            var added = false;
            lock (Gate)
            {
                foreach (var device in results)
                {
                    if (device != null && AddLocked(device))
                        added = true;
                }
            }
            if (added)
                RaiseChanged();
        }

        public static async Task SearchKnownDevicesAsync()
        {
            var localAddresses = NetworkHelper.GetIPv4AddrList();
            var localSet = new HashSet<string>(localAddresses, StringComparer.Ordinal);
            var candidates = new HashSet<string>(StringComparer.Ordinal);
            foreach (var prefix in GetSubnetPrefixes(localAddresses))
            {
                for (var host = 1; host < 255; host++)
                {
                    var address = prefix + host;
                    if (!localSet.Contains(address))
                        candidates.Add(address);
                }
            }
            await SearchKnownDevicesAsync(candidates.ToList());
        }

        public static async Task<Device> FindDeviceByIPAsync(string ip,
            int port = ProtocolConstants.DefaultPort, string fingerprint = null, int timeoutMs = 0)
        {
            if (string.IsNullOrWhiteSpace(ip))
                return null;
            try
            {
                return await LocalSendRuntime.FindDeviceByAddressAsync(ip, port, null, fingerprint, timeoutMs);
            }
            catch
            {
                return null;
            }
        }

        public static async Task<Device> FindDeviceByHashTagAsync(string hashTag)
        {
            int lastOctet;
            if (!int.TryParse(hashTag, out lastOctet) || lastOctet < 1 || lastOctet > 254)
                return null;
            var candidates = GetSubnetPrefixes(NetworkHelper.GetIPv4AddrList())
                .Select(prefix => prefix + lastOctet).Distinct(StringComparer.Ordinal).ToList();
            var results = await FindDevicesConcurrentAsync(candidates, DiscoveryProbeTimeoutMs);
            return results.FirstOrDefault(device => device != null);
        }

        private static async Task<Device[]> FindDevicesConcurrentAsync(IEnumerable<string> ips, int timeoutMs)
        {
            using (var gate = new System.Threading.SemaphoreSlim(DiscoveryConcurrency, DiscoveryConcurrency))
            {
                var tasks = ips.Select(async ip =>
                {
                    await gate.WaitAsync();
                    try
                    {
                        return await FindDeviceByIPAsync(ip, ProtocolConstants.DefaultPort, null, timeoutMs);
                    }
                    finally
                    {
                        gate.Release();
                    }
                });
                return await Task.WhenAll(tasks);
            }
        }

        private static IEnumerable<string> GetSubnetPrefixes(IEnumerable<string> addresses)
        {
            return addresses.Select(address =>
            {
                var dot = address.LastIndexOf('.');
                return dot > 0 ? address.Substring(0, dot + 1) : null;
            }).Where(prefix => prefix != null).Distinct(StringComparer.Ordinal);
        }

        private static bool AddLocked(Device device)
        {
            var localFingerprint = ProgramData.LocalDevice == null ? "" : ProgramData.LocalDevice.Fingerprint;
            if (string.Equals(device.Fingerprint, localFingerprint, StringComparison.OrdinalIgnoreCase))
                return false;
            if (KnownDevices.Any(existing =>
                    string.Equals(existing.Fingerprint, device.Fingerprint, StringComparison.OrdinalIgnoreCase)))
                return false;
            KnownDevices.Add(device);
            return true;
        }

        private static void RaiseChanged()
        {
            try { KnownDevicesChanged?.Invoke(null, EventArgs.Empty); } catch { }
        }

        public enum DeviceType
        {
            mobile,
            desktop,
            web,
            headless,
            server,
        }
    }
}
