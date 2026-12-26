using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UniversalSend.Models.Data;
using UniversalSend.Models.Protocol;
using Windows.Storage;
using Windows.Storage.Streams;

namespace UniversalSend.Models.Tasks
{
    public class SendTask : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;
        private SendTaskStates _taskState = SendTaskStates.Waiting;
        private double _transferProgress;
        private string _errorMessage;

        public UniversalSendFile File { get; set; }

        public StorageFile StorageFile { get; set; }

        public enum SendTaskStates
        {
            [Description("等待")]
            Waiting,
            [Description("正在传输")]
            Sending,
            [Description("已取消")]
            Canceled,
            [Description("错误")]
            Error,
            [Description("完成")]
            Done,
        }

        public SendTaskStates TaskState
        {
            get { return _taskState; }
            set
            {
                if (_taskState == value)
                    return;
                _taskState = value;
                Raise();
                Raise(nameof(ProgressText));
            }
        }

        public double TransferProgress
        {
            get { return _transferProgress; }
            set
            {
                if (_transferProgress.Equals(value))
                    return;
                _transferProgress = value;
                Raise();
                Raise(nameof(ProgressText));
            }
        }

        public string ErrorMessage
        {
            get { return _errorMessage; }
            set
            {
                if (string.Equals(_errorMessage, value))
                    return;
                _errorMessage = value;
                Raise();
            }
        }

        public string ProgressText
        {
            get
            {
                if (TaskState == SendTaskStates.Done)
                    return "100%";
                if (TaskState == SendTaskStates.Waiting)
                    return "";
                return Math.Max(0, Math.Min(100, (int)Math.Round(TransferProgress))) + "%";
            }
        }

