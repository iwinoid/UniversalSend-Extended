using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography.X509Certificates;
using System.Threading;
using System.Threading.Tasks;
using UniversalSend.Models.Protocol;
using Windows.Security.Cryptography;
using Windows.Security.Cryptography.Certificates;
using Windows.Storage;

namespace UniversalSend.Models.Tls
{
    /// <summary>
    /// Persistent per-device TLS identity. The PFX (RSA-2048, self-signed) is stored in the app's
    /// LocalFolder and reused for both the SslStream server and the WinRT client certificate.
    /// No private key is embedded in the package or logs.
    /// </summary>
    internal static class TlsDeviceContext
    {
        private const string IdentityFileName = "tls-identity-v1.pfx";
        private const string WinRtFriendlyName = "UniversalSend LocalSend Identity";
        private static readonly SemaphoreSlim Gate = new SemaphoreSlim(1, 1);
        private static bool _loaded;
        private static string _fingerprint;
        private static X509Certificate2 _serverCertificate;
        private static Certificate _winRtCertificate;

        public static string Fingerprint { get { return _fingerprint; } }
        public static X509Certificate2 ServerCertificate { get { return _serverCertificate; } }
        public static Certificate WinRtCertificate { get { return _winRtCertificate; } }

        public static async Task EnsureLoadedAsync()
        {
            if (_loaded)
                return;
            await Gate.WaitAsync().ConfigureAwait(false);
            try
            {
                if (_loaded)
                    return;
                await LoadCoreAsync().ConfigureAwait(false);
                _loaded = true;
            }
            finally
            {
                Gate.Release();
            }
        }

        private static async Task LoadCoreAsync()
        {
            byte[] pfx = null;
            StorageFile existingFile = null;
            try
            {
                var item = await ApplicationData.Current.LocalFolder.TryGetItemAsync(IdentityFileName).AsTask()
                    .ConfigureAwait(false);
                existingFile = item as StorageFile;
                if (existingFile != null)
                    pfx = await ReadBytesAsync(existingFile).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                RuntimeLog.Write("TLS identity read failed: " + ex.GetType().Name + ": " + ex.Message);
                throw new InvalidOperationException("TLS identity exists but could not be read; it was not replaced.", ex);
            }

            X509Certificate2 certificate = null;
            string fingerprint = null;
            if (pfx != null)
            {
                try
                {
                    certificate = new X509Certificate2(pfx, UniversalSendTlsIdentity.PfxPassword,
                        X509KeyStorageFlags.UserKeySet | X509KeyStorageFlags.PersistKeySet |
                        X509KeyStorageFlags.Exportable);
                    if (certificate.HasPrivateKey)
                        fingerprint = ProtocolCrypto.CertificateFingerprint(certificate.RawData);
                    else
                        certificate = null;
                }
                catch (Exception ex)
                {
                    RuntimeLog.Write("TLS identity load failed: " + ex.GetType().Name + ": " + ex.Message);
                    certificate = null;
                }
            }

            if (existingFile != null && certificate == null)
            {
                string backupName;
                try
                {
                    var stamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
                    await existingFile.RenameAsync("tls-identity-v1.corrupt-" + stamp + ".pfx",
                        NameCollisionOption.GenerateUniqueName).AsTask().ConfigureAwait(false);
                    backupName = existingFile.Name;
                }
                catch (Exception ex)
                {
                    RuntimeLog.Write("TLS identity backup failed: " + ex.GetType().Name + ": " + ex.Message);
                    throw new InvalidOperationException("Invalid TLS identity could not be backed up; it was not replaced.", ex);
                }
                RuntimeLog.Write("TLS identity invalid; backup=" + backupName + "; generating a replacement identity");
                pfx = null;
            }

            if (certificate == null)
            {
                var generated = await Task.Run(() => UniversalSendTlsIdentity.Create()).ConfigureAwait(false);
                pfx = generated.Pfx;
                certificate = new X509Certificate2(pfx, UniversalSendTlsIdentity.PfxPassword,
                    X509KeyStorageFlags.UserKeySet | X509KeyStorageFlags.PersistKeySet |
                    X509KeyStorageFlags.Exportable);
                if (!certificate.HasPrivateKey)
                    throw new InvalidOperationException("Generated TLS identity has no private key.");
                fingerprint = generated.Fingerprint;
                await PersistIdentityAsync(pfx).ConfigureAwait(false);
            }

            var winRtCertificate = await FindOrImportClientCertificateAsync(pfx, fingerprint).ConfigureAwait(false);
            _serverCertificate = certificate;
            _winRtCertificate = winRtCertificate;
            _fingerprint = fingerprint;
            if (Settings.UserSettings != null)
                Settings.SetSetting(Settings.Device_TlsFingerprint, fingerprint);
        }

