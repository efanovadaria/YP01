using System.Collections.Generic;

using System.Linq;

using System.Threading.Tasks;

using System.Windows;

using System.Windows.Controls;

using YP01;

using YP01.Helpers;

using YP01.Services;



namespace YP01.Views

{

    public partial class BookEditView : UserControl

    {

        public event System.Action Saved;

        public event System.Action BackRequested;



        private int _bookId;

        private bool _saving;



        public BookEditView()

        {

            InitializeComponent();

            CoverBox.TextChanged += (_, __) => UpdateCoverPreview();

        }



        private void EnsureGenresLoaded()

        {

            if (GenresList.ItemsSource == null)

                GenresList.ItemsSource = DataService.GetGenres();

        }



        public void LoadNew()

        {

            _bookId = 0;

            HeaderText.Text = "Новая книга";

            TitleBox.Clear();

            DescBox.Clear();

            CoverBox.Clear();

            ContentBox.Clear();

            EnsureGenresLoaded();

            GenresList.SelectedItems.Clear();

            FrozenBox.IsChecked = false;

            UpdateCoverPreview();

        }



        public void LoadBook(int bookId)

        {

            if (AppState.CurrentUser == null)

            {

                MessageBox.Show("Сессия истекла. Войдите в приложение снова.", AppConstants.AppTitle);

                return;

            }



            var vm = DataService.GetAuthorBookForEdit(bookId, AppState.CurrentUser.UserId);

            if (vm == null)

            {

                MessageBox.Show("Книга не найдена или вы не можете её редактировать.", AppConstants.AppTitle);

                return;

            }



            _bookId = bookId;

            HeaderText.Text = "Редактирование книги";

            TitleBox.Text = vm.Book.Title;

            DescBox.Text = vm.Book.Description;

            CoverBox.Text = vm.Book.CoverPath;

            ContentBox.Text = DataService.GetBookContent(bookId) ?? string.Empty;

            FrozenBox.IsChecked = vm.Book.IsFrozen;

            EnsureGenresLoaded();

            GenresList.SelectedItems.Clear();

            foreach (Genres g in GenresList.Items)

            {

                if (vm.GenreIds.Contains(g.GenreId))

                    GenresList.SelectedItems.Add(g);

            }

            UpdateCoverPreview();

        }



        private void BrowseCover_Click(object sender, RoutedEventArgs e)

        {

            var path = CoverHelper.PickCoverFile(Window.GetWindow(this));

            if (path == null)

                return;

            CoverBox.Text = path;

            UpdateCoverPreview();

        }



        private void UpdateCoverPreview()

        {

            CoverPreview.Source = CoverHelper.LoadBitmap(CoverBox.Text, decodePixelWidth: 280);

        }



        private async void Save_Click(object sender, RoutedEventArgs e)

        {

            if (_saving) return;



            if (string.IsNullOrWhiteSpace(TitleBox.Text) || string.IsNullOrWhiteSpace(ContentBox.Text))

            {

                MessageBox.Show("Укажите название и текст книги.", AppConstants.AppTitle);

                return;

            }



            if (AppState.CurrentUser == null)

            {

                MessageBox.Show("Сессия истекла. Войдите в приложение снова.", AppConstants.AppTitle);

                return;

            }



            var genreIds = GenresList.SelectedItems.Cast<Genres>().Select(g => g.GenreId).ToList();

            var book = new Books

            {

                BookId = _bookId,

                Title = TitleBox.Text.Trim(),

                Description = DescBox.Text.Trim(),

                CoverPath = CoverBox.Text.Trim(),

                ContentText = ContentBox.Text,

                AuthorId = AppState.CurrentUser.UserId,

                IsFrozen = FrozenBox.IsChecked == true

            };



            _saving = true;

            SaveButton.IsEnabled = false;

            SaveButton.Content = _bookId == 0 ? "Сохранение…" : "Обновление…";



            try

            {

                var error = await Task.Run(() => DataService.SaveBook(book, genreIds)).ConfigureAwait(true);

                if (UiFeedback.ShowIfError(error))

                    return;



                _bookId = book.BookId;

                CoverBox.Text = book.CoverPath ?? CoverBox.Text;

                UpdateCoverPreview();

                Saved?.Invoke();

            }

            finally

            {

                _saving = false;

                SaveButton.IsEnabled = true;

                SaveButton.Content = "Сохранить";

            }

        }



        private void Back_Click(object sender, RoutedEventArgs e) => BackRequested?.Invoke();

    }

}


