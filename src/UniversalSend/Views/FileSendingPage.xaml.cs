using System;
using System.Collections.Generic;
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
        private readonly List<SendTask> _boundTasks = new List<SendTask>();
        private AutoFinishCountdown _autoFinish;
        private string _finishButtonBaseText;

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
            _finishButtonBaseText = FinishButtonText.Text;
            _autoFinish = new AutoFinishCountdown(ShowAutoFinishCount, FinishFromAutoFinish);
            VerifyDeviceButton.Visibility = Device != null && Device.CanVerify
                ? Visibility.Visible
                : Visibility.Collapsed;
            SendManager.SendStateChanged += SendManager_SendStateChanged;
            UpdateUI();
            MainProgressBar.Maximum = 100;
            _ = StartTaskAsync();
        }

        protected override void OnNavigatedFrom(NavigationEventArgs e)
        {
            StopAutoFinishTimer();
            _isActive = false;
            if (_pageCts != null)
            {
                try { _pageCts.Cancel(); } catch { }
            }
            SendManager.SendStateChanged -= SendManager_SendStateChanged;
            if (ShareOperationSession.IsActive)
                ShareOperationSession.Cancel();
            base.OnNavigatedFrom(e);
        }

        private async Task StartTaskAsync()
        {
            if (Device == null)
            {
                PrepareLabel.Text = LocalizeManager.GetLocalizedString("FileSendingPage_MissingTargetDevice");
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
                            PrepareLabel.Text = LocalizeManager.GetLocalizedString("FileSendingPage_NoFilesAccepted");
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
                            PrepareLabel.Text = LocalizeManager.GetLocalizedString("FileSendingPage_TooManyPinAttempts");
                            return;
                        }
                        var entered = await PromptPinAsync(ex.ServerMessage);
                        if (!_isActive)
                            return;
                        if (entered == null)
                        {
                            PrepareLabel.Text = LocalizeManager.GetLocalizedString("FileSendingPage_SendCanceled");
                            return;
                        }
                        pin = entered;
                        pinAttempts++;
                        continue;
                    }
                    if (ex.StatusCode == 403)
                        PrepareLabel.Text = LocalizeManager.GetLocalizedString("FileSendingPage_RequestRejected");
                    else if (ex.StatusCode == 409)
                        PrepareLabel.Text = LocalizeManager.GetLocalizedString("FileSendingPage_RecipientBusy");
                    else if (ex.StatusCode == 429)
                        PrepareLabel.Text = LocalizeManager.GetLocalizedString("FileSendingPage_TooManyPinAttempts");
                    else
                        PrepareLabel.Text = string.Format(
                            LocalizeManager.GetLocalizedString("FileSendingPage_StartFailed"), ex.Message);
                    return;
                }
                catch (Exception ex)
                {
                    if (_isActive)
                        PrepareLabel.Text = string.Format(
                            LocalizeManager.GetLocalizedString("FileSendingPage_ConnectFailed"), ex.Message);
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
            var box = new PasswordBox
            {
                PlaceholderText = LocalizeManager.GetLocalizedString("FileSendingPage_PinPlaceholder"),
            };
            var panel = new StackPanel();
            panel.Children.Add(new TextBlock
            {
                Text = LocalizeManager.GetLocalizedString("FileSendingPage_PinHint"),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 8),
            });
            panel.Children.Add(box);
            var dialog = new ContentDialog
            {
                Title = string.Equals(serverMessage, "PIN required", StringComparison.Ordinal)
                    ? LocalizeManager.GetLocalizedString("FileSendingPage_PinRequiredTitle")
                    : LocalizeManager.GetLocalizedString("FileSendingPage_IncorrectPinTitle"),
                Content = panel,
                PrimaryButtonText = LocalizeManager.GetLocalizedString("FileSendingPage_ContinueSending"),
                CloseButtonText = LocalizeManager.GetLocalizedString("Common_Cancel"),
                DefaultButton = ContentDialogButton.Primary,
            };
            var result = await dialog.ShowAsync();
            return result == ContentDialogResult.Primary && !string.IsNullOrEmpty(box.Password) ? box.Password : null;
        }

        private void VerifyDeviceButton_Click(object sender, RoutedEventArgs e)
        {
            if (Device == null || !Device.CanVerify)
                return;
            Frame.Navigate(typeof(VerifyPage), new VerifyPageParameters
            {
                PeerAlias = Device.Alias,
                PeerFingerprint = Device.Fingerprint,
                PeerProtocol = Device.HttpProtocol,
            });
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
            if (!SameTasks(tasks))
            {
                _boundTasks.Clear();
                _boundTasks.AddRange(tasks);
                FileSendingListView.ItemsSource = null;
                FileSendingListView.ItemsSource = tasks;
            }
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
                PageHeader.Text = LocalizeManager.GetLocalizedString("FileSendingPage_SendingFiles");
                ProgressBarLabel.Text = string.Format(
                    LocalizeManager.GetLocalizedString("FileSendingPage_CompletedCount"), done, total);
            }
            else if (done == total)
            {
                PageHeader.Text = LocalizeManager.GetLocalizedString("FileSendingPage_SendComplete");
                ProgressBarLabel.Text = LocalizeManager.GetLocalizedString("FileSendingPage_AllDone");
            }
            else if (canceled > 0 && done == 0 && errors == 0)
            {
                PageHeader.Text = LocalizeManager.GetLocalizedString("FileSendingPage_TransferCanceled");
                ProgressBarLabel.Text = LocalizeManager.GetLocalizedString("FileSendingPage_Canceled");
            }
            else
            {
                PageHeader.Text = LocalizeManager.GetLocalizedString(done > 0
                    ? "FileSendingPage_SomeFilesFailed"
                    : "FileSendingPage_SendFailed");
                var firstError = tasks.FirstOrDefault(task => !string.IsNullOrEmpty(task.ErrorMessage));
                ProgressBarLabel.Text = firstError == null
                    ? string.Format(
                        LocalizeManager.GetLocalizedString("FileSendingPage_SuccessFailureCount"),
                        done, total, total - done, total)
                    : string.Format(
                        LocalizeManager.GetLocalizedString("FileSendingPage_SuccessWithError"),
                        done, total, firstError.ErrorMessage);
            }
            if (terminal == total && total > 0)
            {
                if (done == total)
                    ShareOperationSession.Complete();
                else if (errors > 0)
                    ShareOperationSession.Fail(LocalizeManager.GetLocalizedString("Share_TransferIncomplete"));
                else
                    ShareOperationSession.Cancel();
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

        private bool SameTasks(List<SendTask> tasks)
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
            StopAutoFinishTimer();
            SendTaskManager.SendTasks.Clear();
            if (Frame.CanGoBack)
                Frame.GoBack();
        }
    }
}
