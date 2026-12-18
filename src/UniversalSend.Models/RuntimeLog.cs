using System;
using System.Globalization;
using System.IO;
using Windows.Storage;

namespace UniversalSend.Models
{
    /// <summary>Small on-device diagnostic log (LocalFolder\runtime.log). Never log tokens, PINs, or keys.</summary>
    public static class RuntimeLog
    {
        private const long MaxLogBytes = 512 * 1024;
        private static readonly object Gate = new object();
        private static string _path;

        public static void Write(string message)
        {
            try
            {
                lock (Gate)
                {
                    if (_path == null)
                        _path = Path.Combine(ApplicationData.Current.LocalFolder.Path, "runtime.log");
                    var info = new FileInfo(_path);
                    if (info.Exists && info.Length >= MaxLogBytes)
                    {
                        var previous = _path + ".old";
                        try
                        {
                            if (File.Exists(previous))
                                File.Delete(previous);
                            File.Move(_path, previous);
                        }
                        catch
                        {
                            // Keep appending to the current log if it cannot be rotated right now.
                        }
                    }
                    File.AppendAllText(_path,
                        DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff ", CultureInfo.InvariantCulture) +
                        message + "\r\n");
                }
            }
            catch
            {
                // Diagnostics must never break the protocol path.
            }
        }
    }
}
