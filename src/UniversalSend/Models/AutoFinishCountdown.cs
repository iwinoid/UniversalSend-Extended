using System;
using Windows.UI.Xaml;

namespace UniversalSend.Models
{
    public sealed class AutoFinishCountdown
    {
        private readonly DispatcherTimer _timer;
        private readonly Action<int> _onTick;
        private readonly Action _onFinished;
        private int _remaining;

        public AutoFinishCountdown(Action<int> onTick, Action onFinished)
        {
            _onTick = onTick;
            _onFinished = onFinished;
            _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _timer.Tick += Timer_Tick;
        }

        public bool IsRunning
        {
            get { return _timer.IsEnabled; }
        }

        public void Start()
        {
            if (_timer.IsEnabled)
                return;
            _remaining = 3;
            _onTick(_remaining);
            _timer.Start();
        }

        public void Stop()
        {
            if (_timer.IsEnabled)
                _timer.Stop();
        }

        private void Timer_Tick(object sender, object e)
        {
            _remaining--;
            if (_remaining <= 0)
            {
                _timer.Stop();
                _onFinished();
                return;
            }
            _onTick(_remaining);
        }
    }
}
