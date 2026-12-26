using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UniversalSend.Models.Data;
using UniversalSend.Models.Protocol;
using UniversalSend.Models.Tasks;
using UniversalSend.Models.Tls;
using Windows.Networking;
using Windows.Networking.Sockets;
using Windows.Storage;
using Windows.Storage.AccessCache;
using Windows.Storage.Streams;

namespace UniversalSend.Models
{
    /// <summary>UWP host for the pure LocalSend v2.2 protocol core.</summary>
    public static class LocalSendRuntime
    {
        private static readonly object Gate = new object();
        private static readonly object PendingGate = new object();
        private static readonly object ReceiveGate = new object();
        private static readonly SemaphoreSlim LifecycleGate = new SemaphoreSlim(1, 1);
        private static readonly Dictionary<string, ReceiveTask> ReceiveTasksById =
            new Dictionary<string, ReceiveTask>(StringComparer.Ordinal);

        private static ILocalSendV2Client _client;
        private static ReceiveSessionManager _sessions;
        private static HttpWireServer _server;
        private static HttpWireServer _webShareServer;
        private static WebShareSession _webShareSession;
        private static DatagramSocket _announceSocket;
        private static PendingUploadPreparation _pending;
        private static TaskCompletionSource<IncomingUploadDecision> _pendingDecision;
        private static Device _currentSender;

        public static event Action<PendingUploadPreparation> IncomingUploadRequested;
        public static event Action IncomingUploadAutoAccepted;
        public static event Action ReceiveStateChanged;

        public static bool IsRunning
        {
            get { lock (Gate) { return _server != null && _server.IsRunning; } }
        }

        public static bool IsWebShareActive
        {
            get { lock (Gate) { return _webShareServer != null && _webShareServer.IsRunning; } }
        }

        public static int WebSharePort
        {
            get { lock (Gate) { return _webShareServer == null ? 0 : _webShareServer.Port; } }
        }

        public static ILocalSendV2Client Client
        {
            get
            {
                lock (Gate)
                {
                    if (_client == null)
                        _client = new UwpLocalSendV2Client();
                    return _client;
                }
            }
        }

        public static void RefreshLocalDevice()
        {
            var device = ProgramData.LocalDevice;
            device.Alias = Settings.GetSettingContentAsString(Settings.Network_DeviceName) ?? "Windows Phone (UWP)";
            device.DeviceModel = Settings.GetSettingContentAsString(Settings.Network_DeviceModel) ?? "Windows Phone";
            device.DeviceType = Settings.GetSettingContentAsString(Settings.Network_DeviceType) ?? "mobile";
            device.Port = ParsePort(Settings.GetSettingContent(Settings.Network_Port));
            device.ProtocolVersion = ProtocolConstants.Version;
            var encryptionEnabled = IsEncryptionEnabled();
            device.HttpProtocol = encryptionEnabled ? "https" : "http";
            device.Fingerprint = encryptionEnabled
                ? (TlsDeviceContext.Fingerprint ?? Settings.GetSettingContentAsString(Settings.Device_TlsFingerprint) ??
                   GetOrCreateFingerprint())
                : GetOrCreateFingerprint();
        }

        private static bool IsEncryptionEnabled()
        {
            var raw = Settings.GetSettingContent(Settings.Network_Encryption);
            if (raw == null)
                return true;
            if (raw is bool)
                return (bool)raw;
            bool enabled;
            return bool.TryParse(raw.ToString(), out enabled) && enabled;
        }

        public static string GetOrCreateFingerprint()
        {
            var existing = Settings.GetSettingContentAsString(Settings.Device_Fingerprint);
            if (!string.IsNullOrEmpty(existing))
                return existing;
            var created = ProtocolCrypto.CreateRandomToken(32).ToUpperInvariant();
            Settings.SetSetting(Settings.Device_Fingerprint, created);
            return created;
        }

        public static RegisterRequestDto GetRegisterRequest()
        {
            RefreshLocalDevice();
            var local = ProgramData.LocalDevice;
            return new RegisterRequestDto
            {
                Alias = local.Alias,
                Version = ProtocolConstants.Version,
                DeviceModel = local.DeviceModel,
                DeviceType = local.DeviceType,
                Fingerprint = local.Fingerprint,
                Port = local.Port,
                Protocol = local.HttpProtocol,
                Download = false,
            };
        }

        public static DeviceInfoDto GetLocalInfo()
        {
            var request = GetRegisterRequest();
            return new DeviceInfoDto
            {
                Alias = request.Alias,
                Version = request.Version,
                DeviceModel = request.DeviceModel,
                DeviceType = request.DeviceType,
                Fingerprint = request.Fingerprint,
                Download = false,
            };
        }

        public static async Task StartAsync()
        {
            await LifecycleGate.WaitAsync().ConfigureAwait(false);
            try
            {
                await StartCoreAsync().ConfigureAwait(false);
            }
            finally
            {
                LifecycleGate.Release();
            }
        }

