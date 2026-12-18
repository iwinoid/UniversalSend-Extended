using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using UniversalSend.Models.Data;
using Windows.Storage;
using Windows.Storage.AccessCache;

namespace UniversalSend.Models
{
    public class History
    {
        public History(UniversalSendFile file, string futureAccessListToken, Device device)
        {
            File = file;
            FutureAccessListToken = futureAccessListToken;
            Device = device;
        }

        public UniversalSendFile File { get; set; }

        public string FutureAccessListToken { get; set; }

        public Device Device { get; set; }

        public DateTime DateTime { get; set; } = DateTime.Now;
    }

    public static class HistoryManager
    {
        private const int MaxEntries = 200;
        private const string FileName = "history.json";
        private static readonly object Gate = new object();
        private static List<History> _histories = new List<History>();

        /// <summary>Returns a snapshot so UI code never enumerates the list while a receive is saving history.</summary>
        public static List<History> GetHistoriesSnapshot()
        {
            lock (Gate)
            {
                return new List<History>(_histories);
            }
        }

        public static void InitHistoriesList()
        {
            lock (Gate)
            {
                var loaded = LoadLocked();
                if (loaded == null)
                {
                    loaded = LoadLegacySettingLocked();
                    if (loaded != null)
                    {
                        _histories = loaded;
                        TrimLocked();
                        SaveLocked();
                        return;
                    }
                    loaded = new List<History>();
                }
                _histories = loaded;
            }
        }

        public static void AddHistoriesList(History history)
        {
            if (history == null)
                return;
            lock (Gate)
            {
                _histories.Add(history);
                TrimLocked();
                SaveLocked();
            }
        }

        public static bool Remove(History history)
        {
            if (history == null)
                return false;
            lock (Gate)
            {
                if (!_histories.Remove(history))
                    return false;
                ReleaseToken(history);
                SaveLocked();
                return true;
            }
        }

        public static void Clear()
        {
            lock (Gate)
            {
                foreach (var history in _histories)
                    ReleaseToken(history);
                _histories.Clear();
                SaveLocked();
            }
        }

        public static void SaveHistoriesList()
        {
            lock (Gate)
            {
                SaveLocked();
            }
        }

        private static string FilePath
        {
            get { return Path.Combine(ApplicationData.Current.LocalFolder.Path, FileName); }
        }

        private static List<History> LoadLocked()
        {
            try
            {
                if (!File.Exists(FilePath))
                    return null;
                var json = File.ReadAllText(FilePath, Encoding.UTF8);
                return JsonConvert.DeserializeObject<List<History>>(json) ?? new List<History>();
            }
            catch (Exception ex)
            {
                RuntimeLog.Write("History load failed: " + ex.GetType().Name + ": " + ex.Message);
                return new List<History>();
            }
        }

        private static List<History> LoadLegacySettingLocked()
        {
            try
            {
                var json = Settings.GetSettingContentAsString(Settings.Receive_Histories);
                if (string.IsNullOrEmpty(json))
                    return null;
                return JsonConvert.DeserializeObject<List<History>>(json) ?? new List<History>();
            }
            catch (Exception ex)
            {
                RuntimeLog.Write("Legacy history load failed: " + ex.GetType().Name + ": " + ex.Message);
                return null;
            }
        }

        private static void TrimLocked()
        {
            while (_histories.Count > MaxEntries)
            {
                var oldest = _histories[0];
                _histories.RemoveAt(0);
                ReleaseToken(oldest);
            }
        }

        private static void SaveLocked()
        {
            try
            {
                File.WriteAllText(FilePath, JsonConvert.SerializeObject(_histories), new UTF8Encoding(false));
            }
            catch (Exception ex)
            {
                RuntimeLog.Write("History save failed: " + ex.GetType().Name + ": " + ex.Message);
            }
        }

        private static void ReleaseToken(History history)
        {
            if (history == null || string.IsNullOrEmpty(history.FutureAccessListToken))
                return;
            try { StorageApplicationPermissions.FutureAccessList.Remove(history.FutureAccessListToken); } catch { }
        }
    }
}
