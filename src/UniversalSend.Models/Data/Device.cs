using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UniversalSend.Models.HttpData;
using UniversalSend.Models.Protocol;

namespace UniversalSend.Models.Data
{
    public class Device
    {
        public string Alias { get; set; } = "";//设备别名
        public string HttpProtocol { get; set; } = "http";//协议
        public string ProtocolVersion { get; set; } = "";//LocalSend协议版本 v1 | v2
        public string DeviceModel { get; set; } = "";//设备品牌
        public string DeviceType { get; set; } = "";//设备类型 mobile | desktop | web | headless | server
        public string Fingerprint { get; set; } = "";//设备标识指纹

        public string IP { get; set; } = "";//IP地址
        public int Port { get; set; } = -1;//端口号
    }

    public class DeviceManager
    {
        public static event EventHandler KnownDevicesChanged;
        public static List<Device> KnownDevices { get; set; } = new List<Device>();

        public static void AddKnownDevices(Device device)
        {
            if (KnownDevices.Find(x => x.Fingerprint == device.Fingerprint) != null || ProgramData.LocalDevice.Fingerprint == device.Fingerprint)
                return;
            KnownDevices.Add(device);
            KnownDevicesChanged?.Invoke(null,EventArgs.Empty);
        }

        public static async Task SearchKnownDevicesAsync(List<string>ipList)
        {
            var results = await Task.WhenAll(ipList.Select(SearchKnownDeviceAsync));
            foreach (var device in results)
                if (device != null)
                    AddKnownDevices(device);
        }
        public static async Task SearchKnownDevicesAsync()
        {
            
            List<string> localIPList = NetworkHelper.GetIPv4AddrList();
            
            var candidates = new List<string>();
            for (int i = 0; i < localIPList.Count; i++)
            {
                localIPList[i] = localIPList[i].Substring(0, localIPList[i].LastIndexOf(".") + 1);
                for (int j = 1; j < 255; j++)
                {
                    candidates.Add(localIPList[i] + j);
                }
            }
            await SearchKnownDevicesAsync(candidates);
        }

        static async Task<Device> SearchKnownDeviceAsync(string ip)
        {
            return await FindDeviceByIPAsync(ip);
        }

        public static void ClearKnownDevices()
        {
            KnownDevices.Clear();
        }

        public static async Task<Device> FindDeviceByIPAsync(string IP)
        {
            try
            {
                return await LocalSendRuntime.FindDeviceByAddressAsync(IP);
            }
            catch
            {
            }
            return null;
        }

        public static async Task<Device> FindDeviceByHashTagAsync(string HashTag)
        {
            List<string> localIPList = NetworkHelper.GetIPv4AddrList();
            Device device = null;
            for (int i=0;i<localIPList.Count;i++)
            {
                localIPList[i] = localIPList[i].Substring(0, localIPList[i].LastIndexOf(".")+1);
                device = await FindDeviceByIPAsync(localIPList[i] + HashTag);
                if (device != null)
                        return device;
            }
            return null;
        }

        public static Device CreateDeviceFromInfoData(InfoData info)
        {
            return new Device { Alias = info.alias, DeviceModel = info.deviceModel, DeviceType = info.deviceType };
        }

        public enum DeviceType
        {
            mobile,
            desktop, 
            web, 
            headless, 
            server
        }
    }
}
