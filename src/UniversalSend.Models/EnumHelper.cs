using System;
using System.ComponentModel;
using System.Reflection;
using UniversalSend.Models.Tasks;
using Windows.ApplicationModel.Resources;
using Windows.UI.Xaml.Data;

namespace UniversalSend.Models
{
    public class EnumDescriptionConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, string language)
        {
            var enumValue = value as Enum;
            if (enumValue != null)
            {
                if (value is SendTask.SendTaskStates || value is ReceiveTask.ReceiveTaskStates)
                {
                    try
                    {
                        var localized = ResourceLoader.GetForViewIndependentUse().GetString("TaskState_" + enumValue);
                        if (!string.IsNullOrEmpty(localized))
                            return localized;
                    }
                    catch { }
                }
                var members = value.GetType().GetMember(enumValue.ToString());
                if (members != null && members.Length > 0)
                {
                    var attributes = members[0].GetCustomAttributes(typeof(DescriptionAttribute), false);
                    if (attributes != null)
                    {
                        foreach (var attribute in attributes)
                            return ((DescriptionAttribute)attribute).Description;
                    }
                }
                return enumValue.ToString();
            }
            return value == null ? "" : value.ToString();
        }

        public object ConvertBack(object value, Type targetType, object parameter, string language)
        {
            throw new NotSupportedException();
        }
    }
}