        private static async Task StartCoreAsync()
        {
            lock (Gate)
            {
                if (_webShareServer != null && _webShareServer.IsRunning)
                    return;
                if (_server != null && _server.IsRunning)
                    return;
            }
            var encryptionEnabled = IsEncryptionEnabled();
            RuntimeLog.Write("StartAsync begin encryption=" + encryptionEnabled);
            if (encryptionEnabled)
            {
                try
                {
                    await TlsDeviceContext.EnsureLoadedAsync().ConfigureAwait(false);
                    RuntimeLog.Write("TLS identity ready fingerprint=" + TlsDeviceContext.Fingerprint);
                }
                catch (Exception ex)
                {
                    RuntimeLog.Write("TLS identity failed: " + ex.GetType().Name + ": " + ex.Message);
                    throw;
                }
            }
            RefreshLocalDevice();
            int port = ProgramData.LocalDevice.Port;
            var host = new UwpLocalSendHost();
            var receivePin = Settings.GetSettingContentAsString(Settings.Receive_Pin);
            if (string.IsNullOrEmpty(receivePin))
                receivePin = null;
            var verifyChecksums = Settings.GetBoolSetting(Settings.Receive_VerifyChecksums, true);
            var sessions = new ReceiveSessionManager(receivePin, verifyChecksums);
            var router = new LocalSendHttpRouter(sessions, host);
            var server = new HttpWireServer(router.HandleAsync, IPAddress.Any, port,
                tlsCertificate: encryptionEnabled ? TlsDeviceContext.ServerCertificate : null);
            server.Start();
            RuntimeLog.Write("Server listening port=" + port + " tls=" + encryptionEnabled +
                             " pinRequired=" + (receivePin != null) +
                             " verifyChecksums=" + verifyChecksums);
            lock (Gate)
            {
                _sessions = sessions;
                _server = server;
            }
            try
            {
                await StartDiscoveryAsync();
            }
            catch (Exception ex)
            {
                Debug.WriteLine("LocalSend UDP discovery failed to start: " + ex.Message);
                RuntimeLog.Write("Discovery failed: " + ex.GetType().Name + ": " + ex.Message);
            }
        }

        public static async Task StopAsync()
        {
            await LifecycleGate.WaitAsync().ConfigureAwait(false);
            try
            {
                await StopCoreAsync().ConfigureAwait(false);
            }
            finally
            {
                LifecycleGate.Release();
            }
        }

        private static async Task StopCoreAsync()
        {
            HttpWireServer server;
            HttpWireServer webShareServer;
            WebShareSession webShareSession;
            lock (Gate)
            {
                server = _server;
                _server = null;
                _sessions = null;
                webShareServer = _webShareServer;
                _webShareServer = null;
                webShareSession = _webShareSession;
                _webShareSession = null;
            }
            StopDiscovery();
            if (server != null)
            {
                await server.StopAsync();
            }
            if (webShareServer != null)
            {
                await webShareServer.StopAsync();
            }
            lock (PendingGate)
            {
                if (_pendingDecision != null)
                    _pendingDecision.TrySetCanceled();
                _pendingDecision = null;
                _pending = null;
            }
        }

        public static async Task RestartAsync()
        {
            await LifecycleGate.WaitAsync().ConfigureAwait(false);
            try
            {
                await StopCoreAsync().ConfigureAwait(false);
                await StartCoreAsync().ConfigureAwait(false);
            }
            finally
            {
                LifecycleGate.Release();
            }
        }

        public static async Task<int> StartWebShareAsync(IEnumerable<SendTask> tasks)
        {
            var items = BuildWebShareItems(tasks);
            if (items.Count == 0)
                throw new InvalidOperationException("No files are available for web sharing.");
            await LifecycleGate.WaitAsync().ConfigureAwait(false);
            try
            {
                await StopCoreAsync().ConfigureAwait(false);
                RefreshLocalDevice();
                var port = ProgramData.LocalDevice.Port;
                var session = new WebShareSession(items);
                var router = new WebShareHttpRouter(session, GetLocalInfo);
                var server = new HttpWireServer(router.HandleAsync, IPAddress.Any, port);
                try
                {
                    server.Start();
                }
                catch
                {
                    server.Dispose();
                    try { await StartCoreAsync().ConfigureAwait(false); } catch { }
                    throw;
                }
                lock (Gate)
                {
                    _webShareServer = server;
                    _webShareSession = session;
                }
                RuntimeLog.Write("WebShare listening port=" + server.Port + " files=" + items.Count);
                return server.Port;
            }
            finally
            {
                LifecycleGate.Release();
            }
        }

