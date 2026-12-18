using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using UniversalSend.Models.Protocol;

namespace UniversalSend.Models.Tls
{
    /// <summary>Dispatches plain HTTP to the shared protocol client and HTTPS to the WinRT TLS client.</summary>
    internal sealed class UwpLocalSendV2Client : ILocalSendV2Client
    {
        private readonly LocalSendV2Client _http = LocalSendV2Client.CreateDefault();
        private readonly WinRtLocalSendV2Client _https = new WinRtLocalSendV2Client();

        private static bool IsHttps(LocalSendPeer peer)
        {
            return peer != null && string.Equals(peer.Protocol, "https", StringComparison.OrdinalIgnoreCase);
        }

        public Task<DeviceInfoDto> RegisterAsync(LocalSendPeer peer, RegisterRequestDto localInfo,
            CancellationToken cancellationToken = default(CancellationToken))
        {
            return IsHttps(peer)
                ? _https.RegisterAsync(peer, localInfo, cancellationToken)
                : _http.RegisterAsync(peer, localInfo, cancellationToken);
        }

        public Task<DeviceInfoDto> GetInfoAsync(LocalSendPeer peer,
            CancellationToken cancellationToken = default(CancellationToken))
        {
            return IsHttps(peer)
                ? _https.GetInfoAsync(peer, cancellationToken)
                : _http.GetInfoAsync(peer, cancellationToken);
        }

        public Task<PrepareUploadResponseDto> PrepareUploadAsync(LocalSendPeer peer,
            PrepareUploadRequestDto uploadRequest, string pin = null,
            CancellationToken cancellationToken = default(CancellationToken))
        {
            return IsHttps(peer)
                ? _https.PrepareUploadAsync(peer, uploadRequest, pin, cancellationToken)
                : _http.PrepareUploadAsync(peer, uploadRequest, pin, cancellationToken);
        }

        public Task UploadAsync(LocalSendPeer peer, string sessionId, string fileId, string token, Stream content,
            long contentLength, IProgress<long> progress = null,
            CancellationToken cancellationToken = default(CancellationToken))
        {
            return IsHttps(peer)
                ? _https.UploadAsync(peer, sessionId, fileId, token, content, contentLength, progress, cancellationToken)
                : _http.UploadAsync(peer, sessionId, fileId, token, content, contentLength, progress, cancellationToken);
        }

        public Task CancelAsync(LocalSendPeer peer, string sessionId,
            CancellationToken cancellationToken = default(CancellationToken))
        {
            return IsHttps(peer)
                ? _https.CancelAsync(peer, sessionId, cancellationToken)
                : _http.CancelAsync(peer, sessionId, cancellationToken);
        }
    }
}