        private void Raise([CallerMemberName] string propertyName = null)
        {
            TaskChangeNotifier.Raise(PropertyChanged, this, propertyName);
        }
    }

    public class SendTaskManager
    {
        public static List<SendTask> SendTasks { get; private set; } = new List<SendTask>();

        public static async Task<SendTask> CreateSendTask(StorageFile file)
        {
            if (file == null)
                throw new ArgumentNullException(nameof(file));
            var properties = await file.GetBasicPropertiesAsync();
            return new SendTask
            {
                StorageFile = file,
                File = new UniversalSendFile
                {
                    Id = Guid.NewGuid().ToString(),
                    FileName = file.Name,
                    Size = (long)properties.Size,
                    FileType = ProtocolHelpers.GetMimeType(file.Name),
                },
            };
        }

        public static SendTask CreateSendTask(string text)
        {
            var content = text ?? "";
            var id = Guid.NewGuid().ToString();
            return new SendTask
            {
                File = new UniversalSendFile
                {
                    Id = id,
                    FileName = id + ".txt",
                    Size = Encoding.UTF8.GetByteCount(content),
                    FileType = "text/plain",
                    Text = content,
                },
            };
        }

        private static string CurrentSessionId { get; set; }

        private static LocalSendPeer CurrentPeer { get; set; }

        private static CancellationTokenSource _sendCancellation;

        public static void CancelSending()
        {
            var cts = _sendCancellation;
            if (cts != null)
            {
                try { cts.Cancel(); } catch { }
            }
        }

        /// <summary>Runs v2.2 prepare-upload and stores file tokens accepted by the receiver.</summary>
        public static async Task<bool> SendSendRequestAsync(Device destinationDevice, string pin = null,
            CancellationToken cancellationToken = default(CancellationToken))
        {
            if (destinationDevice == null)
                throw new ArgumentNullException(nameof(destinationDevice));
            var peer = LocalSendRuntime.ToPeer(destinationDevice);
            CurrentPeer = peer;
            CurrentSessionId = null;
            var request = new PrepareUploadRequestDto { Info = LocalSendRuntime.GetRegisterRequest() };
            var messagePreview = SendTasks.Count == 1 && SendTasks[0].File.Text != null
                ? LocalSendMessages.CreateMessagePreview(SendTasks[0].File.Text)
                : null;
            foreach (var task in SendTasks)
            {
                task.File.TransferToken = null;
                task.TaskState = SendTask.SendTaskStates.Waiting;
                task.TransferProgress = 0;
                task.ErrorMessage = null;
                request.Files[task.File.Id] = new FileDto
                {
                    Id = task.File.Id,
                    FileName = task.File.FileName,
                    Size = task.File.Size,
                    FileType = ProtocolHelpers.GetMimeType(task.File.FileName),
                    Preview = messagePreview,
                };
            }

            PrepareUploadResponseDto response;
            try
            {
                response = await LocalSendRuntime.Client.PrepareUploadAsync(peer, request, pin, cancellationToken);
            }
            catch
            {
                CurrentSessionId = null;
                throw;
            }
            if (cancellationToken.IsCancellationRequested)
            {
                CurrentSessionId = null;
                if (response != null && !string.IsNullOrEmpty(response.SessionId))
                {
                    try { await LocalSendRuntime.Client.CancelAsync(peer, response.SessionId); } catch { }
                }
                cancellationToken.ThrowIfCancellationRequested();
            }
            if (response == null || response.Files == null || response.Files.Count == 0)
            {
                if (messagePreview != null)
                {
                    foreach (var task in SendTasks)
                    {
                        if (task.TaskState == SendTask.SendTaskStates.Waiting)
                        {
                            task.TaskState = SendTask.SendTaskStates.Done;
                            task.TransferProgress = 100;
                        }
                    }
                    CurrentSessionId = null;
                    SendManager.SendStateChangedEvent();
                    return true;
                }
                foreach (var task in SendTasks)
                    task.TaskState = SendTask.SendTaskStates.Canceled;
                SendManager.SendStateChangedEvent();
                return false;
            }
            CurrentSessionId = response.SessionId;
            var accepted = 0;
            foreach (var task in SendTasks)
            {
                string token;
                if (response.Files.TryGetValue(task.File.Id, out token))
                {
                    task.File.TransferToken = token;
                    task.TaskState = SendTask.SendTaskStates.Waiting;
                    accepted++;
                }
                else
                {
                    task.File.TransferToken = null;
                    task.TaskState = SendTask.SendTaskStates.Canceled;
                }
            }
            SendManager.SendStateChangedEvent();
            return accepted > 0;
        }

        /// <summary>Streams every accepted file with v2.2 upload; errors never become Done.</summary>
        public static async Task SendSendTasksAsync(CancellationToken preparationToken = default(CancellationToken))
        {
            var peer = CurrentPeer;
            var sessionId = CurrentSessionId;
            if (peer == null || string.IsNullOrEmpty(sessionId))
            {
                foreach (var task in SendTasks)
                    if (task.TaskState == SendTask.SendTaskStates.Waiting)
                        task.TaskState = SendTask.SendTaskStates.Error;
                SendManager.SendStateChangedEvent();
                return;
            }

            var cts = CancellationTokenSource.CreateLinkedTokenSource(preparationToken);
            _sendCancellation = cts;
            var wasCancelled = false;
            try
            {
                foreach (var task in SendTasks.ToList())
                {
                    if (string.IsNullOrEmpty(task.File.TransferToken))
                    {
                        if (task.TaskState == SendTask.SendTaskStates.Waiting)
                            task.TaskState = SendTask.SendTaskStates.Error;
                        SendManager.SendStateChangedEvent();
                        continue;
                    }
                    try
                    {
                        cts.Token.ThrowIfCancellationRequested();
                        task.TaskState = SendTask.SendTaskStates.Sending;
                        task.TransferProgress = 0;
                        task.ErrorMessage = null;
                        SendManager.SendStateChangedEvent();
                        var progress = new UploadProgressReporter(task);
                        if (task.StorageFile != null)
                        {
                            using (var randomAccess = await task.StorageFile.OpenAsync(FileAccessMode.Read))
                            using (var stream = randomAccess.AsStreamForRead())
                            {
                                await LocalSendRuntime.Client.UploadAsync(peer, sessionId, task.File.Id,
                                    task.File.TransferToken, stream, task.File.Size, progress, cts.Token);
                            }
                        }
                        else
                        {
                            var bytes = Encoding.UTF8.GetBytes(task.File.Text ?? "");
                            using (var stream = new MemoryStream(bytes))
                            {
                                await LocalSendRuntime.Client.UploadAsync(peer, sessionId, task.File.Id,
                                    task.File.TransferToken, stream, bytes.Length, progress, cts.Token);
                            }
                        }
                        task.TaskState = SendTask.SendTaskStates.Done;
                        task.TransferProgress = 100;
                    }
                    catch (OperationCanceledException) when (cts.IsCancellationRequested)
                    {
                        task.TaskState = SendTask.SendTaskStates.Canceled;
                        wasCancelled = true;
                    }
                    catch (Exception ex)
                    {
                        task.TaskState = SendTask.SendTaskStates.Error;
                        task.ErrorMessage = ex.Message;
                        Debug.WriteLine("LocalSend upload failed for " + task.File.FileName + ": " + ex.Message);
                    }
                    SendManager.SendStateChangedEvent();
                    if (wasCancelled)
                        break;
                }
            }
            finally
            {
                if (wasCancelled || cts.IsCancellationRequested)
                {
                    wasCancelled = true;
                    foreach (var task in SendTasks)
                    {
                        if (task.TaskState == SendTask.SendTaskStates.Waiting ||
                            task.TaskState == SendTask.SendTaskStates.Sending)
                            task.TaskState = SendTask.SendTaskStates.Canceled;
                    }
                    try
                    {
                        await LocalSendRuntime.Client.CancelAsync(peer, sessionId);
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine("LocalSend cancel RPC failed: " + ex.Message);
                    }
                }
                if (ReferenceEquals(_sendCancellation, cts))
                    _sendCancellation = null;
                cts.Dispose();
                SendManager.SendStateChangedEvent();
            }
        }

        private sealed class UploadProgressReporter : IProgress<long>
        {
            private readonly SendTask _task;
            private int _lastPercent = -1;

            public UploadProgressReporter(SendTask task)
            {
                _task = task;
            }

            public void Report(long bytesSent)
            {
                var size = _task.File.Size;
                var progress = size <= 0 ? 100 : Math.Min(100.0, bytesSent * 100.0 / size);
                var percent = (int)Math.Round(progress);
                if (percent != _lastPercent)
                {
                    _lastPercent = percent;
                    _task.TransferProgress = progress;
                    SendManager.SendStateChangedEvent();
                }
            }
        }
    }
}
