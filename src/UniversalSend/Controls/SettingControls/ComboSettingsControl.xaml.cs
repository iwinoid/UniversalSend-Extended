using System;
using System.Collections.Generic;
using UniversalSend.Models;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace UniversalSend.Controls.SettingControls
{
    public sealed partial class ComboSettingsControl : UserControl
    {
        private readonly string _key;
        private readonly Dictionary<int, string> _selectionDisplayName;
        private readonly Type _enumType;
        private bool _loading;

        public ComboSettingsControl(string key, Type enumType, Dictionary<int, string> selectionDisplayName)
        {
            InitializeComponent();
            _key = key;
            _enumType = enumType;
            _selectionDisplayName = selectionDisplayName;
        }

        private void UserControl_Loaded(object sender, RoutedEventArgs e)
        {
            _loading = true;
            var names = Enum.GetNames(_enumType);
            var values = Enum.GetValues(_enumType);
            var items = new List<SelectionItem>();
            for (var index = 0; index < names.Length; index++)
            {
                var number = Convert.ToInt32(values.GetValue(index));
                string displayName;
                if (!_selectionDisplayName.TryGetValue(number, out displayName))
                    displayName = names[index];
                items.Add(new SelectionItem(number, displayName, names[index]));
            }
            MainComboBox.ItemsSource = items;

            var setting = Settings.GetSettingContentAsString(_key);
            if (!string.IsNullOrEmpty(setting))
                MainComboBox.SelectedIndex = items.FindIndex(item => item.Name == setting);
            else
            {
                MainComboBox.PlaceholderText = LocalizeManager.GetLocalizedString("Common_Unavailable");
                MainComboBox.IsEnabled = false;
            }
            _loading = false;
        }

        private void MainComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading)
                return;
            var selected = MainComboBox.SelectedItem as SelectionItem;
            if (selected != null)
                Settings.SetSetting(_key, Enum.GetName(_enumType, selected.ConstNumber));
        }

        private sealed class SelectionItem
        {
            public SelectionItem(int constNumber, string displayName, string name)
            {
                ConstNumber = constNumber;
                DisplayName = displayName;
                Name = name;
            }

            public int ConstNumber { get; set; }
            public string DisplayName { get; set; }
            public string Name { get; set; }
        }
    }
}
