using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UniversalSend.Models.Data;
using UniversalSend.Models.HttpData;
using UniversalSend.Models.Protocol;
using UniversalSend.Models.Tasks;
using Windows.Data.Json;
using Windows.Storage;
using Windows.Storage.Streams;

namespace UniversalSend.Models.Tasks
{
    public class SendTask
    {
        public UniversalSendFile File { get; set; }

        public StorageFile StorageFile { get; set; }



        public enum ReceiveTaskStates
        {
            [Description("等待")]
            Wating,
            [Description("正在传输")]
            Sending,
            [Description("已取消")]
            Canceled,
            [Description("错误")]
            Error,
            [Description("完成")]
            Done
        }

        public ReceiveTaskStates TaskState { get; set; } = ReceiveTaskStates.Wating;

        public double TransferProgress { get; set; }

        public string ErrorMessage { get; set; }

        public string ProgressText
        {
            get
            {
                if (TaskState == ReceiveTaskStates.Done)
                    return "100%";
                if (TaskState == ReceiveTaskStates.Wating)
                    return "";
                return Math.Max(0, Math.Min(100, (int)Math.Round(TransferProgress))) + "%";
            }
        }
    }

    public class SendTaskManager
    {
        public static List<SendTask> SendTasks { get; private set; } = new List<SendTask>();
        
        public static SendTask CreateSendTaskFromFileRequestDataAndStorageFile(FileRequestData fileRequestData,StorageFile storageFile)
        {
            SendTask sendTask = new SendTask();
            UniversalSendFile universalSendFile = UniversalSendFileManager.GetUniversalSendFileFromFileRequestData(fileRequestData);//universalSendFile的Token等待接收方返回结果后补充
            sendTask.File = universalSendFile;
            sendTask.StorageFile = storageFile;
            return sendTask;
        }

        public static async Task CreateSendTasks(List<StorageFile>files)
        {
            SendTasks.Clear();
            //SendRequestData sendRequestData = await SendRequestDataManager.CreateSendRequestDataAsync(files);
            foreach(var file in files)
            {
                FileRequestData fileRequestData = await FileRequestDataManager.CreateFromStorageFileAsync(file);
                SendTasks.Add(CreateSendTaskFromFileRequestDataAndStorageFile(fileRequestData, file));
            }
            SendManager.SendCreatedEvent();
            
        }

        public static async Task<SendTask> CreateSendTask(StorageFile file)
        {

            //SendRequestData sendRequestData = await SendRequestDataManager.CreateSendRequestDataAsync(files);
            FileRequestData fileRequestData = await FileRequestDataManager.CreateFromStorageFileAsync(file);
            SendManager.SendCreatedEvent();
            return CreateSendTaskFromFileRequestDataAndStorageFile(fileRequestData, file);


        }

        public static SendTask CreateSendTask(String text)
        {

            SendTask sendTask = new SendTask();
            sendTask.File = UniversalSendFileManager.CreateUniversalSendFileFromText(text);
            SendManager.SendCreatedEvent();

            return sendTask;


        }

        public static string CurrentSessionId { get; private set; }

        public static LocalSendPeer CurrentPeer { get; private set; }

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
        public static async Task<bool> SendSendRequestAsync(Device destinationDevice, string pin = null)
        {
            if (destinationDevice == null)
                throw new ArgumentNullException(nameof(destinationDevice));
            var peer = LocalSendRuntime.ToPeer(destinationDevice);
            CurrentPeer = peer;
            CurrentSessionId = null;
            var request = new PrepareUploadRequestDto { Info = LocalSendRuntime.GetRegisterRequest() };
            foreach (var task in SendTasks)
            {
                task.File.TransferToken = null;
                task.TaskState = SendTask.ReceiveTaskStates.Wating;
                task.TransferProgress = 0;
                task.ErrorMessage = null;
                request.Files[task.File.Id] = new FileDto
                {
                    Id = task.File.Id,
                    FileName = task.File.FileName,
                    Size = task.File.Size,
                    FileType = ResolveMimeType(task),
                };
            }

            PrepareUploadResponseDto response;
            try
            {
                response = await LocalSendRuntime.Client.PrepareUploadAsync(peer, request, pin);
            }
            catch
            {
                CurrentSessionId = null;
                throw;
            }
            if (response == null || response.Files == null || response.Files.Count == 0)
            {
                foreach (var task in SendTasks)
                    task.TaskState = SendTask.ReceiveTaskStates.Canceled;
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
                    task.TaskState = SendTask.ReceiveTaskStates.Wating;
                    accepted++;
                }
                else
                {
                    task.File.TransferToken = null;
                    task.TaskState = SendTask.ReceiveTaskStates.Canceled;
                }
            }
            SendManager.SendStateChangedEvent();
            return accepted > 0;
        }

