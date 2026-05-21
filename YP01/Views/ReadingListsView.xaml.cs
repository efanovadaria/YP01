using System.Linq;

using System.Threading.Tasks;

using System.Windows;

using System.Windows.Controls;

using YP01.Helpers;

using YP01.Services;



namespace YP01.Views

{

    public partial class ReadingListsView : UserControl

    {

        public event System.Action<int> NavigateToBook;



        private string _currentSectionDb;



        public ReadingListsView()

        {

            InitializeComponent();

            foreach (var s in AppConstants.ReadingSections)

                SectionCombo.Items.Add(s);

            SectionCombo.SelectedIndex = 0;



            Grid.Configure(true, true, () =>

            {

                if (string.IsNullOrEmpty(_currentSectionDb) || AppState.CurrentUser == null)

                    return Enumerable.Empty<int>();

                return DataService.GetReadingListBookIds(AppState.CurrentUser.UserId, _currentSectionDb);

            });

            Grid.BookOpenRequested += id => NavigateToBook?.Invoke(id);

            Grid.AddToListRequested += MoveBookDialog;

            Loaded += (_, __) => Section_Changed(null, null);

        }



        private void Section_Changed(object sender, SelectionChangedEventArgs e)

        {

            var option = SectionCombo.SelectedItem as ReadingSectionOption;

            _currentSectionDb = option?.DbValue;

            Grid.Reload();

        }



        private void MoveBookDialog(int bookId)

        {

            var dlg = new Window

            {

                Title = "Переместить книгу",

                Width = 280,

                Height = 200,

                WindowStartupLocation = WindowStartupLocation.CenterOwner,

                Owner = Window.GetWindow(this)

            };

            var panel = new StackPanel { Margin = new Thickness(16) };

            var combo = new ComboBox();

            foreach (var s in AppConstants.ReadingSections)

                combo.Items.Add(s);

            var current = AppConstants.ReadingSections.FirstOrDefault(s => s.DbValue == _currentSectionDb);

            combo.SelectedItem = current ?? AppConstants.ReadingSections[0];

            var btn = new Button { Content = "Переместить", Height = 28, Margin = new Thickness(0, 12, 0, 0) };

            btn.Click += async (_, __) =>

            {

                if (AppState.CurrentUser == null)

                    return;



                btn.IsEnabled = false;

                var option = combo.SelectedItem as ReadingSectionOption;

                var section = option?.Label ?? combo.SelectedItem?.ToString();

                var userId = AppState.CurrentUser.UserId;

                var error = await UiFeedback.RunDbAsync(() =>

                    DataService.AddToReadingList(userId, bookId, section)).ConfigureAwait(true);



                btn.IsEnabled = true;

                if (UiFeedback.ShowIfError(error))

                    return;



                Grid.Reload();

                dlg.Close();

            };

            panel.Children.Add(new TextBlock { Text = "Новый список:" });

            panel.Children.Add(combo);

            panel.Children.Add(btn);

            dlg.Content = panel;

            dlg.ShowDialog();

        }



        public void Reload() => Grid.Reload();

    }

}


