using System;
using System.Collections.Generic;
using System.ComponentModel;
using UniversalSend.Models.Data;

namespace UniversalSend.Models.Tasks
{
    public class ReceiveTask
    {
        public UniversalSendFile file { get; set; }

        public enum ReceiveTaskStates
        {
            [Description("等待")]
            Waiting,
            [Description("正在传输")]
            Receiving,
            [Description("已取消")]
            Canceled,
            [Description("错误")]
            Error,
            [Description("完成")]
            Done,
        }

        public ReceiveTaskStates TaskState { get; set; } = ReceiveTaskStates.Waiting;

        public double TransferProgress { get; set; }

        public string ErrorMessage { get; set; }

        public string ProgressText
        {
            get
            {
                if (TaskState == ReceiveTaskStates.Done)
                    return "100%";
                if (TaskState == ReceiveTaskStates.Waiting)
                    return "";
                return Math.Max(0, Math.Min(100, (int)Math.Round(TransferProgress))) + "%";
            }
        }
    }

    public class ReceiveTaskManager
    {
        public static List<ReceiveTask> ReceivingTasks { get; private set; } = new List<ReceiveTask>();
    }
}
