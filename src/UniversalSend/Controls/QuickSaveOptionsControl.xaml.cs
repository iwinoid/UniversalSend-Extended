using UniversalSend.Models;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace UniversalSend.Controls
{
    public sealed partial class QuickSaveOptionsControl : UserControl
    {
        public QuickSaveOptionsControl()
        {
            InitializeComponent();
            SyncSelection();
        }

        private void SyncSelection()
        {
            var mode = ReceiveManager.QuickSave;
            OffButton.IsChecked = mode == ReceiveManager.QuickSaveMode.Off;
            FavoritesButton.IsChecked = mode == ReceiveManager.QuickSaveMode.Favorites;
            OnButton.IsChecked = mode == ReceiveManager.QuickSaveMode.On;
        }

        private void OffButton_Click(object sender, RoutedEventArgs e)
        {
            ReceiveManager.QuickSave = ReceiveManager.QuickSaveMode.Off;
            SyncSelection();
        }

        private void OnButton_Click(object sender, RoutedEventArgs e)
        {
            ReceiveManager.QuickSave = ReceiveManager.QuickSaveMode.On;
            SyncSelection();
        }

        private void FavoritesButton_Click(object sender, RoutedEventArgs e)
        {
            ReceiveManager.QuickSave = ReceiveManager.QuickSaveMode.Favorites;
            SyncSelection();
        }
    }
}