        private static async Task<byte[]> ReadBytesAsync(StorageFile file)
        {
            var buffer = await FileIO.ReadBufferAsync(file).AsTask().ConfigureAwait(false);
            byte[] bytes;
            CryptographicBuffer.CopyToByteArray(buffer, out bytes);
            return bytes;
        }

        private static async Task PersistIdentityAsync(byte[] pfx)
        {
            var folder = ApplicationData.Current.LocalFolder;
            var tempName = IdentityFileName + ".new-" + Guid.NewGuid().ToString("N");
            var temp = await folder.CreateFileAsync(tempName, CreationCollisionOption.FailIfExists)
                .AsTask().ConfigureAwait(false);
            try
            {
                await FileIO.WriteBytesAsync(temp, pfx).AsTask().ConfigureAwait(false);
                var readBack = await ReadBytesAsync(temp).ConfigureAwait(false);
                if (readBack.Length != pfx.Length)
                    throw new IOException("TLS identity verification failed after writing.");
                for (var i = 0; i < pfx.Length; i++)
                {
                    if (readBack[i] != pfx[i])
                        throw new IOException("TLS identity verification failed after writing.");
                }
                await temp.MoveAsync(folder, IdentityFileName, NameCollisionOption.ReplaceExisting)
                    .AsTask().ConfigureAwait(false);
            }
            catch
            {
                try { await temp.DeleteAsync(StorageDeleteOption.PermanentDelete).AsTask().ConfigureAwait(false); } catch { }
                throw;
            }
        }

        private static async Task<Certificate> FindOrImportClientCertificateAsync(byte[] pfx, string fingerprint)
        {
            var query = new CertificateQuery { FriendlyName = WinRtFriendlyName };
            var found = await CertificateStores.FindAllAsync(query).AsTask().ConfigureAwait(false);
            var existing = FindMatching(found, fingerprint);
            if (existing != null)
                return existing;

            await CertificateEnrollmentManager.ImportPfxDataAsync(
                Convert.ToBase64String(pfx), UniversalSendTlsIdentity.PfxPassword,
                ExportOption.NotExportable, KeyProtectionLevel.NoConsent, InstallOptions.None,
                WinRtFriendlyName).AsTask().ConfigureAwait(false);
            found = await CertificateStores.FindAllAsync(query).AsTask().ConfigureAwait(false);
            var imported = FindMatching(found, fingerprint);
            if (imported == null)
                throw new InvalidOperationException("TLS client certificate was not imported into the certificate store.");
            return imported;
        }

        private static Certificate FindMatching(IEnumerable<Certificate> certificates, string fingerprint)
        {
            if (certificates == null)
                return null;
            foreach (var candidate in certificates)
            {
                try
                {
                    byte[] raw;
                    CryptographicBuffer.CopyToByteArray(candidate.GetCertificateBlob(), out raw);
                    if (string.Equals(ProtocolCrypto.CertificateFingerprint(raw), fingerprint,
                            StringComparison.OrdinalIgnoreCase))
                        return candidate;
                }
                catch
                {
                    // Keep looking; a stale unrelated certificate with the same friendly name is harmless.
                }
            }
            return null;
        }
    }
}
