using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using UniversalSend.Models.Data;

namespace UniversalSend.Models.Tasks
{
    public class ReceiveTask : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;
        private UniversalSendFile _file;
        private ReceiveTaskStates _taskState = ReceiveTaskStates.Waiting;
        private double _transferProgress;
        private string _errorMessage;

        public UniversalSendFile file
        {
            get { return _file; }
            set
            {
                if (ReferenceEquals(_file, value))
                    return;
                _file = value;
                Raise();
            }
        }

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

        public ReceiveTaskStates TaskState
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
                if (TaskState == ReceiveTaskStates.Done)
                    return "100%";
                if (TaskState == ReceiveTaskStates.Waiting)
                    return "";
                return Math.Max(0, Math.Min(100, (int)Math.Round(TransferProgress))) + "%";
            }
        }

        public void NotifyFileNameChanged()
        {
            Raise(nameof(file));
        }

        private void Raise([CallerMemberName] string propertyName = null)
        {
            TaskChangeNotifier.Raise(PropertyChanged, this, propertyName);
        }
    }

    public class ReceiveTaskManager
    {
        public static List<ReceiveTask> ReceivingTasks { get; private set; } = new List<ReceiveTask>();
    }
}
