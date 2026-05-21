using System.Windows;

using System.Windows.Controls;

using YP01;

using YP01.Helpers;

using YP01.Services;



namespace YP01.Views

{

    public partial class AuthorView : UserControl

    {

        public event System.Action<int> EditBookRequested;

        public event System.Action NewBookRequested;



        public AuthorView()

        {

            InitializeComponent();

            Loaded += (_, __) => Reload();

        }



        public void Reload()

        {

            if (AppState.CurrentUser == null)

                return;



            BooksGrid.ItemsSource = DataService.GetAuthorBooks(

                AppState.CurrentUser.UserId, ShowFrozenBox.IsChecked == true);

        }



        private void Filter_Changed(object sender, RoutedEventArgs e) => Reload();



        private void NewBook_Click(object sender, RoutedEventArgs e) => NewBookRequested?.Invoke();



        private Books GetSelectedBook() => BooksGrid.SelectedItem as Books;



        private static bool TryGetBookIdFromSender(object sender, out int bookId)

        {

            bookId = 0;

            if (sender is Button btn && btn.Tag is int id)

            {

                bookId = id;

                return true;

            }



            return false;

        }



        private void OpenEdit(int bookId)

        {

            if (bookId <= 0)

                return;

            EditBookRequested?.Invoke(bookId);

        }



        private void Edit_Click(object sender, RoutedEventArgs e)

        {

            var book = GetSelectedBook();

            if (book != null)

            {

                OpenEdit(book.BookId);

                return;

            }



            MessageBox.Show("Выберите книгу в списке (или нажмите «Изменить» в строке).", AppConstants.AppTitle);

        }



        private void EditRow_Click(object sender, RoutedEventArgs e)

        {

            if (TryGetBookIdFromSender(sender, out var bookId))

                OpenEdit(bookId);

        }



        private void BooksGrid_DoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e) => Edit_Click(sender, e);



        private void Delete_Click(object sender, RoutedEventArgs e)

        {

            var book = GetSelectedBook();

            if (book == null)

            {

                MessageBox.Show("Выберите книгу для удаления.", AppConstants.AppTitle);

                return;

            }



            ConfirmAndDelete(book.BookId, book.Title);

        }



        private void DeleteRow_Click(object sender, RoutedEventArgs e)

        {

            if (!TryGetBookIdFromSender(sender, out var bookId))

                return;



            var book = GetSelectedBook();

            var title = book != null && book.BookId == bookId ? book.Title : "книгу №" + bookId;

            ConfirmAndDelete(bookId, title);

        }



        private void ConfirmAndDelete(int bookId, string title)

        {

            if (AppState.CurrentUser == null)

                return;



            var message = "Удалить книгу «" + title + "»?\nОтзывы и записи в списках чтения также будут удалены.";

            if (MessageBox.Show(message, AppConstants.AppTitle, MessageBoxButton.YesNo, MessageBoxImage.Warning)

                != MessageBoxResult.Yes)

            {

                return;

            }



            if (!UiFeedback.ShowIfError(DataService.DeleteAuthorBook(bookId, AppState.CurrentUser.UserId)))

                Reload();

        }



        private void FreezeBook_Click(object sender, RoutedEventArgs e) => SetFrozenForSelected(true);



        private void UnfreezeBook_Click(object sender, RoutedEventArgs e) => SetFrozenForSelected(false);



        private void SetFrozenForSelected(bool frozen)

        {

            var book = GetSelectedBook();

            if (book == null)

            {

                MessageBox.Show("Выберите книгу в списке.", AppConstants.AppTitle);

                return;

            }



            if (AppState.CurrentUser == null)

                return;



            if (!UiFeedback.ShowIfError(DataService.SetAuthorBookFrozen(

                book.BookId, AppState.CurrentUser.UserId, frozen)))

            {

                Reload();

            }

        }



        private void AppealBook_Click(object sender, RoutedEventArgs e)

        {

            if (!(GetSelectedBook() is Books book) || !book.IsFrozen)

            {

                MessageBox.Show("Выберите замороженную книгу.", AppConstants.AppTitle);

                return;

            }



            var reason = InputDialog.Show("Причина оспаривания", Window.GetWindow(this));

            if (reason == null)

                return;



            if (UiFeedback.ShowIfError(DataService.SubmitUnfreezeRequest(

                AppState.CurrentUser.UserId, AppConstants.TargetBook, book.BookId, reason)))

            {

                return;

            }



            MessageBox.Show("Заявка отправлена.", AppConstants.AppTitle);

        }

    }

}