        /// <summary>Streams every accepted file with v2.2 upload; errors never become Done.</summary>
        public static async Task SendSendTasksAsync(Device destinationDevice)
        {
            var peer = CurrentPeer;
            var sessionId = CurrentSessionId;
            if (peer == null || string.IsNullOrEmpty(sessionId))
            {
                foreach (var task in SendTasks)
                    if (task.TaskState == SendTask.ReceiveTaskStates.Wating)
                        task.TaskState = SendTask.ReceiveTaskStates.Error;
                SendManager.SendStateChangedEvent();
                return;
            }

            var cts = new CancellationTokenSource();
            _sendCancellation = cts;
            var wasCancelled = false;
            SendManager.SendStartedEvent();
            try
            {
                foreach (var task in SendTasks.ToList())
                {
                    if (string.IsNullOrEmpty(task.File.TransferToken))
                    {
                        if (task.TaskState == SendTask.ReceiveTaskStates.Wating)
                            task.TaskState = SendTask.ReceiveTaskStates.Error;
                        SendManager.SendStateChangedEvent();
                        continue;
                    }
                    cts.Token.ThrowIfCancellationRequested();
                    task.TaskState = SendTask.ReceiveTaskStates.Sending;
                    task.TransferProgress = 0;
                    task.ErrorMessage = null;
                    SendManager.SendStateChangedEvent();
                    try
                    {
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
                        task.TaskState = SendTask.ReceiveTaskStates.Done;
                        task.TransferProgress = 100;
                    }
                    catch (OperationCanceledException) when (cts.IsCancellationRequested)
                    {
                        task.TaskState = SendTask.ReceiveTaskStates.Canceled;
                        wasCancelled = true;
                    }
                    catch (Exception ex)
                    {
                        task.TaskState = SendTask.ReceiveTaskStates.Error;
                        task.ErrorMessage = ex.Message;
                        Debug.WriteLine($"LocalSend upload failed for {task.File.FileName}: {ex.Message}");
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
                        if (task.TaskState == SendTask.ReceiveTaskStates.Wating ||
                            task.TaskState == SendTask.ReceiveTaskStates.Sending)
                            task.TaskState = SendTask.ReceiveTaskStates.Canceled;
                    }
                    try
                    {
                        await LocalSendRuntime.Client.CancelAsync(peer, sessionId);
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine("LocalSend cancel RPC failed: " + ex.Message);
                    }
                    SendManager.SendCanceledEvent();
                }
                if (ReferenceEquals(_sendCancellation, cts))
                    _sendCancellation = null;
                cts.Dispose();
                SendManager.SendStateChangedEvent();
            }
        }

        private static string ResolveMimeType(SendTask task)
        {
            return ProtocolHelpers.GetMimeType(task.File.FileName);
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
                _task.TransferProgress = size <= 0 ? 100 : Math.Min(100.0, bytesSent * 100.0 / size);
                var percent = (int)Math.Round(_task.TransferProgress);
                if (percent != _lastPercent)
                {
                    _lastPercent = percent;
                    SendManager.SendStateChangedEvent();
                }
            }
        }
    }
}
