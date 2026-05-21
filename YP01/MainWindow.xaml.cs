using System.Windows;
using System.Windows.Controls;
using YP01.Controls;
using YP01.Services;
using YP01.Views;

namespace YP01
{
    public partial class MainWindow : Window
    {
        private CatalogView _catalog;
        private ReadingListsView _lists;
        private BookDetailView _bookDetail;
        private ProfileView _profile;
        private AuthorView _author;
        private BookEditView _bookEdit;
        private AdminView _admin;
        private FrozenWarningView _frozen;

        public MainWindow()
        {
            InitializeComponent();
            Sidebar.NavigationRequested += OnNavigate;
            ShowCatalog();
        }

        private void OnNavigate(string tag)
        {
            switch (tag)
            {
                case "Catalog": ShowCatalog(); break;
                case "Lists": ShowLists(); break;
                case "Author": ShowAuthor(); break;
                case "Admin": ShowAdmin(); break;
                case "Frozen": ShowFrozen(); break;
                case "Profile": ShowProfile(); break;
            }
        }

        private void ShowCatalog()
        {
            if (_catalog == null)
            {
                _catalog = new CatalogView();
                _catalog.NavigateToBook += ShowBook;
            }
            _catalog.Reload();
            ContentHost.Content = _catalog;
        }

        private void ShowLists()
        {
            if (_lists == null)
            {
                _lists = new ReadingListsView();
                _lists.NavigateToBook += ShowBook;
            }
            _lists.Reload();
            ContentHost.Content = _lists;
        }

        private void ShowBook(int bookId)
        {
            if (_bookDetail == null)
            {
                _bookDetail = new BookDetailView();
                _bookDetail.BackRequested += () => ShowCatalog();
            }
            _bookDetail.LoadBook(bookId);
            ContentHost.Content = _bookDetail;
        }

        private void ShowProfile()
        {
            if (_profile == null) _profile = new ProfileView();
            _profile.Reload();
            ContentHost.Content = _profile;
            AppState.NotifyNavigation();
            Sidebar.RefreshVisibility();
        }

        private void ShowAuthor()
        {
            if (_author == null)
            {
                _author = new AuthorView();
                _author.NewBookRequested += () => ShowBookEdit(0);
                _author.EditBookRequested += ShowBookEdit;
            }
            _author.Reload();
            ContentHost.Content = _author;
        }

        private void ShowBookEdit(int bookId)
        {
            if (_bookEdit == null)
            {
                _bookEdit = new BookEditView();
                _bookEdit.BackRequested += ShowAuthor;
                _bookEdit.Saved += () => { ShowAuthor(); Sidebar.RefreshVisibility(); };
            }

            ContentHost.Content = _bookEdit;
            if (bookId == 0)
                _bookEdit.LoadNew();
            else
                _bookEdit.LoadBook(bookId);
        }

        private void ShowAdmin()
        {
            if (_admin == null) _admin = new AdminView();
            _admin.Reload();
            ContentHost.Content = _admin;
        }

        private void ShowFrozen()
        {
            if (_frozen == null) _frozen = new FrozenWarningView();
            ContentHost.Content = _frozen;
        }
    }
}
