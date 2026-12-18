using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Windows.Devices.Enumeration;
using Windows.Security.ExchangeActiveSyncProvisioning;
using Windows.Storage;
using static UniversalSend.Models.SystemHelper;

namespace UniversalSend.Models
{
    public class Settings
    {
        
        public const string Network_DeviceName = "Network_DeviceName";

        public const string Network_DeviceType = "Network_DeviceType";

        public const string Network_DeviceModel = "Network_DeviceModel";

        public const string Network_Port = "Network_Port";

        public const string Network_MulticastAddress = "Network_MulticaastAddress";

        public const string Network_Encryption = "Network_Encryption";

        public const string Device_Fingerprint = "Device_Fingerprint";

        public const string Device_TlsFingerprint = "Device_TlsFingerprint";

        public const string Receive_SaveToFolder = "Receive_SaveToFolder";

        public const string Receive_Histories  = "Receive_Histories";

        public const string Receive_QuickSave = "Receive_QuickSave";

        public const string Device_DefaultsVersion = "Device_DefaultsVersion";

        public const string Favorite_Favorites = "Favorite_Favorites";//设备收藏夹

        public const string Lab_UseInternalExplorer = "Lab_UseInternalExplorer";//使用内部文件管理器

        public const string ExplorerPage_ViewMode = "ExplorerPage_ViewMode";

        public static ApplicationDataContainer UserSettings;

        public static void InitUserSettings()
        {
            UserSettings = ApplicationData.Current.LocalSettings;
            InitSettings();
        }

        private static void InitSettings()
        {
            //设备名称与型号
            EasClientDeviceInformation deviceInfo = new EasClientDeviceInformation();
            string productName = deviceInfo.SystemProductName ?? "";
            string friendlyName = (deviceInfo.FriendlyName ?? "").Trim();
            string legacyDeviceName = $"{productName} (UWP)";
            string defaultDeviceName = friendlyName.Length > 0
                ? friendlyName
                : (productName.Length > 0 ? productName : "Windows Phone");
            SetInitSetting(Network_DeviceName, defaultDeviceName);

            //设备类型
            SystemHelper.DeviceFormFactorType deviceType = SystemHelper.GetDeviceFormFactorType();
            switch(deviceType)
            {
                case DeviceFormFactorType.Phone:
                    SetInitSetting(Network_DeviceType, $"mobile");
                    break;
                case DeviceFormFactorType.Desktop:
                case DeviceFormFactorType.SurfaceHub:
                case DeviceFormFactorType.Tablet:
                    SetInitSetting(Network_DeviceType, $"desktop");
                    break;
                case DeviceFormFactorType.IoT:
                    SetInitSetting(Network_DeviceType, $"headless");
                    break;
                case DeviceFormFactorType.Xbox:
                    SetInitSetting(Network_DeviceType, $"server");
                    break;
                default:
                    SetInitSetting(Network_DeviceType, $"web");
                    break;
            }
            //LocalSend 的 deviceModel 取厂商名称；读取旧的设备标识默认值时做一次迁移。
            string manufacturer = (deviceInfo.SystemManufacturer ?? "").Trim();
            string legacyDeviceModel = !string.IsNullOrEmpty(deviceInfo.SystemSku)
                ? deviceInfo.SystemSku
                : productName;
            string defaultDeviceModel = manufacturer.Length > 0
                ? manufacturer
                : (productName.Length > 0 ? productName : "Windows Phone");
            SetInitSetting(Network_DeviceModel, defaultDeviceModel);
            //端口
            SetInitSetting(Network_Port, 53317);
            //广播地址
            SetInitSetting(Network_MulticastAddress, "224.0.0.167");
            //HTTPS/mTLS（官方默认开启；可在设置里关闭以兼容明文对端）
            SetInitSetting(Network_Encryption, true);
            //快速保存
            SetInitSetting(Receive_QuickSave, (int)ReceiveManager.QuickSaveMode.Off);
            //实验_使用内部文件管理器
            SetInitSetting(Lab_UseInternalExplorer,"False");
            //
            //SetInitSetting(ExplorerPage_ViewMode,);

            int defaultsVersion = 0;
            int.TryParse(GetSettingContentAsString(Device_DefaultsVersion) ?? "", out defaultsVersion);
            if (defaultsVersion < 2)
            {
                string currentAlias = GetSettingContentAsString(Network_DeviceName);
                if (string.IsNullOrWhiteSpace(currentAlias) || currentAlias == legacyDeviceName)
                    SetSetting(Network_DeviceName, defaultDeviceName);
                string currentModel = GetSettingContentAsString(Network_DeviceModel);
                if (string.IsNullOrWhiteSpace(currentModel) || currentModel == legacyDeviceModel)
                    SetSetting(Network_DeviceModel, defaultDeviceModel);
                SetSetting(Device_DefaultsVersion, 2);
            }

            int quickSave = 0;
            if (int.TryParse(GetSettingContentAsString(Receive_QuickSave), out quickSave) &&
                Enum.IsDefined(typeof(ReceiveManager.QuickSaveMode), quickSave))
            {
                ReceiveManager.QuickSave = (ReceiveManager.QuickSaveMode)quickSave;
            }
        }

        public static bool SetSetting(string key,object value)
        {
            UserSettings.Values[key] = value;
            return true;
        }

        public static bool SetInitSetting(string key, object value)
        {
            if (UserSettings.Values.ContainsKey(key))
                return false;
            UserSettings.Values.Add(key,value);
            return true;
        }

        public static object GetSettingContent(string key)
        {
            object value;
            if (UserSettings.Values.TryGetValue(key, out value))
                return value;
            else
                return null;
        }

        public static string GetSettingContentAsString(string key)
        {
            object value;
            if (UserSettings.Values.TryGetValue(key, out value))
                return value.ToString();
            else
                return null;
        }
    }
}
