using System;
using System.Globalization;
using System.IO;
using System.Net;
using Windows.ApplicationModel.Resources;
using Windows.UI.Xaml.Data;

namespace UniversalSend.Models
{
    public static class StringHelper
    {
        public static bool IsValidFileName(string fileName)
        {
            return !string.IsNullOrEmpty(fileName) &&
                   fileName.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;
        }

        public static bool IsIpaddr(string value)
        {
            IPAddress address;
            return !string.IsNullOrEmpty(value) && IPAddress.TryParse(value, out address);
        }

        private static readonly string[] Units = { "B", "KB", "MB", "GB", "TB" };

        public static string GetByteUnit(long byteNum)
        {
            var unitIndex = 0;
            double value = Math.Max(0, byteNum);
            while (value >= 1024 && unitIndex < Units.Length - 1)
            {
                value /= 1024;
                unitIndex++;
            }
            return value.ToString("0.00", CultureInfo.InvariantCulture) + Units[unitIndex];
        }
    }

    public class HistoryStringConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, string language)
        {
            var history = value as History;
            if (history == null)
                return value == null ? "" : value.ToString();
            var deviceAlias = ResourceLoader.GetForViewIndependentUse().GetString("Common_UnknownDevice");
            if (string.IsNullOrEmpty(deviceAlias))
                deviceAlias = "Unknown device";
            if (history.Device != null && !string.IsNullOrEmpty(history.Device.Alias))
                deviceAlias = history.Device.Alias;
            var size = history.File == null ? 0 : history.File.Size;
            return history.DateTime.ToString("yyyy-MM-dd HH:mm") + " - " +
                   StringHelper.GetByteUnit(size) + " - " + deviceAlias;
        }

        public object ConvertBack(object value, Type targetType, object parameter, string language)
        {
            throw new NotSupportedException();
        }
    }
}