        public static async Task StopWebShareAsync()
        {
            await LifecycleGate.WaitAsync().ConfigureAwait(false);
            try
            {
                await StopCoreAsync().ConfigureAwait(false);
                await StartCoreAsync().ConfigureAwait(false);
            }
            finally
            {
                LifecycleGate.Release();
            }
        }

        private static List<WebShareItem> BuildWebShareItems(IEnumerable<SendTask> tasks)
        {
            var items = new List<WebShareItem>();
            if (tasks == null)
                return items;
            foreach (var task in tasks)
            {
                if (task == null || task.File == null || string.IsNullOrEmpty(task.File.Id))
                    continue;
                var file = task.File;
                if (task.StorageFile != null)
                {
                    var storageFile = task.StorageFile;
                    items.Add(new WebShareItem
                    {
                        Id = file.Id,
                        FileName = file.FileName,
                        Size = file.Size,
                        FileType = string.IsNullOrWhiteSpace(file.FileType)
                            ? ProtocolHelpers.GetMimeType(file.FileName)
                            : file.FileType,
                        OpenReadAsync = () => storageFile.OpenStreamForReadAsync(),
                    });
                }
                else if (file.Text != null)
                {
                    var bytes = Encoding.UTF8.GetBytes(file.Text);
                    items.Add(new WebShareItem
                    {
                        Id = file.Id,
                        FileName = file.FileName,
                        Size = bytes.Length,
                        FileType = "text/plain",
                        OpenReadAsync = () => Task.FromResult<Stream>(new MemoryStream(bytes, false)),
                    });
                }
            }
            return items;
        }

        public static async Task<bool> AnnounceAsync()
        {
            DatagramSocket socket;
            lock (Gate)
            {
                socket = _announceSocket;
            }
            if (socket == null)
                return false;
            try
            {
                var local = GetRegisterRequest();
                var announcement = new AnnouncementDto
                {
                    Alias = local.Alias,
                    Version = ProtocolConstants.Version,
                    DeviceModel = local.DeviceModel,
                    DeviceType = local.DeviceType,
                    Fingerprint = local.Fingerprint,
                    Port = local.Port,
                    Protocol = local.Protocol,
                    Download = false,
                    Announce = true,
                };
                var bytes = System.Text.Encoding.UTF8.GetBytes(ProtocolJson.Serialize(announcement));
                using (var output = await socket.GetOutputStreamAsync(
                           new HostName(ProtocolConstants.MulticastAddress),
                           ProtocolConstants.MulticastPort.ToString()))
                using (var writer = new DataWriter(output))
                {
                    writer.WriteBytes(bytes);
                    await writer.StoreAsync();
                    await writer.FlushAsync();
                }
                RuntimeLog.Write("Announce sent protocol=" + local.Protocol + " port=" + local.Port);
                return true;
            }
            catch (Exception ex)
            {
                Debug.WriteLine("LocalSend announcement failed: " + ex.Message);
                RuntimeLog.Write("Announce failed: " + ex.GetType().Name + ": " + ex.Message);
                return false;
            }
        }

        public static bool CancelIncomingUpload()
        {
            bool cancelled;
            lock (Gate)
            {
                cancelled = _sessions != null && _sessions.CancelActiveFromLocal();
            }
            if (cancelled)
            {
                lock (ReceiveGate)
                {
                    foreach (var task in ReceiveTaskManager.ReceivingTasks)
                    {
                        if (task.TaskState == ReceiveTask.ReceiveTaskStates.Waiting ||
                            task.TaskState == ReceiveTask.ReceiveTaskStates.Receiving)
                        {
                            task.TaskState = ReceiveTask.ReceiveTaskStates.Canceled;
                            task.ErrorMessage = "已取消";
                        }
                    }
                }
                Raise(ReceiveStateChanged);
            }
            return cancelled;
        }

        public static LocalSendPeer ToPeer(Device device)
        {
            if (device == null)
                throw new ArgumentNullException(nameof(device));
            return new LocalSendPeer
            {
                Host = device.IP,
                Port = device.Port > 0 ? device.Port : ProtocolConstants.DefaultPort,
                Protocol = NormalizeProtocol(device.HttpProtocol) ?? "http",
                Fingerprint = device.Fingerprint,
            };
        }

        private static string NormalizeProtocol(string protocol)
        {
            if (string.Equals(protocol, "https", StringComparison.OrdinalIgnoreCase))
                return "https";
            if (string.IsNullOrEmpty(protocol) || string.Equals(protocol, "http", StringComparison.OrdinalIgnoreCase))
                return "http";
            return null;
        }

        public static async Task<Device> FindDeviceByAddressAsync(string ip, int port = ProtocolConstants.DefaultPort,
            string protocol = null, string fingerprint = null, int timeoutMs = 0)
        {
            if (string.IsNullOrWhiteSpace(ip))
                return null;
            var normalized = string.IsNullOrEmpty(protocol)
                ? (IsEncryptionEnabled() ? "https" : "http")
                : NormalizeProtocol(protocol);
            if (normalized == null)
                return null;
            if (timeoutMs <= 0)
                timeoutMs = DefaultLookupTimeoutMs;
            return await TryFindDeviceAsync(ip, port, normalized, fingerprint, timeoutMs).ConfigureAwait(false);
        }

