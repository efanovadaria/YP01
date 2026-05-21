using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using YP01.Helpers;
using YP01.Services;

namespace YP01.Controls
{
    public class BookCardItem : INotifyPropertyChanged
    {
        private BitmapImage _coverSource;

        public int BookId { get; set; }
        public string Title { get; set; }
        public string AuthorName { get; set; }
        public string RatingText { get; set; }
        public string CoverPath { get; set; }

        public BitmapImage CoverSource
        {
            get => _coverSource;
            set
            {
                if (_coverSource == value)
                    return;
                _coverSource = value;
                OnPropertyChanged();
            }
        }

        public bool ShowAddButton { get; set; }

        public event PropertyChangedEventHandler PropertyChanged;

        private void OnPropertyChanged([CallerMemberName] string name = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    public partial class BookGridControl : UserControl
    {
        public event Action<int> BookOpenRequested;
        public event Action<int> AddToListRequested;

        private Func<IEnumerable<int>> _bookIdFilter;
        private bool _hideFrozen = false;
        private bool _showAddButton = true;
        private bool _initialized;
        private int _reloadGeneration;
        private DispatcherTimer _searchDebounce;
        private bool _suppressFilterEvents;

        public BookGridControl()
        {
            InitializeComponent();
            Loaded += OnLoaded;
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            if (_initialized)
                return;

            _initialized = true;
            var genres = DataService.GetGenres();
            GenreCombo.ItemsSource = new List<Genres> { new Genres { GenreId = 0, GenreName = "Все жанры" } }.Concat(genres).ToList();
            GenreCombo.SelectedIndex = 0;

            _searchDebounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
            _searchDebounce.Tick += (_, __) =>
            {
                _searchDebounce.Stop();
                Reload();
            };

            SearchBox.TextChanged += (_, __) =>
            {
                _searchDebounce.Stop();
                _searchDebounce.Start();
            };
            SortCombo.SelectionChanged += (_, __) => ReloadIfNotSuppressed();
            GenreCombo.SelectionChanged += (_, __) => ReloadIfNotSuppressed();
            Reload();
        }

        private void ReloadIfNotSuppressed()
        {
            if (!_suppressFilterEvents)
                Reload();
        }

        public void Configure(bool showAddButton, bool hideFrozen, Func<IEnumerable<int>> bookIdFilter = null)
        {
            _showAddButton = showAddButton;
            _hideFrozen = hideFrozen;
            _bookIdFilter = bookIdFilter;
        }

        public void Reload()
        {
            if (!_initialized || SortCombo == null || GenreCombo == null)
                return;

            var generation = ++_reloadGeneration;
            IEnumerable<int> ids = _bookIdFilter?.Invoke();
            int? genreId = GetSelectedGenreId();
            var search = SearchBox.Text;
            var sortTag = (SortCombo.SelectedItem as ComboBoxItem)?.Tag as string ?? "title";
            var hideFrozen = _hideFrozen;
            var showAdd = _showAddButton;

            CountText.Text = "Загрузка…";

            System.Threading.Tasks.Task.Run(() =>
                DataService.GetBooks(search, genreId, sortTag, hideFrozen, ids))
                .ContinueWith(t =>
                {
                    Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
                    {
                        if (generation != _reloadGeneration)
                            return;

                        if (t.IsFaulted)
                        {
                            CountText.Text = "Ошибка загрузки каталога";
                            var ex = t.Exception?.GetBaseException();
                            if (ex != null)
                            {
                                UiFeedback.ShowIfError(ex is InvalidOperationException
                                    ? ex.Message
                                    : DbHelper.FormatConnectionError(ex));
                            }

                            return;
                        }

                        var cards = t.Result.Select(b => new BookCardItem
                        {
                            BookId = b.Book.BookId,
                            Title = b.Book.IsFrozen ? "[❄] " + b.Book.Title : b.Book.Title,
                            AuthorName = b.AuthorName,
                            RatingText = b.AverageRating > 0 ? $"★ {b.AverageRating:F1}" : "Нет оценок",
                            CoverSource = null,
                            CoverPath = b.Book.CoverPath,
                            ShowAddButton = showAdd
                        }).ToList();

                        BooksItems.ItemsSource = cards;
                        LoadCoversAsync(cards, generation);
                        CountText.Text = cards.Count == 0
                            ? "Книги не найдены"
                            : $"Показано книг: {cards.Count}";
                    }));
                });
        }

        public void ResetFilters()
        {
            _searchDebounce?.Stop();
            _suppressFilterEvents = true;
            SearchBox.Text = string.Empty;
            SortCombo.SelectedIndex = 0;
            if (GenreCombo.Items.Count > 0)
                GenreCombo.SelectedIndex = 0;
            _suppressFilterEvents = false;
            Reload();
        }

        private void LoadCoversAsync(System.Collections.Generic.List<BookCardItem> cards, int generation)
        {
            System.Threading.Tasks.Task.Run(() =>
            {
                var images = new System.Collections.Generic.Dictionary<int, BitmapImage>();
                foreach (var card in cards)
                {
                    var img = CoverHelper.LoadBitmap(card.CoverPath, decodePixelWidth: 120);
                    if (img != null)
                        images[card.BookId] = img;
                }

                return images;
            }).ContinueWith(t =>
            {
                Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
                {
                    if (generation != _reloadGeneration || t.IsFaulted || BooksItems.ItemsSource != cards)
                        return;

                    foreach (var card in cards)
                    {
                        if (t.Result.TryGetValue(card.BookId, out var img))
                            card.CoverSource = img;
                    }
                }));
            });
        }

        private void OpenBook_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as Button)?.Tag is int id)
                BookOpenRequested?.Invoke(id);
        }

        private void AddList_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as Button)?.Tag is int id)
                AddToListRequested?.Invoke(id);
        }

        private int? GetSelectedGenreId()
        {
            if (GenreCombo.SelectedItem is Genres genre && genre.GenreId > 0)
                return genre.GenreId;
            return null;
        }
    }

    public class BoolToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
            => value is bool b && b ? Visibility.Visible : Visibility.Collapsed;

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotImplementedException();
    }
}
