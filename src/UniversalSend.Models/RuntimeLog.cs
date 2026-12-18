using System;
using System.IO;
using Windows.Storage;

namespace UniversalSend.Models
{
    /// <summary>Small on-device diagnostic log (LocalFolder\runtime.log). Never log tokens, PINs, or keys.</summary>
    public static class RuntimeLog
    {
        private static readonly object Gate = new object();

        public static void Write(string message)
        {
            try
            {
                var path = Path.Combine(ApplicationData.Current.LocalFolder.Path, "runtime.log");
                lock (Gate)
                {
                    File.AppendAllText(path, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff ") + message + "\r\n");
                }
            }
            catch
            {
                // Diagnostics must never break the protocol path.
            }
        }
    }
}
