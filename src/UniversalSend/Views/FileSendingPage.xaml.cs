using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UniversalSend.Controls;
using UniversalSend.Models;
using UniversalSend.Models.Data;
using UniversalSend.Models.Protocol;
using UniversalSend.Models.Tasks;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;

namespace UniversalSend.Views
{
    public sealed partial class FileSendingPage : Page
    {
        private Device Device { get; set; }

        private CancellationTokenSource _pageCts;
        private bool _isActive;

        public FileSendingPage()
        {
            InitializeComponent();
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            Device = e.Parameter as Device;
            _isActive = true;
            _pageCts = new CancellationTokenSource();
            SendManager.SendStateChanged += SendManager_SendStateChanged;
            UpdateUI();
            MainProgressBar.Maximum = 100;
            _ = StartTaskAsync();
        }

        protected override void OnNavigatedFrom(NavigationEventArgs e)
        {
            _isActive = false;
            if (_pageCts != null)
            {
                try { _pageCts.Cancel(); } catch { }
            }
            SendManager.SendStateChanged -= SendManager_SendStateChanged;
            base.OnNavigatedFrom(e);
        }

        private async Task StartTaskAsync()
        {
            if (Device == null)
            {
                PrepareLabel.Text = "缺少目标设备信息。";
                return;
            }
            LocalDeviceGrid.Children.Add(new DeviceItemControl(ProgramData.LocalDevice));
            ReceiveDeviceGrid.Children.Add(new DeviceItemControl(Device));
            string pin = null;
            var pinAttempts = 0;
            while (true)
            {
                if (!_isActive)
                    return;
                try
                {
                    var accepted = await SendTaskManager.SendSendRequestAsync(Device, pin, _pageCts.Token);
                    if (!accepted)
                    {
                        if (_isActive)
                            PrepareLabel.Text = "接收方没有接受任何文件。";
                        return;
                    }
                    break;
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                catch (LocalSendException ex)
                {
                    if (!_isActive)
                        return;
                    if (ex.StatusCode == 401)
                    {
                        if (pinAttempts >= 3)
                        {
                            PrepareLabel.Text = "PIN 尝试次数过多，请稍后再试。";
                            return;
                        }
                        var entered = await PromptPinAsync(ex.ServerMessage);
                        if (!_isActive)
                            return;
                        if (entered == null)
                        {
                            PrepareLabel.Text = "已取消发送。";
                            return;
                        }
                        pin = entered;
                        pinAttempts++;
                        continue;
                    }
                    if (ex.StatusCode == 403)
                        PrepareLabel.Text = "接收方拒绝了传输请求。";
                    else if (ex.StatusCode == 409)
                        PrepareLabel.Text = "接收方正忙，请稍后重试。";
                    else if (ex.StatusCode == 429)
                        PrepareLabel.Text = "PIN 尝试次数过多，请稍后再试。";
                    else
                        PrepareLabel.Text = "无法开始传输：" + ex.Message;
                    return;
                }
                catch (Exception ex)
                {
                    if (_isActive)
                        PrepareLabel.Text = "无法连接接收方：" + ex.Message;
                    return;
                }
            }

            if (!_isActive)
            {
                // The receiver may have accepted the prepare request just as the user left.
                // Run the cancelled send path so the receiver's session is released.
                await SendTaskManager.SendSendTasksAsync(_pageCts.Token);
                return;
            }
            PrepareControls.Visibility = Visibility.Collapsed;
            SendingControls.Visibility = Visibility.Visible;
            UpdateUI();
            await SendTaskManager.SendSendTasksAsync(_pageCts.Token);
        }

        private async Task<string> PromptPinAsync(string serverMessage)
        {
            var box = new PasswordBox { PlaceholderText = "6 位 PIN", MaxLength = 16 };
            var panel = new StackPanel();
            panel.Children.Add(new TextBlock
            {
                Text = "PIN 只用于本次传输，不会保存。",
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 8),
            });
            panel.Children.Add(box);
            var dialog = new ContentDialog
            {
                Title = string.Equals(serverMessage, "PIN required", StringComparison.Ordinal)
                    ? "接收方需要 PIN"
                    : "PIN 不正确，请重试",
                Content = panel,
                PrimaryButtonText = "继续发送",
                CloseButtonText = "取消",
                DefaultButton = ContentDialogButton.Primary,
            };
            var result = await dialog.ShowAsync();
            return result == ContentDialogResult.Primary && !string.IsNullOrEmpty(box.Password) ? box.Password : null;
        }

        private async void SendManager_SendStateChanged(object sender, EventArgs e)
        {
            if (!_isActive)
                return;
            try
            {
                await Dispatcher.RunAsync(CoreDispatcherPriority.Normal, UpdateUI);
            }
            catch { }
        }

        private void UpdateUI()
        {
            var tasks = SendTaskManager.SendTasks;
            FileSendingListView.ItemsSource = null;
            FileSendingListView.ItemsSource = tasks;
            var total = tasks.Count;
            var done = tasks.Count(task => task.TaskState == SendTask.SendTaskStates.Done);
            var errors = tasks.Count(task => task.TaskState == SendTask.SendTaskStates.Error);
            var canceled = tasks.Count(task => task.TaskState == SendTask.SendTaskStates.Canceled);
            var terminal = tasks.Count(task =>
                task.TaskState == SendTask.SendTaskStates.Done ||
                task.TaskState == SendTask.SendTaskStates.Error ||
                task.TaskState == SendTask.SendTaskStates.Canceled);
            MainProgressBar.Maximum = 100;
            MainProgressBar.Value = total == 0 ? 0 : tasks.Average(task => task.TransferProgress);
            MainProgressBar.ShowError = terminal == total && total > 0 && done != total && canceled == 0;
            CancelButton.Visibility = terminal < total || total == 0 ? Visibility.Visible : Visibility.Collapsed;
            FinishButton.Visibility = terminal == total && total > 0 ? Visibility.Visible : Visibility.Collapsed;
            if (SendingControls.Visibility != Visibility.Visible && total > 0 && terminal < total)
                CancelButton.Visibility = Visibility.Collapsed;

            if (total == 0)
            {
                ProgressBarLabel.Text = "";
            }
            else if (terminal < total)
            {
                PageHeader.Text = "正在发送文件……";
                ProgressBarLabel.Text = $"已完成 {done}/{total}";
            }
            else if (done == total)
            {
                PageHeader.Text = "发送完成";
                ProgressBarLabel.Text = "已完成";
            }
            else if (canceled > 0 && done == 0 && errors == 0)
            {
                PageHeader.Text = "传输已取消";
                ProgressBarLabel.Text = "已取消";
            }
            else
            {
                PageHeader.Text = done > 0 ? "部分文件发送失败" : "发送失败";
                var firstError = tasks.FirstOrDefault(task => !string.IsNullOrEmpty(task.ErrorMessage));
                ProgressBarLabel.Text = firstError == null
                    ? $"成功 {done}/{total}，失败或取消 {total - done}/{total}"
                    : $"成功 {done}/{total}：" + firstError.ErrorMessage;
            }
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            if (SendingControls.Visibility == Visibility.Visible)
            {
                CancelButton.IsEnabled = false;
                SendTaskManager.CancelSending();
                return;
            }
            if (_pageCts != null)
            {
                try { _pageCts.Cancel(); } catch { }
            }
            if (Frame.CanGoBack)
                Frame.GoBack();
        }

        private void FinishButton_Click(object sender, RoutedEventArgs e)
        {
            SendTaskManager.SendTasks.Clear();
            if (Frame.CanGoBack)
                Frame.GoBack();
        }
    }
}
