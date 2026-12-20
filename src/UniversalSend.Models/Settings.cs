using System;
using UniversalSend.Models.Protocol;
using Windows.Security.ExchangeActiveSyncProvisioning;
using Windows.Storage;
using static UniversalSend.Models.SystemHelper;

namespace UniversalSend.Models
{
    public static class Settings
    {
        public const string Network_DeviceName = "Network_DeviceName";

        public const string Network_DeviceType = "Network_DeviceType";

        public const string Network_DeviceModel = "Network_DeviceModel";

        public const string Network_Port = "Network_Port";

        public const string Network_Encryption = "Network_Encryption";

        public const string Device_Fingerprint = "Device_Fingerprint";

        public const string Device_TlsFingerprint = "Device_TlsFingerprint";

        public const string Receive_SaveToFolder = "Receive_SaveToFolder";

        public const string Receive_Histories = "Receive_Histories";

        public const string Receive_Pin = "Receive_Pin";

        public const string Receive_QuickSave = "Receive_QuickSave";

        public const string Receive_AutoFinish = "Receive_AutoFinish";

        public const string Receive_VerifyChecksums = "Receive_VerifyChecksums";

        public const string Device_DefaultsVersion = "Device_DefaultsVersion";

        public const string Favorite_Favorites = "Favorite_Favorites";

        public const string Lab_UseInternalExplorer = "Lab_UseInternalExplorer";

        public const string ExplorerPage_ViewMode = "ExplorerPage_ViewMode";

        private static readonly object InitGate = new object();

        public static ApplicationDataContainer UserSettings { get; private set; }

        public static void InitUserSettings()
        {
            if (UserSettings != null)
                return;
            lock (InitGate)
            {
                if (UserSettings != null)
                    return;
                UserSettings = ApplicationData.Current.LocalSettings;
                InitSettings();
            }
        }

        private static void InitSettings()
        {
            var deviceInfo = new EasClientDeviceInformation();
            var productName = deviceInfo.SystemProductName ?? "";
            var friendlyName = (deviceInfo.FriendlyName ?? "").Trim();
            var legacyDeviceName = productName + " (UWP)";
            var defaultDeviceName = friendlyName.Length > 0
                ? friendlyName
                : productName.Length > 0 ? productName : "Windows Phone";
            SetInitSetting(Network_DeviceName, defaultDeviceName);

            var deviceType = GetDeviceFormFactorType();
            switch (deviceType)
            {
                case DeviceFormFactorType.Phone:
                    SetInitSetting(Network_DeviceType, "mobile");
                    break;
                case DeviceFormFactorType.Desktop:
                case DeviceFormFactorType.SurfaceHub:
                case DeviceFormFactorType.Tablet:
                    SetInitSetting(Network_DeviceType, "desktop");
                    break;
                case DeviceFormFactorType.IoT:
                    SetInitSetting(Network_DeviceType, "headless");
                    break;
                case DeviceFormFactorType.Xbox:
                    SetInitSetting(Network_DeviceType, "server");
                    break;
                default:
                    SetInitSetting(Network_DeviceType, "web");
                    break;
            }

            // LocalSend 的 deviceModel 取厂商名称；读取旧默认值时做一次迁移。
            var manufacturer = (deviceInfo.SystemManufacturer ?? "").Trim();
            var legacyDeviceModel = !string.IsNullOrEmpty(deviceInfo.SystemSku)
                ? deviceInfo.SystemSku
                : productName;
            var defaultDeviceModel = manufacturer.Length > 0
                ? manufacturer
                : productName.Length > 0 ? productName : "Windows Phone";
            SetInitSetting(Network_DeviceModel, defaultDeviceModel);
            SetInitSetting(Network_Port, ProtocolConstants.DefaultPort);
            SetInitSetting(Network_Encryption, true);
            SetInitSetting(Receive_QuickSave, (int)ReceiveManager.QuickSaveMode.Off);
            SetInitSetting(Receive_AutoFinish, false);
            SetInitSetting(Receive_VerifyChecksums, true);
            SetInitSetting(Lab_UseInternalExplorer, "False");

            int defaultsVersion;
            int.TryParse(GetSettingContentAsString(Device_DefaultsVersion) ?? "", out defaultsVersion);
            if (defaultsVersion < 2)
            {
                var currentAlias = GetSettingContentAsString(Network_DeviceName);
                if (string.IsNullOrWhiteSpace(currentAlias) || currentAlias == legacyDeviceName)
                    SetSetting(Network_DeviceName, defaultDeviceName);
                var currentModel = GetSettingContentAsString(Network_DeviceModel);
                if (string.IsNullOrWhiteSpace(currentModel) || currentModel == legacyDeviceModel)
                    SetSetting(Network_DeviceModel, defaultDeviceModel);
                SetSetting(Device_DefaultsVersion, 2);
            }

            int quickSave;
            if (int.TryParse(GetSettingContentAsString(Receive_QuickSave), out quickSave) &&
                Enum.IsDefined(typeof(ReceiveManager.QuickSaveMode), quickSave))
            {
                ReceiveManager.QuickSave = (ReceiveManager.QuickSaveMode)quickSave;
            }
        }

        public static void SetSetting(string key, object value)
        {
            EnsureInitialized();
            UserSettings.Values[key] = value;
        }

        private static void SetInitSetting(string key, object value)
        {
            if (UserSettings.Values.ContainsKey(key))
                return;
            UserSettings.Values.Add(key, value);
        }

        public static object GetSettingContent(string key)
        {
            EnsureInitialized();
            object value;
            return UserSettings.Values.TryGetValue(key, out value) ? value : null;
        }

        public static string GetSettingContentAsString(string key)
        {
            var value = GetSettingContent(key);
            return value == null ? null : value.ToString();
        }

        public static bool GetBoolSetting(string key, bool defaultValue)
        {
            var raw = GetSettingContent(key);
            if (raw is bool)
                return (bool)raw;
            bool parsed;
            return raw != null && bool.TryParse(raw.ToString(), out parsed) ? parsed : defaultValue;
        }

        private static void EnsureInitialized()
        {
            if (UserSettings == null)
                InitUserSettings();
        }
    }
}
