using System;

using System.Threading.Tasks;

using System.Windows;

using System.Windows.Controls;

using YP01;

using YP01.Helpers;

using YP01.Services;



namespace YP01.Windows

{

    public partial class LoginWindow : Window

    {

        private bool _busy;



        public LoginWindow()

        {

            InitializeComponent();

        }



        private async void Login_Click(object sender, RoutedEventArgs e)

        {

            if (_busy) return;



            LoginError.Text = string.Empty;

            var login = LoginBox.Text.Trim();

            var password = PasswordBox.Password;



            await RunDatabaseActionAsync(

                () =>

                {

                    var user = DataService.Authenticate(login, password);

                    if (user == null)

                        return Tuple.Create("Неверный логин или пароль.", (Users)null, (string)null);



                    var roleName = DataService.GetRoleName(user.RoleId);

                    return Tuple.Create((string)null, user, roleName);

                },

                result =>

                {

                    if (result.Item1 != null)

                    {

                        LoginError.Text = result.Item1;

                        return;

                    }



                    OpenMain(result.Item2, result.Item3);

                },

                LoginError,

                LoginButton);

        }



        private async void Register_Click(object sender, RoutedEventArgs e)

        {

            if (_busy) return;



            RegError.Text = string.Empty;

            if (string.IsNullOrWhiteSpace(RegLoginBox.Text) || string.IsNullOrWhiteSpace(RegPasswordBox.Password))

            {

                RegError.Text = "Заполните логин и пароль.";

                return;

            }



            var login = RegLoginBox.Text.Trim();

            var password = RegPasswordBox.Password;

            var email = RegEmailBox.Text.Trim();

            var name = RegNameBox.Text.Trim();



            await RunDatabaseActionAsync(

                () =>

                {

                    var regError = DataService.Register(login, password, email, name);

                    if (regError != null)

                        return Tuple.Create(regError, (Users)null, (string)null);



                    var user = DataService.Authenticate(login, password);

                    if (user == null)

                        return Tuple.Create("Регистрация выполнена. Войдите под новым логином.", (Users)null, (string)null);



                    var roleName = DataService.GetRoleName(user.RoleId);

                    return Tuple.Create((string)null, user, roleName);

                },

                result =>

                {

                    if (result.Item1 != null)

                    {

                        RegError.Text = result.Item1;

                        return;

                    }



                    OpenMain(result.Item2, result.Item3);

                },

                RegError,

                RegisterButton);

        }



        private async Task RunDatabaseActionAsync(

            Func<Tuple<string, Users, string>> action,

            Action<Tuple<string, Users, string>> onSuccess,

            TextBlock errorBlock,

            Button actionButton)

        {

            _busy = true;

            actionButton.IsEnabled = false;

            errorBlock.Text = "Подключение к базе данных…";



            try

            {

                var result = await Task.Run(action).ConfigureAwait(true);



                if (result.Item2 != null)

                    onSuccess(result);

                else

                    errorBlock.Text = result.Item1 ?? "Не удалось выполнить операцию.";

            }

            catch (InvalidOperationException ex)

            {

                errorBlock.Text = ex.Message;

            }

            catch (Exception ex)

            {

                errorBlock.Text = DbHelper.FormatConnectionError(ex);

            }

            finally

            {

                _busy = false;

                actionButton.IsEnabled = true;

            }

        }



        private void OpenMain(Users user, string roleName)

        {

            AppState.SetUser(user, roleName);

            var main = new MainWindow();

            main.Show();

            Close();

        }

    }

}


