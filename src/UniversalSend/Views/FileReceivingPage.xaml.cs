using System;
using System.Collections.Generic;
using System.Linq;
using UniversalSend.Models;
using UniversalSend.Models.Tasks;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;

namespace UniversalSend.Views
{
    public sealed partial class FileReceivingPage : Page
    {
        private readonly List<ReceiveTask> _boundTasks = new List<ReceiveTask>();
        private AutoFinishCountdown _autoFinish;
        private string _finishButtonBaseText;

        public FileReceivingPage()
        {
            this.InitializeComponent();
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            _finishButtonBaseText = FinishButtonText.Text;
            _autoFinish = new AutoFinishCountdown(ShowAutoFinishCount, FinishFromAutoFinish);
            LocalSendRuntime.ReceiveStateChanged += LocalSendRuntime_ReceiveStateChanged;
            UpdateUI();
        }

        protected override void OnNavigatedFrom(NavigationEventArgs e)
        {
            StopAutoFinishTimer();
            LocalSendRuntime.ReceiveStateChanged -= LocalSendRuntime_ReceiveStateChanged;
            base.OnNavigatedFrom(e);
        }

        private async void LocalSendRuntime_ReceiveStateChanged()
        {
            try
            {
                await Dispatcher.RunAsync(CoreDispatcherPriority.Normal, UpdateUI);
            }
            catch { }
        }

        public void UpdateUI()
        {
            var tasks = ReceiveTaskManager.ReceivingTasks;
            if (!SameTasks(tasks))
            {
                _boundTasks.Clear();
                _boundTasks.AddRange(tasks);
                FileReceivingListView.ItemsSource = null;
                FileReceivingListView.ItemsSource = tasks;
            }
            var total = tasks.Count;
            var done = tasks.Count(task => task.TaskState == ReceiveTask.ReceiveTaskStates.Done);
            var canceled = tasks.Count(task => task.TaskState == ReceiveTask.ReceiveTaskStates.Canceled);
            var errors = tasks.Count(task => task.TaskState == ReceiveTask.ReceiveTaskStates.Error);
            var terminal = tasks.Count(task =>
                task.TaskState == ReceiveTask.ReceiveTaskStates.Done ||
                task.TaskState == ReceiveTask.ReceiveTaskStates.Canceled ||
                task.TaskState == ReceiveTask.ReceiveTaskStates.Error);

            MainProgressBar.Maximum = 100;
            MainProgressBar.Value = total == 0 ? 0 : tasks.Average(task => task.TransferProgress);
            MainProgressBar.ShowError = terminal == total && total > 0 && done != total && canceled == 0;
            CancelButton.Visibility = terminal < total || total == 0 ? Visibility.Visible : Visibility.Collapsed;
            FinishButton.Visibility = terminal == total && total > 0 ? Visibility.Visible : Visibility.Collapsed;
            if (total == 0)
            {
                PageHeader.Text = LocalizeManager.GetLocalizedString("FileReceivingPage_WaitingForFiles");
                ProgressBarLabel.Text = "";
            }
            else if (terminal < total)
            {
                PageHeader.Text = LocalizeManager.GetLocalizedString("FileReceivingPage_ReceivingFiles");
                ProgressBarLabel.Text = string.Format(
                    LocalizeManager.GetLocalizedString("FileReceivingPage_CompletedCount"), done, total);
            }
            else if (done == total)
            {
                PageHeader.Text = LocalizeManager.GetLocalizedString("FileReceivingPage_ReceiveComplete");
                ProgressBarLabel.Text = LocalizeManager.GetLocalizedString("FileReceivingPage_AllDone");
            }
            else if (canceled > 0 && done == 0 && errors == 0)
            {
                PageHeader.Text = LocalizeManager.GetLocalizedString("FileReceivingPage_TransferCanceled");
                ProgressBarLabel.Text = LocalizeManager.GetLocalizedString("FileReceivingPage_Canceled");
            }
            else
            {
                PageHeader.Text = LocalizeManager.GetLocalizedString(done > 0
                    ? "FileReceivingPage_SomeFilesFailed"
                    : "FileReceivingPage_ReceiveFailed");
                ProgressBarLabel.Text = string.Format(
                    LocalizeManager.GetLocalizedString("FileReceivingPage_SuccessFailureCount"),
                    done, total, total - done, total);
            }
            UpdateAutoFinish(total, done, errors, terminal);
        }

        private void UpdateAutoFinish(int total, int done, int errors, int terminal)
        {
            var enabled = Settings.GetBoolSetting(Settings.Receive_AutoFinish, false);
            if (enabled && total > 0 && terminal == total && errors == 0 && done > 0)
                _autoFinish.Start();
            else
                StopAutoFinishTimer();
        }

        private void ShowAutoFinishCount(int remaining)
        {
            if (string.IsNullOrEmpty(_finishButtonBaseText))
                _finishButtonBaseText = LocalizeManager.GetLocalizedString("Common_DoneLabel.Text");
            FinishButtonText.Text = _finishButtonBaseText + " (" + remaining + ")";
        }

        private void StopAutoFinishTimer()
        {
            if (_autoFinish == null || !_autoFinish.IsRunning)
                return;
            _autoFinish.Stop();
            FinishButtonText.Text = string.IsNullOrEmpty(_finishButtonBaseText)
                ? LocalizeManager.GetLocalizedString("Common_DoneLabel.Text")
                : _finishButtonBaseText;
        }

        private void FinishFromAutoFinish()
        {
            StopAutoFinishTimer();
            FinishButton_Click(this, null);
        }

        private bool SameTasks(List<ReceiveTask> tasks)
        {
            if (_boundTasks.Count != tasks.Count)
                return false;
            for (var i = 0; i < tasks.Count; i++)
            {
                if (!ReferenceEquals(_boundTasks[i], tasks[i]))
                    return false;
            }
            return true;
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            LocalSendRuntime.CancelIncomingUpload();
            foreach (var task in ReceiveTaskManager.ReceivingTasks)
            {
                if (task.TaskState == ReceiveTask.ReceiveTaskStates.Waiting ||
                    task.TaskState == ReceiveTask.ReceiveTaskStates.Receiving)
                {
                    task.TaskState = ReceiveTask.ReceiveTaskStates.Canceled;
                }
            }
            UpdateUI();
        }

        private void FinishButton_Click(object sender, RoutedEventArgs e)
        {
            StopAutoFinishTimer();
            ReceiveTaskManager.ReceivingTasks.Clear();
            RuntimeLog.Write("Receiving finish; backstack=" +
                              string.Join(">", Frame.BackStack.Select(entry => entry.SourcePageType.Name)));
            if (Frame.CanGoBack)
                Frame.GoBack();
        }
    }
}
