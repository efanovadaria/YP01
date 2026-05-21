using System.Linq;
using System.Windows;
using System.Windows.Controls;
using YP01;
using YP01.Helpers;
using YP01.Services;

namespace YP01.Views
{
    public partial class AdminView : UserControl
    {
        public AdminView()
        {
            InitializeComponent();
            Loaded += (_, __) => Reload();
        }

        public void Reload()
        {
            try
            {
                ComplaintsGrid.ItemsSource = DataService.GetComplaints().Select(c => new
                {
                    c.ComplaintId,
                    c.TargetType,
                    c.TargetId,
                    c.Reason,
                    UserName = c.Users?.DisplayName
                }).ToList();

                UnfreezeGrid.ItemsSource = DataService.GetUnfreezeRequests(AppConstants.StatusPending).Select(u => new
                {
                    u.UnfreezeId,
                    u.TargetType,
                    u.TargetId,
                    u.Reason,
                    User = u.Users?.DisplayName
                }).ToList();

                RoleReqGrid.ItemsSource = DataService.GetRoleRequests(AppConstants.StatusPending).Select(r => new
                {
                    r.RequestId,
                    User = r.Users?.DisplayName,
                    r.RequestedAt
                }).ToList();

                FrozenBooksGrid.ItemsSource = DataService.GetFrozenBookSummaries()
                    .Select(b => new { BookId = b.BookId, Title = b.Title }).ToList();

                FrozenUsersGrid.ItemsSource = DataService.GetUsers().Where(u => u.IsFrozen)
                    .Select(u => new { u.UserId, u.DisplayName, u.Login }).ToList();

                FrozenReviewsGrid.ItemsSource = DataService.GetFrozenReviews().Select(r => new
                {
                    r.ReviewId,
                    Book = r.Books?.Title,
                    User = r.Users?.DisplayName
                }).ToList();

                UsersGrid.ItemsSource = DataService.GetUsers();

                RoleCombo.ItemsSource = DataService.GetRoles();
            }
            catch (System.Exception ex)
            {
                UiFeedback.ShowIfError(DbHelper.FormatError(ex, "Загрузка панели администратора"));
            }
        }

        private void AcceptComplaint_Click(object sender, RoutedEventArgs e) => ProcessComplaint(true);
        private void RejectComplaint_Click(object sender, RoutedEventArgs e) => ProcessComplaint(false);
        private void AcceptUnfreeze_Click(object sender, RoutedEventArgs e) => ProcessUnfreeze(true);
        private void RejectUnfreeze_Click(object sender, RoutedEventArgs e) => ProcessUnfreeze(false);
        private void AcceptRole_Click(object sender, RoutedEventArgs e) => ProcessRoleReq(true);
        private void RejectRole_Click(object sender, RoutedEventArgs e) => ProcessRoleReq(false);

        private void ProcessComplaint(bool accept)
        {
            if (ComplaintsGrid.SelectedItem == null) return;
            dynamic row = ComplaintsGrid.SelectedItem;
            if (!UiFeedback.ShowIfError(DataService.ProcessComplaint((int)row.ComplaintId, accept)))
                Reload();
        }

        private void ProcessUnfreeze(bool accept)
        {
            if (UnfreezeGrid.SelectedItem == null) return;
            dynamic row = UnfreezeGrid.SelectedItem;
            if (!UiFeedback.ShowIfError(DataService.ProcessUnfreezeRequest((int)row.UnfreezeId, accept)))
                Reload();
        }

        private void ProcessRoleReq(bool accept)
        {
            if (RoleReqGrid.SelectedItem == null) return;
            dynamic row = RoleReqGrid.SelectedItem;
            if (!UiFeedback.ShowIfError(DataService.ProcessRoleRequest((int)row.RequestId, accept)))
                Reload();
        }

        private Users GetSelectedUser() => UsersGrid.SelectedItem as Users;

        private void SetRole_Click(object sender, RoutedEventArgs e)
        {
            var user = GetSelectedUser();
            if (user == null || RoleCombo.SelectedItem == null) return;
            if (!UiFeedback.ShowIfError(DataService.SetUserRole(user.UserId, ((Roles)RoleCombo.SelectedItem).RoleId)))
                Reload();
        }

        private void SetPassword_Click(object sender, RoutedEventArgs e)
        {
            var user = GetSelectedUser();
            if (user == null) return;
            var pwd = InputDialog.Show("Новый пароль", Window.GetWindow(this));
            if (pwd == null) return;
            if (UiFeedback.ShowIfError(DataService.SetUserPassword(user.UserId, pwd)))
                return;
            MessageBox.Show("Пароль изменён.", AppConstants.AppTitle);
        }

        private void FreezeUser_Click(object sender, RoutedEventArgs e)
        {
            var user = GetSelectedUser();
            if (user == null) return;
            if (!UiFeedback.ShowIfError(DataService.SetUserFrozen(user.UserId, true)))
                Reload();
        }

        private void UnfreezeUser_Click(object sender, RoutedEventArgs e)
        {
            var user = GetSelectedUser();
            if (user == null) return;
            if (!UiFeedback.ShowIfError(DataService.SetUserFrozen(user.UserId, false)))
                Reload();
        }
    }
}
