using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace UniversalSend.Models
{
    public class Favorite
    {
        public Favorite(string deviceName, string ipAddr, long port, string fingerprint = null)
        {
            DeviceName = deviceName;
            IPAddr = ipAddr;
            Port = port;
            Fingerprint = fingerprint ?? "";
        }

        public string DeviceName { get; set; }
        public string IPAddr { get; set; }
        public long Port { get; set; }
        public string Fingerprint { get; set; }
    }

    public static class FavoriteManager
    {
        private static readonly object Gate = new object();

        /// <summary>UI binds to this list; background code should use <see cref="GetSnapshot"/>.</summary>
        public static List<Favorite> Favorites { get; } = new List<Favorite>();

        public static List<Favorite> GetSnapshot()
        {
            lock (Gate)
            {
                return new List<Favorite>(Favorites);
            }
        }

        public static void InitFavoritesData()
        {
            lock (Gate)
            {
                try
                {
                    var json = Settings.GetSettingContentAsString(Settings.Favorite_Favorites);
                    if (string.IsNullOrEmpty(json))
                        return;
                    var loaded = JsonConvert.DeserializeObject<List<Favorite>>(json);
                    if (loaded == null)
                        return;
                    Favorites.Clear();
                    Favorites.AddRange(loaded);
                }
                catch (Exception ex)
                {
                    RuntimeLog.Write("Favorites load failed: " + ex.GetType().Name + ": " + ex.Message);
                }
            }
        }

        public static void AddFavorite(Favorite favorite)
        {
            if (favorite == null)
                return;
            lock (Gate)
            {
                Favorites.Add(favorite);
                SaveLocked();
            }
        }

        public static bool RemoveFavorite(Favorite favorite)
        {
            if (favorite == null)
                return false;
            lock (Gate)
            {
                if (!Favorites.Remove(favorite))
                    return false;
                SaveLocked();
                return true;
            }
        }

        public static void UpdateFavorite(Favorite favorite, string deviceName, string ipAddr, long port,
            string fingerprint = null)
        {
            if (favorite == null)
                return;
            lock (Gate)
            {
                var addressChanged = !string.Equals(favorite.IPAddr, ipAddr, StringComparison.OrdinalIgnoreCase) ||
                                     favorite.Port != port;
                favorite.DeviceName = deviceName;
                favorite.IPAddr = ipAddr;
                favorite.Port = port;
                if (!string.IsNullOrWhiteSpace(fingerprint))
                    favorite.Fingerprint = fingerprint;
                else if (addressChanged)
                    favorite.Fingerprint = "";
                SaveLocked();
            }
        }

        public static void RememberFingerprint(Favorite favorite, string fingerprint)
        {
            if (favorite == null || string.IsNullOrWhiteSpace(fingerprint))
                return;
            lock (Gate)
            {
                if (string.Equals(favorite.Fingerprint, fingerprint, StringComparison.OrdinalIgnoreCase))
                    return;
                favorite.Fingerprint = fingerprint;
                SaveLocked();
            }
        }

        public static void SaveFavoritesData()
        {
            lock (Gate)
            {
                SaveLocked();
            }
        }

        private static void SaveLocked()
        {
            try
            {
                Settings.SetSetting(Settings.Favorite_Favorites, JsonConvert.SerializeObject(Favorites));
            }
            catch (Exception ex)
            {
                RuntimeLog.Write("Favorites save failed: " + ex.GetType().Name + ": " + ex.Message);
            }
        }
    }
}
