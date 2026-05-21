using System.Windows;
using System.Windows.Controls;
using YP01.Helpers;
using YP01.Services;

namespace YP01.Views
{
    public partial class FrozenWarningView : UserControl
    {
        public FrozenWarningView()
        {
            InitializeComponent();
            Loaded += (_, __) =>
                ReasonText.Text = DataService.GetFreezeReasonForUser(AppState.CurrentUser.UserId);
        }

        private void Appeal_Click(object sender, RoutedEventArgs e)
        {
            var reason = InputDialog.Show("Причина оспаривания", Window.GetWindow(this));
            if (reason == null) return;
            if (UiFeedback.ShowIfError(DataService.SubmitUnfreezeRequest(AppState.CurrentUser.UserId,
                AppConstants.TargetUser, AppState.CurrentUser.UserId, reason)))
                return;
            MessageBox.Show("Заявка отправлена.", AppConstants.AppTitle);
        }
    }
}
