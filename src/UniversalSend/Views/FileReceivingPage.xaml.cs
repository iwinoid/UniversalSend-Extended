using System;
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
        public FileReceivingPage()
        {
            this.InitializeComponent();
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            LocalSendRuntime.ReceiveStateChanged += LocalSendRuntime_ReceiveStateChanged;
            UpdateUI();
        }

        protected override void OnNavigatedFrom(NavigationEventArgs e)
        {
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
            FileReceivingListView.ItemsSource = null;
            FileReceivingListView.ItemsSource = tasks;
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
                PageHeader.Text = "等待接收文件……";
                ProgressBarLabel.Text = "";
            }
            else if (terminal < total)
            {
                PageHeader.Text = "正在接收文件……";
                ProgressBarLabel.Text = $"已完成 {done}/{total}";
            }
            else if (done == total)
            {
                PageHeader.Text = "接收完成";
                ProgressBarLabel.Text = "已完成";
            }
            else if (canceled > 0 && done == 0 && errors == 0)
            {
                PageHeader.Text = "传输已取消";
                ProgressBarLabel.Text = "已取消";
            }
            else
            {
                PageHeader.Text = done > 0 ? "部分文件接收失败" : "接收失败";
                ProgressBarLabel.Text = $"成功 {done}/{total}，失败或取消 {total - done}/{total}";
            }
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
            ReceiveTaskManager.ReceivingTasks.Clear();
            RuntimeLog.Write("Receiving finish; backstack=" +
                              string.Join(">", Frame.BackStack.Select(entry => entry.SourcePageType.Name)));
            if (Frame.CanGoBack)
                Frame.GoBack();
        }
    }
}
