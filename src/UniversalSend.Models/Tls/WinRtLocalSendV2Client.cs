using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using UniversalSend.Models.Protocol;
using Windows.Security.Cryptography;
using Windows.Security.Cryptography.Certificates;
using Windows.Storage.Streams;
using Windows.Web.Http;
using Windows.Web.Http.Filters;
using Windows.Web.Http.Headers;

namespace UniversalSend.Models.Tls
{
    /// <summary>
    /// HTTPS sender for Windows 10 Mobile. SslStream client mode crashes in .NET Native 1.7,
    /// so TLS client calls use WinRT HttpClient with explicit certificate fingerprint validation
    /// and a client certificate imported into the app certificate store.
    /// </summary>
    internal sealed class WinRtLocalSendV2Client : ILocalSendV2Client
    {
        public async Task<DeviceInfoDto> RegisterAsync(LocalSendPeer peer, RegisterRequestDto localInfo,
            CancellationToken cancellationToken = default(CancellationToken))
        {
            if (localInfo == null)
                throw new ArgumentNullException(nameof(localInfo));
            RequireHttpsPeer(peer, allowUnpinned: true);
            var uri = LocalSendV2Client.BuildApiUri("https", peer.Host, peer.Port, "register", null);
            using (var request = CreateJsonPost(uri, localInfo))
            using (var response = await SendAsync(peer, request, cancellationToken, allowUnpinned: true).ConfigureAwait(false))
            {
                if ((int)response.StatusCode != 200)
                    throw await ReadErrorAsync(response).ConfigureAwait(false);
                return await ReadJsonAsync<DeviceInfoDto>(response).ConfigureAwait(false);
            }
        }

        public async Task<DeviceInfoDto> GetInfoAsync(LocalSendPeer peer,
            CancellationToken cancellationToken = default(CancellationToken))
        {
            RequireHttpsPeer(peer, allowUnpinned: true);
            var uri = LocalSendV2Client.BuildApiUri("https", peer.Host, peer.Port, "info", null);
            using (var request = new HttpRequestMessage(HttpMethod.Get, uri))
            using (var response = await SendAsync(peer, request, cancellationToken, allowUnpinned: true).ConfigureAwait(false))
            {
                if ((int)response.StatusCode != 200)
                    throw await ReadErrorAsync(response).ConfigureAwait(false);
                return await ReadJsonAsync<DeviceInfoDto>(response).ConfigureAwait(false);
            }
        }

        public async Task<PrepareUploadResponseDto> PrepareUploadAsync(LocalSendPeer peer,
            PrepareUploadRequestDto uploadRequest, string pin = null,
            CancellationToken cancellationToken = default(CancellationToken))
        {
            if (uploadRequest == null)
                throw new ArgumentNullException(nameof(uploadRequest));
            RequireHttpsPeer(peer, allowUnpinned: false);
            var query = pin == null
                ? null
                : new[] { new KeyValuePair<string, string>("pin", pin) };
            var uri = LocalSendV2Client.BuildApiUri("https", peer.Host, peer.Port, "prepare-upload", query);
            using (var request = CreateJsonPost(uri, uploadRequest))
            using (var response = await SendAsync(peer, request, cancellationToken, allowUnpinned: false).ConfigureAwait(false))
            {
                var status = (int)response.StatusCode;
                if (status == 204)
                    return null;
                if (status != 200)
                    throw await ReadErrorAsync(response).ConfigureAwait(false);
                return await ReadJsonAsync<PrepareUploadResponseDto>(response).ConfigureAwait(false);
            }
        }

