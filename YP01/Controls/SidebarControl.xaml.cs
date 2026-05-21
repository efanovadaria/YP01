using System;
using System.Windows;
using System.Windows.Controls;
using YP01.Services;
using YP01.Windows;

namespace YP01.Controls
{
    public partial class SidebarControl : UserControl
    {
        public event Action<string> NavigationRequested;

        public SidebarControl()
        {
            InitializeComponent();
            Loaded += (_, __) => RefreshVisibility();
            AppState.NavigationChanged += RefreshVisibility;
        }

        public void RefreshVisibility()
        {
            BtnAuthor.Visibility = AppState.IsAuthor ? Visibility.Visible : Visibility.Collapsed;
            BtnAdmin.Visibility = AppState.IsAdmin ? Visibility.Visible : Visibility.Collapsed;
            BtnFrozen.Visibility = AppState.IsFrozen ? Visibility.Visible : Visibility.Collapsed;
        }

        private void Nav_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string tag)
                NavigationRequested?.Invoke(tag);
        }

        private void Logout_Click(object sender, RoutedEventArgs e)
        {
            AppState.Clear();
            var login = new LoginWindow();
            login.Show();
            Window.GetWindow(this)?.Close();
        }
    }
}
