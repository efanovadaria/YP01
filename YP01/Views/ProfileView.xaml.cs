using System.Linq;

using System.Threading.Tasks;

using System.Windows;

using System.Windows.Controls;

using YP01.Helpers;

using YP01.Services;



namespace YP01.Views

{

    public partial class ProfileView : UserControl

    {

        public ProfileView()

        {

            InitializeComponent();

            Loaded += (_, __) => Reload();

        }



        public void Reload()

        {

            var user = DataService.RefreshUser(AppState.CurrentUser.UserId) ?? AppState.CurrentUser;

            AppState.SetUser(user, DataService.GetRoleName(user.RoleId));



            NameText.Text = "Имя: " + user.DisplayName;

            LoginText.Text = "Логин: " + user.Login;

            EmailText.Text = "Email: " + user.Email;

            RoleText.Text = "Роль: " + AppState.CurrentRoleName;



            FrozenPanel.Visibility = user.IsFrozen ? Visibility.Visible : Visibility.Collapsed;

            if (user.IsFrozen)

                FreezeReasonText.Text = DataService.GetFreezeReasonForUser(user.UserId);



            UpdateAuthorRequestPanel(user.UserId);



            var reviews = DataService.GetUserReviewItems(user.UserId);

            ReviewsList.ItemsSource = reviews.Select(r => new

            {

                Header = $"{r.BookTitle} — ★{r.Rating} ({r.CreatedAt:dd.MM.yyyy})",

                Body = r.ReviewText

            }).ToList();

        }



        private void UpdateAuthorRequestPanel(int userId)

        {

            if (AppState.IsAuthor)

            {

                AuthorRequestPanel.Visibility = Visibility.Collapsed;

                return;

            }



            AuthorRequestPanel.Visibility = Visibility.Visible;

            var request = DataService.GetLatestRoleRequest(userId);

            if (request == null)

            {

                AuthorRequestStatusText.Text = "Вы ещё не подавали заявку. После одобрения администратором откроется раздел «Мои книги».";

                AuthorRequestBtn.IsEnabled = true;

                AuthorRequestBtn.Content = "Подать заявку на роль автора";

                return;

            }



            var status = DataService.FormatRoleRequestStatus(request.RequestStatus);

            AuthorRequestStatusText.Text =

                $"Статус: {status}\nПодана: {request.RequestedAt:dd.MM.yyyy HH:mm}";



            var pending = request.RequestStatus == AppConstants.StatusPending;

            AuthorRequestBtn.IsEnabled = !pending;

            AuthorRequestBtn.Content = pending

                ? "Заявка на рассмотрении"

                : "Подать заявку снова";

        }



        private async void AuthorRequest_Click(object sender, RoutedEventArgs e)

        {

            if (AppState.CurrentUser == null)

                return;



            AuthorRequestBtn.IsEnabled = false;

            var userId = AppState.CurrentUser.UserId;

            var error = await UiFeedback.RunDbAsync(() => DataService.RequestAuthorRole(userId))

                .ConfigureAwait(true);



            if (UiFeedback.ShowIfError(error))

            {

                AuthorRequestBtn.IsEnabled = true;

                return;

            }



            MessageBox.Show("Заявка отправлена. Статус можно посмотреть здесь же в профиле.",

                AppConstants.AppTitle);

            Reload();

        }



        private async void Appeal_Click(object sender, RoutedEventArgs e)

        {

            var reason = InputDialog.Show("Причина оспаривания", Window.GetWindow(this));

            if (reason == null)

                return;



            if (AppState.CurrentUser == null)

                return;



            var userId = AppState.CurrentUser.UserId;

            var error = await UiFeedback.RunDbAsync(() =>

                DataService.SubmitUnfreezeRequest(userId, AppConstants.TargetUser, userId, reason))

                .ConfigureAwait(true);



            if (UiFeedback.ShowIfError(error))

                return;



            MessageBox.Show("Заявка на разморозку отправлена.", AppConstants.AppTitle);

        }

    }

}