        public async Task UploadAsync(LocalSendPeer peer, string sessionId, string fileId, string token,
            Stream content, long contentLength, IProgress<long> progress = null,
            CancellationToken cancellationToken = default(CancellationToken))
        {
            if (content == null)
                throw new ArgumentNullException(nameof(content));
            if (contentLength < 0)
                throw new ArgumentOutOfRangeException(nameof(contentLength));
            if (string.IsNullOrEmpty(sessionId) || string.IsNullOrEmpty(fileId) || string.IsNullOrEmpty(token))
                throw new ArgumentException("sessionId, fileId and token are required");
            RequireHttpsPeer(peer, allowUnpinned: false);
            var query = new[]
            {
                new KeyValuePair<string, string>("sessionId", sessionId),
                new KeyValuePair<string, string>("fileId", fileId),
                new KeyValuePair<string, string>("token", token),
            };
            var uri = LocalSendV2Client.BuildApiUri("https", peer.Host, peer.Port, "upload", query);
            using (var tracked = new ProgressReadStream(content, progress))
            using (var input = tracked.AsInputStream())
            using (var streamContent = new HttpStreamContent(input))
            {
                streamContent.Headers.ContentType = new HttpMediaTypeHeaderValue("application/octet-stream");
                streamContent.Headers.ContentLength = (ulong)contentLength;
                using (var request = new HttpRequestMessage(HttpMethod.Post, uri) { Content = streamContent })
                using (var response = await SendAsync(peer, request, cancellationToken, allowUnpinned: false).ConfigureAwait(false))
                {
                    if ((int)response.StatusCode != 200)
                        throw await ReadErrorAsync(response).ConfigureAwait(false);
                }
            }
        }

        public async Task CancelAsync(LocalSendPeer peer, string sessionId,
            CancellationToken cancellationToken = default(CancellationToken))
        {
            if (string.IsNullOrEmpty(sessionId))
                throw new ArgumentException("sessionId is required", nameof(sessionId));
            RequireHttpsPeer(peer, allowUnpinned: false);
            var query = new[] { new KeyValuePair<string, string>("sessionId", sessionId) };
            var uri = LocalSendV2Client.BuildApiUri("https", peer.Host, peer.Port, "cancel", query);
            using (var request = new HttpRequestMessage(HttpMethod.Post, uri))
            using (var response = await SendAsync(peer, request, cancellationToken, allowUnpinned: false).ConfigureAwait(false))
            {
                if ((int)response.StatusCode != 200)
                    throw await ReadErrorAsync(response).ConfigureAwait(false);
            }
        }

