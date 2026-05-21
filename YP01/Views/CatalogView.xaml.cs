using System.Threading.Tasks;

using System.Windows;

using System.Windows.Controls;

using YP01.Helpers;

using YP01.Services;



namespace YP01.Views

{

    public partial class CatalogView : UserControl

    {

        public event System.Action<int> NavigateToBook;



        public CatalogView()

        {

            InitializeComponent();

            Grid.Configure(showAddButton: true, hideFrozen: true);

            Grid.BookOpenRequested += id => NavigateToBook?.Invoke(id);

            Grid.AddToListRequested += ShowAddDialog;

        }



        private void ShowAddDialog(int bookId)

        {

            var dlg = new Window

            {

                Title = "Добавить в список",

                Width = 280,

                Height = 200,

                WindowStartupLocation = WindowStartupLocation.CenterOwner,

                Owner = Window.GetWindow(this)

            };

            var panel = new StackPanel { Margin = new Thickness(16) };

            var combo = new ComboBox { Margin = new Thickness(0, 8, 0, 12) };

            foreach (var s in AppConstants.ReadingSections)

                combo.Items.Add(s);

            combo.SelectedIndex = 0;

            var btn = new Button { Content = "Добавить", Height = 28 };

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



                MessageBox.Show("Книга добавлена в список.", AppConstants.AppTitle);

                dlg.Close();

            };

            panel.Children.Add(new TextBlock { Text = "Выберите список:" });

            panel.Children.Add(combo);

            panel.Children.Add(btn);

            dlg.Content = panel;

            dlg.ShowDialog();

        }



        public void Reload() => Grid.Reload();

    }

}


