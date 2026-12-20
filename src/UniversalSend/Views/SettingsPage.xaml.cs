using System;
using System.Collections.Generic;
using UniversalSend.Controls;
using UniversalSend.Controls.SettingControls;
using UniversalSend.Models;
using UniversalSend.Models.Data;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace UniversalSend.Views
{
    public sealed partial class SettingsPage : Page
    {
        private bool _controlsInitialized;

        public SettingsPage()
        {
            InitializeComponent();
            PageHeader.Margin = UIManager.RootElementMargin;
            RootStackPanel.Margin = UIManager.RootElementMarginWithoutTop;
        }

        private void InitControls()
        {
            InitNetworkControls();
            InitReceiveControls();
            InitLabControls();
        }

        private void InitReceiveControls()
        {
            ReceiveSettingsStackPanel.Children.Add(new SettingsItemControl(
                LocalizeManager.GetLocalizedString("SettingsPage_Receive_SaveToFolder_Header"),
                new SaveLocationSettingControl()));
            ReceiveSettingsStackPanel.Children.Add(new SettingsItemControl(
                LocalizeManager.GetLocalizedString("SettingsPage_Receive_RequirePin_Header"),
                new PinSettingsControl()));
            ReceiveSettingsStackPanel.Children.Add(new SettingsItemControl(
                LocalizeManager.GetLocalizedString("SettingsPage_Receive_AutoFinish_Header"),
                new ToggleSwitchSettingsControl(Settings.Receive_AutoFinish)));

            var verifyChecksumsToggle = new ToggleSwitchSettingsControl(Settings.Receive_VerifyChecksums);
            verifyChecksumsToggle.Toggled += async (sender, enabled) =>
            {
                if (!LocalSendRuntime.IsRunning)
                    return;
                try
                {
                    await LocalSendRuntime.RestartAsync();
                }
                catch (Exception ex)
                {
                    RuntimeLog.Write("Restart after checksum setting change failed: " +
                                     ex.GetType().Name + ": " + ex.Message);
                }
            };
            ReceiveSettingsStackPanel.Children.Add(new SettingsItemControl(
                LocalizeManager.GetLocalizedString("SettingsPage_Receive_VerifyChecksums_Header"),
                verifyChecksumsToggle));
        }

        private void InitNetworkControls()
        {
            var selectionDisplayName = new Dictionary<int, string>
            {
                { (int)DeviceManager.DeviceType.mobile, LocalizeManager.GetLocalizedString("SettingsPage_Network_DeviceType_Mobile") },
                { (int)DeviceManager.DeviceType.desktop, LocalizeManager.GetLocalizedString("SettingsPage_Network_DeviceType_Desktop") },
                { (int)DeviceManager.DeviceType.web, LocalizeManager.GetLocalizedString("SettingsPage_Network_DeviceType_Web") },
                { (int)DeviceManager.DeviceType.headless, LocalizeManager.GetLocalizedString("SettingsPage_Network_DeviceType_Headless") },
                { (int)DeviceManager.DeviceType.server, LocalizeManager.GetLocalizedString("SettingsPage_Network_DeviceType_Server") },
            };

            NetworkSettingsStackPanel.Children.Add(new SettingsItemControl(
                LocalizeManager.GetLocalizedString("Settings_Network_Server"), new ServerManageControl()));
            NetworkSettingsStackPanel.Children.Add(new SettingsItemControl(
                LocalizeManager.GetLocalizedString("Settings_Network_DeviceName"),
                new TextSettingControl(Settings.Network_DeviceName)));
            NetworkSettingsStackPanel.Children.Add(new SettingsItemControl(
                LocalizeManager.GetLocalizedString("Settings_Network_DeviceType"),
                new ComboSettingsControl(Settings.Network_DeviceType, typeof(DeviceManager.DeviceType), selectionDisplayName)));
            NetworkSettingsStackPanel.Children.Add(new SettingsItemControl(
                LocalizeManager.GetLocalizedString("Settings_Network_DeviceModel"),
                new TextSettingControl(Settings.Network_DeviceModel)));
            NetworkSettingsStackPanel.Children.Add(new SettingsItemControl(
                LocalizeManager.GetLocalizedString("Settings_Network_Port"),
                new NumberSettingControl(Settings.Network_Port, 1, 65535)));

            var encryptionToggle = new ToggleSwitchSettingsControl(Settings.Network_Encryption);
            encryptionToggle.Toggled += async (sender, enabled) =>
            {
                try
                {
                    await LocalSendRuntime.RestartAsync();
                }
                catch (Exception ex)
                {
                    RuntimeLog.Write("Restart after encryption change failed: " + ex.GetType().Name + ": " + ex.Message);
                }
            };
            NetworkSettingsStackPanel.Children.Add(new SettingsItemControl(
                LocalizeManager.GetLocalizedString("Settings_Network_Encryption"), encryptionToggle));
        }

        private void InitLabControls()
        {
            LabSettingsStackPanel.Children.Add(new SettingsItemControl(
                LocalizeManager.GetLocalizedString("SettingsPage_Lab_UseInternalExplorer"),
                new ToggleSwitchSettingsControl(Settings.Lab_UseInternalExplorer)));
        }

        private void Page_Loaded(object sender, RoutedEventArgs e)
        {
            if (_controlsInitialized)
                return;
            _controlsInitialized = true;
            InitControls();
        }
    }
}