        private const int DefaultLookupTimeoutMs = 4000;

        private static async Task<Device> TryFindDeviceAsync(string ip, int port, string protocol,
            string expectedFingerprint, int timeoutMs)
        {
            try
            {
                using (var timeout = new CancellationTokenSource(timeoutMs))
                {
                    var peer = new LocalSendPeer
                    {
                        Host = ip,
                        Port = port,
                        Protocol = protocol,
                        Fingerprint = expectedFingerprint ?? "",
                    };
                    var info = await Client.GetInfoAsync(peer, timeout.Token).ConfigureAwait(false);
                    if (info == null || string.IsNullOrEmpty(info.Fingerprint))
                        return null;
                    if (!string.IsNullOrEmpty(expectedFingerprint) &&
                        !string.Equals(info.Fingerprint, expectedFingerprint, StringComparison.OrdinalIgnoreCase))
                        return null;
                    return new Device
                    {
                        IP = ip,
                        Port = port,
                        Alias = info.Alias ?? "",
                        DeviceModel = info.DeviceModel ?? "",
                        DeviceType = info.DeviceType ?? "",
                        Fingerprint = info.Fingerprint,
                        HttpProtocol = protocol,
                        ProtocolVersion = info.Version ?? ProtocolConstants.Version,
                    };
                }
            }
            catch
            {
                return null;
            }
        }

        public static bool AcceptIncomingUpload(string sessionId, IEnumerable<string> acceptedFileIds)
        {
            PendingUploadPreparation pending;
            TaskCompletionSource<IncomingUploadDecision> decision;
            var accepted = acceptedFileIds == null
                ? new List<string>()
                : acceptedFileIds.Distinct(StringComparer.Ordinal).ToList();
            lock (PendingGate)
            {
                if (_pendingDecision == null || _pending == null ||
                    !string.Equals(_pending.SessionId, sessionId, StringComparison.Ordinal))
                    return false;
                pending = _pending;
                decision = _pendingDecision;
                _pendingDecision = null;
                _pending = null;
            }
            if (accepted.Count > 0)
            {
                PrepareReceivingTasks(pending, accepted);
            }
            RuntimeLog.Write("Accepted incoming upload from " + pending.PeerIp + " files=" + accepted.Count);
            decision.TrySetResult(IncomingUploadDecision.Accept(accepted));
            return true;
        }

        public static History AcceptIncomingMessage(PendingUploadPreparation pending)
        {
            string message;
            if (pending == null || !LocalSendMessages.TryGetMessagePreview(pending.Files, out message))
                return null;
            FileDto file = null;
            foreach (var value in pending.Files.Values)
            {
                file = value;
                break;
            }
            if (file == null)
                return null;
            Device fallbackSender;
            lock (PendingGate)
            {
                fallbackSender = _currentSender;
            }
            if (!AcceptIncomingUpload(pending.SessionId, new string[0]))
                return null;
            var historyFile = new UniversalSendFile
            {
                Id = file.Id,
                FileName = LocalSendMessages.CreateMessageLabel(message),
                Size = file.Size,
                FileType = file.FileType,
                Text = message,
            };
            var history = new History(historyFile, null,
                BuildSenderDevice(pending.Sender, fallbackSender, pending.PeerIp));
            HistoryManager.AddHistoriesList(history);
            RuntimeLog.Write("Accepted incoming message from " + pending.PeerIp + " size=" + file.Size);
            return history;
        }

        private static Device BuildSenderDevice(RegisterRequestDto sender, Device fallbackSender, string peerIp)
        {
            return new Device
            {
                Alias = sender != null ? sender.Alias ?? "" : fallbackSender == null ? "" : fallbackSender.Alias,
                DeviceModel = sender != null ? sender.DeviceModel ?? "" : fallbackSender == null ? "" : fallbackSender.DeviceModel,
                DeviceType = sender != null ? sender.DeviceType ?? "" : fallbackSender == null ? "" : fallbackSender.DeviceType,
                Fingerprint = sender != null ? sender.Fingerprint ?? "" : fallbackSender == null ? "" : fallbackSender.Fingerprint,
                HttpProtocol = sender != null
                    ? (sender.Protocol ?? "http")
                    : fallbackSender == null ? "http" : fallbackSender.HttpProtocol,
                ProtocolVersion = sender != null
                    ? (sender.Version ?? ProtocolConstants.Version)
                    : fallbackSender == null ? ProtocolConstants.Version : fallbackSender.ProtocolVersion,
                IP = peerIp,
                Port = sender != null
                    ? sender.Port
                    : fallbackSender == null ? ProtocolConstants.DefaultPort : fallbackSender.Port,
            };
        }