        private static void RequireHttpsPeer(LocalSendPeer peer, bool allowUnpinned)
        {
            if (peer == null)
                throw new ArgumentNullException(nameof(peer));
            if (!string.Equals(peer.Protocol, "https", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("HTTPS client requires an https peer", nameof(peer));
            if (!allowUnpinned && string.IsNullOrWhiteSpace(peer.Fingerprint))
                throw new LocalSendException(LocalSendException.NetworkErrorCode,
                    "HTTPS peer certificate fingerprint is not pinned");
        }

        private static HttpRequestMessage CreateJsonPost(Uri uri, object body)
        {
            var json = ProtocolJson.Serialize(body);
            return new HttpRequestMessage(HttpMethod.Post, uri)
            {
                Content = new HttpStringContent(json, Windows.Storage.Streams.UnicodeEncoding.Utf8, "application/json"),
            };
        }

        private static async Task<HttpResponseMessage> SendAsync(LocalSendPeer peer, HttpRequestMessage request,
            CancellationToken cancellationToken, bool allowUnpinned)
        {
            try
            {
                await TlsDeviceContext.EnsureLoadedAsync().ConfigureAwait(false);
                var expectedFingerprint = (peer.Fingerprint ?? "").Trim();
                if (!allowUnpinned && expectedFingerprint.Length == 0)
                    throw new LocalSendException(LocalSendException.NetworkErrorCode,
                        "HTTPS peer certificate fingerprint is not pinned");
                var filter = new HttpBaseProtocolFilter
                {
                    AllowAutoRedirect = false,
                    AllowUI = false,
                };
                filter.IgnorableServerCertificateErrors.Add(ChainValidationResult.Untrusted);
                filter.IgnorableServerCertificateErrors.Add(ChainValidationResult.InvalidName);
                filter.IgnorableServerCertificateErrors.Add(ChainValidationResult.RevocationFailure);
                if (TlsDeviceContext.WinRtCertificate != null)
                    filter.ClientCertificate = TlsDeviceContext.WinRtCertificate;
                filter.ServerCustomValidationRequested += delegate(HttpBaseProtocolFilter sender,
                    HttpServerCustomValidationRequestedEventArgs args)
                {
                    bool accept = false;
                    try
                    {
                        if (args.ServerCertificate != null)
                        {
                            var now = DateTime.UtcNow;
                            var validFrom = args.ServerCertificate.ValidFrom.ToUniversalTime();
                            var validTo = args.ServerCertificate.ValidTo.ToUniversalTime();
                            byte[] raw;
                            CryptographicBuffer.CopyToByteArray(args.ServerCertificate.GetCertificateBlob(), out raw);
                            var actual = ProtocolCrypto.CertificateFingerprint(raw);
                            accept = now >= validFrom && now <= validTo &&
                                     (string.IsNullOrEmpty(expectedFingerprint)
                                         ? allowUnpinned
                                         : string.Equals(actual, expectedFingerprint, StringComparison.OrdinalIgnoreCase));
                        }
                    }
                    catch
                    {
                        accept = false;
                    }
                    if (!accept)
                        args.Reject();
                };
                using (var http = new HttpClient(filter))
                {
                    try
                    {
                        return await http.SendRequestAsync(request, HttpCompletionOption.ResponseHeadersRead)
                            .AsTask(cancellationToken).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (Exception ex)
                    {
                        throw new LocalSendException(LocalSendException.NetworkErrorCode, ex.Message, null, ex);
                    }
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (LocalSendException)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new LocalSendException(LocalSendException.NetworkErrorCode, ex.Message, null, ex);
            }
        }

        private static async Task<T> ReadJsonAsync<T>(HttpResponseMessage response)
        {
            var body = await ReadBodyTextAsync(response).ConfigureAwait(false);
            try
            {
                var value = ProtocolJson.Deserialize<T>(body);
                if (value == null)
                    throw new LocalSendException(LocalSendException.InvalidResponseCode, "Empty response body");
                return value;
            }
            catch (LocalSendException)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new LocalSendException(LocalSendException.InvalidResponseCode, ex.Message, null, ex);
            }
        }

        private static async Task<LocalSendException> ReadErrorAsync(HttpResponseMessage response)
        {
            string body = "";
            try
            {
                if (response.Content != null)
                    body = await ReadBodyTextAsync(response).ConfigureAwait(false);
            }
            catch
            {
                // Preserve the HTTP status even if reading the error body failed.
            }
            string message = null;
            if (!string.IsNullOrWhiteSpace(body))
            {
                try
                {
                    var error = ProtocolJson.Deserialize<ApiErrorDto>(body);
                    message = error == null ? null : error.Message;
                }
                catch
                {
                    message = body.Trim();
                }
            }
            if (string.IsNullOrWhiteSpace(message))
                message = response.ReasonPhrase ?? "";
            return new LocalSendException((int)response.StatusCode, message);
        }

        private static async Task<string> ReadBodyTextAsync(HttpResponseMessage response)
        {
            if (response == null || response.Content == null)
                return "";
            // Official LocalSend sends "application/json" without a charset. WinRT's
            // ReadAsStringAsync then falls back to a legacy ANSI code page and mangles
            // non-ASCII aliases, so decode the response bytes as UTF-8 explicitly.
            var buffer = await response.Content.ReadAsBufferAsync().AsTask().ConfigureAwait(false);
            byte[] bytes;
            CryptographicBuffer.CopyToByteArray(buffer, out bytes);
            return System.Text.Encoding.UTF8.GetString(bytes, 0, bytes.Length);
        }

        private sealed class ProgressReadStream : Stream
        {
            private readonly Stream _inner;
            private readonly IProgress<long> _progress;
            private long _total;

            public ProgressReadStream(Stream inner, IProgress<long> progress)
            {
                _inner = inner;
                _progress = progress;
            }

            public override bool CanRead { get { return _inner.CanRead; } }
            public override bool CanSeek { get { return false; } }
            public override bool CanWrite { get { return false; } }
            public override long Length { get { throw new NotSupportedException(); } }
            public override long Position
            {
                get { throw new NotSupportedException(); }
                set { throw new NotSupportedException(); }
            }

            public override int Read(byte[] buffer, int offset, int count)
            {
                var read = _inner.Read(buffer, offset, count);
                Report(read);
                return read;
            }

            public override async Task<int> ReadAsync(byte[] buffer, int offset, int count,
                CancellationToken cancellationToken)
            {
                var read = await _inner.ReadAsync(buffer, offset, count, cancellationToken).ConfigureAwait(false);
                Report(read);
                return read;
            }

            private void Report(int read)
            {
                if (read <= 0 || _progress == null)
                    return;
                _total += read;
                _progress.Report(_total);
            }

            public override void Flush() { }
            public override long Seek(long offset, SeekOrigin origin) { throw new NotSupportedException(); }
            public override void SetLength(long value) { throw new NotSupportedException(); }
            public override void Write(byte[] buffer, int offset, int count) { throw new NotSupportedException(); }
        }
    }
}
