using System.Windows;

namespace YP01.Helpers
{
    public static class InputDialog
    {
        public static string Show(string prompt, Window owner)
        {
            var dlg = new Window
            {
                Title = prompt,
                Width = 400,
                Height = 180,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = owner
            };
            var panel = new System.Windows.Controls.StackPanel { Margin = new Thickness(16) };
            var box = new System.Windows.Controls.TextBox { Height = 60, TextWrapping = TextWrapping.Wrap, AcceptsReturn = true };
            string result = null;
            var ok = new System.Windows.Controls.Button { Content = "OK", Height = 28, Margin = new Thickness(0, 8, 0, 0) };
            var cancel = new System.Windows.Controls.Button { Content = "Отмена", Height = 28, Margin = new Thickness(8, 8, 0, 0) };
            var buttons = new System.Windows.Controls.StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };
            ok.Click += (_, __) => { result = box.Text; dlg.DialogResult = true; };
            cancel.Click += (_, __) => dlg.Close();
            buttons.Children.Add(ok);
            buttons.Children.Add(cancel);
            panel.Children.Add(new System.Windows.Controls.TextBlock { Text = prompt });
            panel.Children.Add(box);
            panel.Children.Add(buttons);
            dlg.Content = panel;
            dlg.ShowDialog();
            return result;
        }
    }
}