        public static bool RejectIncomingUpload(string sessionId)
        {
            PendingUploadPreparation pending;
            TaskCompletionSource<IncomingUploadDecision> decision;
            lock (PendingGate)
            {
                if (_pendingDecision == null || _pending == null ||
                    !string.Equals(_pending.SessionId, sessionId, StringComparison.Ordinal))
                    return false;
                pending = _pending;
                decision = _pendingDecision;
                _pendingDecision = null;
                _pending = null;
            }
            decision.TrySetResult(IncomingUploadDecision.Reject());
            RuntimeLog.Write("Rejected incoming upload from " + pending.PeerIp);
            return true;
        }

        private static bool ShouldAutoAccept(PendingUploadPreparation pending)
        {
            var mode = ReceiveManager.QuickSave;
            if (mode == ReceiveManager.QuickSaveMode.On)
                return true;
            if (mode != ReceiveManager.QuickSaveMode.Favorites || pending == null)
                return false;
            foreach (var favorite in FavoriteManager.GetSnapshot())
            {
                if (favorite != null &&
                    string.Equals(favorite.IPAddr, pending.PeerIp, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        private static void PrepareReceivingTasks(PendingUploadPreparation pending, IEnumerable<string> ids)
        {
            lock (ReceiveGate)
            {
                ReceiveTaskManager.ReceivingTasks.Clear();
                ReceiveTasksById.Clear();
                foreach (var id in ids)
                {
                    FileDto file;
                    if (!pending.Files.TryGetValue(id, out file))
                        continue;
                    var task = new ReceiveTask
                    {
                        file = new UniversalSendFile
                        {
                            Id = file.Id,
                            FileName = file.FileName,
                            Size = file.Size,
                            FileType = file.FileType,
                            Text = file.Preview,
                        },
                        TaskState = ReceiveTask.ReceiveTaskStates.Waiting,
                    };
                    ReceiveTaskManager.ReceivingTasks.Add(task);
                    ReceiveTasksById[id] = task;
                }
            }
        }

        private static void Raise(Action action)
        {
            try { action?.Invoke(); } catch { }
        }

        private static int ParsePort(object value)
        {
            int port;
            return value != null && int.TryParse(value.ToString(), out port) && port > 0 && port <= 65535
                ? port
                : ProtocolConstants.DefaultPort;
        }

        private static async Task StartDiscoveryAsync()
        {
            RuntimeLog.Write("Discovery binding UDP " + ProtocolConstants.MulticastPort);
            var socket = new DatagramSocket();
            try
            {
                socket.MessageReceived += OnAnnouncementReceived;
                await socket.BindServiceNameAsync(ProtocolConstants.MulticastPort.ToString());
                RuntimeLog.Write("Discovery UDP bound, joining " + ProtocolConstants.MulticastAddress);
                socket.JoinMulticastGroup(new HostName(ProtocolConstants.MulticastAddress));
                RuntimeLog.Write("Discovery multicast joined");
                lock (Gate)
                {
                    _announceSocket = socket;
                }
                var announced = await AnnounceAsync();
                RuntimeLog.Write("Discovery initial announce=" + announced);
            }
            catch
            {
                try { socket.MessageReceived -= OnAnnouncementReceived; } catch { }
                try { socket.Dispose(); } catch { }
                throw;
            }
        }

        private static void StopDiscovery()
        {
            DatagramSocket socket;
            lock (Gate)
            {
                socket = _announceSocket;
                _announceSocket = null;
            }
            if (socket == null)
                return;
            try
            {
                socket.MessageReceived -= OnAnnouncementReceived;
                socket.Dispose();
            }
            catch { }
        }

        private static async void OnAnnouncementReceived(DatagramSocket sender,
            DatagramSocketMessageReceivedEventArgs args)
        {
            try
            {
                string json;
                using (var reader = args.GetDataReader())
                {
                    // GetDataReader() already contains the received datagram; calling LoadAsync
                    // here fails on Windows 10 Mobile with "The operation identifier is not valid".
                    var length = (int)reader.UnconsumedBufferLength;
                    var bytes = new byte[length];
                    reader.ReadBytes(bytes);
                    json = System.Text.Encoding.UTF8.GetString(bytes);
                }
                var announcement = ProtocolJson.Deserialize<AnnouncementDto>(json);
                var protocol = announcement == null ? null : NormalizeProtocol(announcement.Protocol);
                if (announcement == null || !announcement.Announce || announcement.Port <= 0 ||
                    announcement.Port > 65535 || protocol == null)
                    return;
                var selfTlsFingerprint = TlsDeviceContext.Fingerprint ??
                                         Settings.GetSettingContentAsString(Settings.Device_TlsFingerprint);
                if (string.IsNullOrEmpty(announcement.Fingerprint) ||
                    string.Equals(announcement.Fingerprint, GetOrCreateFingerprint(), StringComparison.OrdinalIgnoreCase) ||
                    (!string.IsNullOrEmpty(selfTlsFingerprint) &&
                     string.Equals(announcement.Fingerprint, selfTlsFingerprint, StringComparison.OrdinalIgnoreCase)))
                    return;
                var remote = args.RemoteAddress == null ? "" : args.RemoteAddress.CanonicalName;
                if (string.IsNullOrEmpty(remote) || remote.IndexOf(':') >= 0)
                    return;
                RuntimeLog.Write("UDP announcement from " + remote + ":" + announcement.Port +
                                  " via " + protocol + " alias=" + (announcement.Alias ?? ""));
                var peer = new LocalSendPeer
                {
                    Host = remote,
                    Port = announcement.Port,
                    Protocol = protocol,
                    Fingerprint = announcement.Fingerprint,
                };
                var info = await Client.RegisterAsync(peer, GetRegisterRequest());
                RuntimeLog.Write("Registered peer " + remote + ":" + announcement.Port + " via " + protocol +
                                  " alias=" + (info == null ? "(null)" : info.Alias));
                if (info == null)
                    return;
                DeviceManager.AddKnownDevices(new Device
                {
                    Alias = info.Alias ?? announcement.Alias ?? "",
                    DeviceModel = info.DeviceModel ?? announcement.DeviceModel ?? "",
                    DeviceType = info.DeviceType ?? announcement.DeviceType ?? "",
                    Fingerprint = protocol == "https"
                        ? announcement.Fingerprint
                        : (info.Fingerprint ?? announcement.Fingerprint),
                    IP = remote,
                    Port = announcement.Port,
                    HttpProtocol = protocol,
                    ProtocolVersion = ProtocolConstants.Version,
                });
            }
            catch (Exception ex)
            {
                Debug.WriteLine("LocalSend announcement handling failed: " + ex.Message);
                var inner = ex.InnerException == null ? "" : " inner=" + ex.InnerException.Message;
                RuntimeLog.Write("Announcement handling failed: " + ex.GetType().Name + ": " + ex.Message + inner);
            }
        }

        private static async Task<StorageFolder> GetReceiveFolderAsync()
        {
            var selected = await StorageHelper.GetReceiveStorageFolderAsync();
            return selected ?? ApplicationData.Current.LocalFolder;
        }

        private sealed class UwpLocalSendHost : ILocalSendHost
        {
            private readonly Dictionary<string, ProgressMark> _progressMarks =
                new Dictionary<string, ProgressMark>(StringComparer.Ordinal);

            public DeviceInfoDto GetLocalInfo()
            {
                try
                {
                    return LocalSendRuntime.GetLocalInfo();
                }
                catch
                {
                    return new DeviceInfoDto
                    {
                        Alias = ProgramData.LocalDevice.Alias,
                        Version = ProtocolConstants.Version,
                        DeviceModel = ProgramData.LocalDevice.DeviceModel,
                        DeviceType = ProgramData.LocalDevice.DeviceType,
                        Fingerprint = ProgramData.LocalDevice.Fingerprint,
                    };
                }
            }

            public void OnPeerRegistered(RegisterRequestDto peer, string remoteIp)
            {
                if (peer == null)
                    return;
                RuntimeLog.Write("Peer registered via server: alias=" + peer.Alias + " ip=" + remoteIp +
                                  " protocol=" + peer.Protocol + " fp=" + peer.Fingerprint);
                var device = new Device
                {
                    Alias = peer.Alias ?? "",
                    DeviceModel = peer.DeviceModel ?? "",
                    DeviceType = peer.DeviceType ?? "",
                    Fingerprint = peer.Fingerprint ?? "",
                    IP = remoteIp,
                    Port = peer.Port,
                    HttpProtocol = peer.Protocol ?? "http",
                    ProtocolVersion = peer.Version ?? ProtocolConstants.Version,
                };
                DeviceManager.AddKnownDevices(device);
            }

            public async Task<IncomingUploadDecision> RequestUploadConfirmationAsync(PendingUploadPreparation pending,
                CancellationToken cancellationToken)
            {
                RuntimeLog.Write("Prepare-upload received from " + pending.PeerIp + " alias=" +
                                  (pending.Sender == null ? "" : pending.Sender.Alias) +
                                  " files=" + pending.Files.Count);
                var autoAccept = ShouldAutoAccept(pending);
                string pendingMessage;
                if (LocalSendMessages.TryGetMessagePreview(pending.Files, out pendingMessage))
                    autoAccept = false;
                var decision = new TaskCompletionSource<IncomingUploadDecision>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
                lock (PendingGate)
                {
                    _currentSender = new Device
                    {
                        Alias = pending.Sender == null ? "" : pending.Sender.Alias,
                        DeviceModel = pending.Sender == null ? "" : pending.Sender.DeviceModel,
                        DeviceType = pending.Sender == null ? "" : pending.Sender.DeviceType,
                        Fingerprint = pending.Sender == null ? "" : pending.Sender.Fingerprint,
                        IP = pending.PeerIp,
                        Port = pending.Sender == null ? ProtocolConstants.DefaultPort : pending.Sender.Port,
                        HttpProtocol = pending.Sender == null ? "http" : pending.Sender.Protocol,
                        ProtocolVersion = pending.Sender == null ? ProtocolConstants.Version : pending.Sender.Version,
                    };
                    if (!autoAccept)
                    {
                        _pending = pending;
                        _pendingDecision = decision;
                    }
                }
                if (autoAccept)
                {
                    var allIds = pending.Files.Keys.ToList();
                    PrepareReceivingTasks(pending, allIds);
                    Raise(IncomingUploadAutoAccepted);
                    return IncomingUploadDecision.Accept(allIds);
                }
                using (cancellationToken.Register(() =>
                       {
                           lock (PendingGate)
                           {
                               if (ReferenceEquals(_pendingDecision, decision))
                               {
                                   _pendingDecision = null;
                                   _pending = null;
                               }
                           }
                           decision.TrySetCanceled();
                       }))
                {
                    Raise(OnIncomingRequested(pending));
                    return await decision.Task.ConfigureAwait(false);
                }
            }

            private static Action OnIncomingRequested(PendingUploadPreparation pending)
            {
                return () => IncomingUploadRequested?.Invoke(pending);
            }

            public async Task<IUploadFileTarget> OpenUploadTargetAsync(UploadReservation reservation,
                CancellationToken cancellationToken)
            {
                ReceiveTask receiveTask = null;
                lock (ReceiveGate)
                {
                    ReceiveTasksById.TryGetValue(reservation.FileId, out receiveTask);
                }
                if (receiveTask != null)
                {
                    receiveTask.TaskState = ReceiveTask.ReceiveTaskStates.Receiving;
                    receiveTask.TransferProgress = 0;
                    Raise(ReceiveStateChanged);
                }
                var target = await UwpUploadTarget.CreateAsync(reservation.File.FileName);
                var key = reservation.SessionId + ":" + reservation.FileId;
                lock (_progressMarks)
                {
                    _progressMarks[key] = new ProgressMark { LastTick = Stopwatch.GetTimestamp() };
                }
                return target;
            }

            public void OnUploadProgress(UploadReservation reservation, long bytesReceived)
            {
                ReceiveTask receiveTask;
                var key = reservation.SessionId + ":" + reservation.FileId;
                var now = Stopwatch.GetTimestamp();
                var report = false;
                lock (_progressMarks)
                {
                    ProgressMark mark;
                    if (!_progressMarks.TryGetValue(key, out mark))
                    {
                        mark = new ProgressMark();
                        _progressMarks[key] = mark;
                    }
                    if (bytesReceived >= reservation.ExpectedSize ||
                        (now - mark.LastTick) * 1000.0 / Stopwatch.Frequency >= 120)
                    {
                        mark.LastTick = now;
                        report = true;
                    }
                }
                var stateChanged = false;
                lock (ReceiveGate)
                {
                    if (!ReceiveTasksById.TryGetValue(reservation.FileId, out receiveTask))
                        return;
                    if (receiveTask.TaskState == ReceiveTask.ReceiveTaskStates.Waiting)
                    {
                        receiveTask.TaskState = ReceiveTask.ReceiveTaskStates.Receiving;
                        stateChanged = true;
                    }
                    if (report)
                    {
                        receiveTask.TransferProgress = reservation.ExpectedSize <= 0
                            ? 100
                            : Math.Min(100.0, bytesReceived * 100.0 / reservation.ExpectedSize);
                    }
                }
                if (report || stateChanged)
                    Raise(ReceiveStateChanged);
            }

            public async Task OnUploadFinishedAsync(UploadReservation reservation, UploadFinishResult finish,
                string savedFileName, CancellationToken cancellationToken)
            {
                ReceiveTask receiveTask;
                lock (ReceiveGate)
                {
                    ReceiveTasksById.TryGetValue(reservation.FileId, out receiveTask);
                }
                if (receiveTask != null)
                {
                    if (finish.StatusCode == 200)
                    {
                        receiveTask.TaskState = ReceiveTask.ReceiveTaskStates.Done;
                        receiveTask.TransferProgress = 100;
                        if (!string.IsNullOrEmpty(savedFileName))
                        {
                            receiveTask.file.FileName = savedFileName;
                            receiveTask.NotifyFileNameChanged();
                        }
                    }
                    else if (receiveTask.TaskState != ReceiveTask.ReceiveTaskStates.Canceled)
                    {
                        receiveTask.TaskState = ReceiveTask.ReceiveTaskStates.Error;
                    }
                }
                if (finish.StatusCode == 200)
                {
                    RuntimeLog.Write("Upload finished: " + reservation.FileId + " -> " + savedFileName);
                    try
                    {
                        Device fallbackSender;
                        lock (PendingGate)
                        {
                            fallbackSender = _currentSender;
                        }
                        await AddReceivedHistoryAsync(reservation, savedFileName, fallbackSender);
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine("LocalSend history save failed: " + ex.Message);
                    }
                }
                lock (_progressMarks)
                {
                    _progressMarks.Remove(reservation.SessionId + ":" + reservation.FileId);
                }
                Raise(ReceiveStateChanged);
            }

            private static async Task AddReceivedHistoryAsync(UploadReservation reservation, string savedFileName,
                Device fallbackSender)
            {
                var folder = await GetReceiveFolderAsync();
                var file = await folder.GetFileAsync(savedFileName);
                var token = StorageApplicationPermissions.FutureAccessList.Add(file);
                var sender = reservation.Sender;
                var senderDevice = BuildSenderDevice(sender, fallbackSender, reservation.PeerIp);
                var historyFile = new UniversalSendFile
                {
                    Id = reservation.FileId,
                    FileName = savedFileName,
                    Size = reservation.ExpectedSize,
                    FileType = reservation.File.FileType,
                    Text = reservation.File.Preview,
                };
                HistoryManager.AddHistoriesList(new History(historyFile, token, senderDevice));
            }

            private sealed class ProgressMark
            {
                public long LastTick;
            }
        }

        private sealed class UwpUploadTarget : IUploadFileTarget
        {
            private readonly StorageFile _tempFile;
            private readonly StorageFolder _destinationFolder;
            private readonly string _desiredName;
            private readonly IRandomAccessStream _randomAccess;
            private Stream _stream;
            private bool _streamsClosed;
            private bool _committed;
            private bool _aborted;

            private UwpUploadTarget(StorageFile tempFile, StorageFolder destinationFolder, string desiredName,
                string savedFileName, IRandomAccessStream randomAccess, Stream stream)
            {
                _tempFile = tempFile;
                _destinationFolder = destinationFolder;
                _desiredName = desiredName;
                SavedFileName = savedFileName;
                _randomAccess = randomAccess;
                _stream = stream;
            }

            public Stream Content { get { return _stream; } }
            public string SavedFileName { get; private set; }

            public static async Task<UwpUploadTarget> CreateAsync(string desiredName)
            {
                var destination = await GetReceiveFolderAsync();
                var savedName = await PickUniqueNameAsync(destination, desiredName).ConfigureAwait(false);
                var tempFolder = ApplicationData.Current.TemporaryFolder;
                var temp = await tempFolder.CreateFileAsync(
                    "localsend-upload-" + Guid.NewGuid().ToString("N") + ".part",
                    CreationCollisionOption.GenerateUniqueName);
                var randomAccess = await temp.OpenAsync(FileAccessMode.ReadWrite);
                var stream = randomAccess.AsStreamForWrite();
                return new UwpUploadTarget(temp, destination, desiredName, savedName, randomAccess, stream);
            }

            private static async Task<string> PickUniqueNameAsync(StorageFolder folder, string desiredName)
            {
                var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (var attempt = 0; attempt < 10000; attempt++)
                {
                    var candidate = ProtocolHelpers.MakeUniqueFileName(desiredName, taken);
                    if (await folder.TryGetItemAsync(candidate) == null)
                        return candidate;
                    taken.Add(candidate);
                }
                throw new IOException("Unable to allocate a unique file name.");
            }

            private void CloseStreams()
            {
                if (_streamsClosed)
                    return;
                _streamsClosed = true;
                try { _stream.Flush(); } catch { }
                try { _stream.Dispose(); } catch { }
                try { _randomAccess.Dispose(); } catch { }
            }

            public async Task CommitAsync(CancellationToken cancellationToken)
            {
                CloseStreams();
                for (var attempt = 0; ; attempt++)
                {
                    try
                    {
                        await _tempFile.MoveAsync(_destinationFolder, SavedFileName, NameCollisionOption.FailIfExists);
                        _committed = true;
                        return;
                    }
                    catch (Exception) when (attempt < 4)
                    {
                        if (await _destinationFolder.TryGetItemAsync(SavedFileName) == null)
                            throw;
                        SavedFileName = await PickUniqueNameAsync(_destinationFolder, _desiredName).ConfigureAwait(false);
                    }
                }
            }

            public async Task AbortAsync()
            {
                CloseStreams();
                if (_committed || _aborted)
                    return;
                _aborted = true;
                try { await _tempFile.DeleteAsync(StorageDeleteOption.PermanentDelete); } catch { }
            }

            public void Dispose()
            {
                CloseStreams();
            }
        }
    }
}
