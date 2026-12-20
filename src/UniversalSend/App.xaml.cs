using System;
using UniversalSend.Models;
using UniversalSend.Views;
using Windows.ApplicationModel.Activation;
using Windows.ApplicationModel.DataTransfer.ShareTarget;
using Windows.Storage.Pickers.Provider;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;

namespace UniversalSend
{
    sealed partial class App : Application
    {
        private Frame _rootFrame;

        public App()
        {
            InitializeComponent();
        }

        protected override void OnLaunched(LaunchActivatedEventArgs e)
        {
            _rootFrame = Window.Current.Content as Frame;
            if (_rootFrame == null)
            {
                _rootFrame = new Frame();
                _rootFrame.NavigationFailed += OnNavigationFailed;
                _rootFrame.Navigated += RootFrame_Navigated;
                SystemNavigationManager.GetForCurrentView().BackRequested += App_BackRequested;
                Window.Current.Content = _rootFrame;
            }

            if (e.PrelaunchActivated == false)
            {
                if (_rootFrame.Content == null)
                    _rootFrame.Navigate(typeof(MainPage), e.Arguments);
                Window.Current.Activate();
            }
        }

        private static bool ShowsBackButton(object content)
        {
            return content is HistoryPage || content is ExplorerPage || content is VerifyPage || content is WebSharePage;
        }

        private void RootFrame_Navigated(object sender, NavigationEventArgs e)
        {
            var visible = _rootFrame != null && _rootFrame.CanGoBack && ShowsBackButton(_rootFrame.Content);
            SystemNavigationManager.GetForCurrentView().AppViewBackButtonVisibility =
                visible ? AppViewBackButtonVisibility.Visible : AppViewBackButtonVisibility.Collapsed;
        }

        private void App_BackRequested(object sender, BackRequestedEventArgs e)
        {
            if (_rootFrame != null && _rootFrame.CanGoBack && ShowsBackButton(_rootFrame.Content))
            {
                e.Handled = true;
                _rootFrame.GoBack();
            }
        }

        private void OnNavigationFailed(object sender, NavigationFailedEventArgs e)
        {
            throw new Exception("Failed to load Page " + e.SourcePageType.FullName);
        }

        protected override void OnFileOpenPickerActivated(FileOpenPickerActivatedEventArgs args)
        {
            Settings.InitUserSettings();
            NavigatePicker(typeof(ExplorerPage), args.FileOpenPickerUI);
        }

        protected override void OnFileSavePickerActivated(FileSavePickerActivatedEventArgs args)
        {
            Settings.InitUserSettings();
            NavigatePicker(typeof(ExplorerPage), args.FileSavePickerUI);
        }

        private static void NavigatePicker(Type pageType, object parameter)
        {
            var frame = Window.Current.Content as Frame;
            if (frame == null)
            {
                frame = new Frame();
                Window.Current.Content = frame;
            }
            frame.Navigate(pageType, parameter);
            Window.Current.Activate();
        }

        protected override void OnShareTargetActivated(ShareTargetActivatedEventArgs args)
        {
            NavigatePicker(typeof(MainPage), args.ShareOperation);
        }
    }
}
