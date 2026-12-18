using System;
using System.Collections.Generic;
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
            try
            {
                var item = await ApplicationData.Current.LocalFolder.TryGetItemAsync(IdentityFileName).AsTask()
                    .ConfigureAwait(false);
                var file = item as StorageFile;
                if (file != null)
                    pfx = await ReadBytesAsync(file).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                RuntimeLog.Write("TLS identity read failed: " + ex.GetType().Name + ": " + ex.Message);
                pfx = null;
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
                var file = await ApplicationData.Current.LocalFolder.CreateFileAsync(IdentityFileName,
                    CreationCollisionOption.ReplaceExisting).AsTask().ConfigureAwait(false);
                await FileIO.WriteBytesAsync(file, pfx).AsTask().ConfigureAwait(false);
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
