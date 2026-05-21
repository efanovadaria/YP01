using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using YP01.Helpers;
using YP01.Services;

namespace YP01.Views
{
    public partial class BookDetailView : UserControl
    {
        public event System.Action BackRequested;

        private int _bookId;
        private int _authorId;
        private bool _savingReview;
        private int _loadGeneration;

        public BookDetailView()
        {
            InitializeComponent();
        }

        public void LoadBook(int bookId)
        {
            var generation = ++_loadGeneration;
            _bookId = bookId;

            ContentBox.Text = "Загрузка текста…";
            ReviewsList.ItemsSource = null;

            BookViewModel vm;
            try
            {
                vm = DataService.GetBookHeader(bookId);
            }
            catch (Exception ex)
            {
                if (generation == _loadGeneration)
                    UiFeedback.ShowIfError(DbHelper.FormatError(ex, "Открытие книги"));
                return;
            }

            if (generation != _loadGeneration || vm == null)
                return;

            if (vm.Book.IsFrozen && !CanViewFrozenBook(vm.Book.AuthorId))
            {
                MessageBox.Show("Эта книга заморожена и недоступна для просмотра.",
                    AppConstants.AppTitle, MessageBoxButton.OK, MessageBoxImage.Information);
                BackRequested?.Invoke();
                return;
            }

            ApplyHeader(vm);
            LoadReviewsAsync(generation, bookId);
            LoadContentAsync(generation, bookId);
        }

        private void ApplyHeader(BookViewModel vm)
        {
            _authorId = vm.Book.AuthorId;
            TitleText.Text = vm.Book.Title;
            AuthorText.Text = "Автор: " + vm.AuthorName;
            GenresText.Text = "Жанры: " + (string.IsNullOrEmpty(vm.GenreNames) ? "—" : vm.GenreNames);
            RatingText.Text = vm.AverageRating > 0
                ? $"Средняя оценка: {vm.AverageRating:F1}"
                : "Оценок пока нет";
            DescText.Text = vm.Book.Description ?? "";
            FreezeBookBtn.Visibility = AppState.IsAdmin ? Visibility.Visible : Visibility.Collapsed;

            CoverImage.Source = CoverHelper.LoadBitmap(vm.Book.CoverPath, decodePixelWidth: 360);
        }

        private void LoadContentAsync(int generation, int bookId)
        {
            Task.Run(() => DataService.GetBookContent(bookId))
                .ContinueWith(t =>
                {
                    Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
                    {
                        if (generation != _loadGeneration || _bookId != bookId)
                            return;

                        if (t.IsFaulted)
                            ContentBox.Text = "Не удалось загрузить текст книги.";
                        else
                            ContentBox.Text = t.Result ?? string.Empty;
                    }));
                });
        }

        private void LoadReviewsAsync(int generation, int bookId)
        {
            Task.Run(() => DataService.GetBookReviewItems(bookId))
                .ContinueWith(t =>
                {
                    Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
                    {
                        if (generation != _loadGeneration || _bookId != bookId)
                            return;

                        if (t.IsFaulted)
                        {
                            ReviewsList.ItemsSource = null;
                            return;
                        }

                        ReviewsList.ItemsSource = t.Result.Select(r => new
                        {
                            r.ReviewId,
                            Header = $"{r.UserDisplayName} — ★{r.Rating} ({r.CreatedAt:dd.MM.yyyy})",
                            Body = r.ReviewText,
                            ShowFreeze = AppState.IsAdmin ? Visibility.Visible : Visibility.Collapsed
                        }).ToList();
                    }));
                });
        }

        private void LoadReviews()
        {
            LoadReviewsAsync(_loadGeneration, _bookId);
        }

        private void Back_Click(object sender, RoutedEventArgs e) => BackRequested?.Invoke();

        private string AskReason(string title)
        {
            return InputDialog.Show(title, Window.GetWindow(this));
        }

        private static bool CanViewFrozenBook(int authorId)
        {
            if (AppState.IsAdmin)
                return true;
            return AppState.CurrentUser != null && AppState.CurrentUser.UserId == authorId;
        }

        private async void ComplaintBook_Click(object sender, RoutedEventArgs e)
        {
            var reason = AskReason("Причина жалобы на книгу");
            if (reason != null)
                await SubmitComplaintAsync(AppConstants.TargetBook, _bookId, reason).ConfigureAwait(true);
        }

        private async void ComplaintAuthor_Click(object sender, RoutedEventArgs e)
        {
            var reason = AskReason("Причина жалобы на автора");
            if (reason != null)
                await SubmitComplaintAsync(AppConstants.TargetAuthor, _authorId, reason).ConfigureAwait(true);
        }

        private async System.Threading.Tasks.Task SubmitComplaintAsync(string targetType, int targetId, string reason)
        {
            if (!AppState.IsLoggedIn)
                return;

            var userId = AppState.CurrentUser.UserId;
            var error = await UiFeedback.RunDbAsync(() =>
                DataService.AddComplaint(userId, targetType, targetId, reason)).ConfigureAwait(true);

            if (UiFeedback.ShowIfError(error))
                return;

            MessageBox.Show("Жалоба отправлена.", AppConstants.AppTitle);
        }

        private void FreezeBook_Click(object sender, RoutedEventArgs e)
        {
            if (UiFeedback.ShowIfError(DataService.SetBookFrozen(_bookId, true)))
                return;
            MessageBox.Show("Книга заморожена.", AppConstants.AppTitle);
        }

        private void SubmitReview_Click(object sender, RoutedEventArgs e)
        {
            if (_savingReview || _bookId <= 0 || !AppState.IsLoggedIn)
                return;

            var rating = RatingCombo.SelectedIndex + 1;
            _savingReview = true;
            SubmitReviewBtn.IsEnabled = false;

            try
            {
                if (UiFeedback.ShowIfError(DataService.AddReview(
                    _bookId, AppState.CurrentUser.UserId, rating, ReviewText.Text.Trim())))
                    return;

                ReviewText.Clear();
                RefreshRating();
                LoadReviews();
            }
            finally
            {
                _savingReview = false;
                SubmitReviewBtn.IsEnabled = true;
            }
        }

        private void RefreshRating()
        {
            var avg = DataService.GetBookAverageRating(_bookId);
            RatingText.Text = avg > 0 ? $"Средняя оценка: {avg:F1}" : "Оценок пока нет";
        }

        private async void ComplaintReview_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as Button)?.Tag is int reviewId)
            {
                var reason = AskReason("Причина жалобы на отзыв");
                if (reason != null)
                    await SubmitComplaintAsync(AppConstants.TargetReview, reviewId, reason).ConfigureAwait(true);
            }
        }

        private void FreezeReview_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as Button)?.Tag is int reviewId)
            {
                if (!UiFeedback.ShowIfError(DataService.FreezeReview(reviewId)))
                    LoadReviews();
            }
        }
    }
}
