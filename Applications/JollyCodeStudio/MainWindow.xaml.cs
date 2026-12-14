using System.Windows;
using System.Windows.Input;

namespace JollyCodeStudio
{
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();
            InitializeTemplateServices();
            Workspace.AboutRequested += (_, _) => About(this, new RoutedEventArgs());
            Workspace.RestoreWorkspace();
            Closing += (_, _) => Workspace.SaveWorkspace();
        }

        private void InitializeTemplateServices()
        {
            StateChanged += MainWindow_StateChanged;
            UpdateWindowButtons();
            DataContext = new ViewModels.MainViewModel();
            Services.WindowStateService.Attach(this);
            Services.StatusService.Changed += UpdateStatus;
            Closed += (_, _) => Services.StatusService.Changed -= UpdateStatus;
        }

        #region Window Commands
        private void CommandBinding_CanExecute(object sender, CanExecuteRoutedEventArgs e)
        {
            e.CanExecute = true;
            e.Handled = true;
        }

        private void CommandBinding_Executed_Close(object sender, ExecutedRoutedEventArgs e)
        {
            SystemCommands.CloseWindow(this);
        }

        private void CommandBinding_Executed_Minimize(object sender, ExecutedRoutedEventArgs e)
        {
            SystemCommands.MinimizeWindow(this);
        }

        private void CommandBinding_Executed_Maximize(object sender, ExecutedRoutedEventArgs e)
        {
            SystemCommands.MaximizeWindow(this);
        }

        private void CommandBinding_Executed_Restore(object sender, ExecutedRoutedEventArgs e)
        {
            SystemCommands.RestoreWindow(this);
        }
        #endregion

        #region Window State
        private void MainWindow_StateChanged(object? sender, EventArgs e)
        {
            UpdateWindowButtons();
        }

        private void UpdateWindowButtons()
        {
            if (WindowState == WindowState.Maximized)
            {
                MaximizeButton.Visibility = Visibility.Collapsed;
                RestoreButton.Visibility = Visibility.Visible;
            }
            else
            {
                MaximizeButton.Visibility = Visibility.Visible;
                RestoreButton.Visibility = Visibility.Collapsed;
            }
        }
        #endregion

        #region Status Bar
        public void SetStatus(string message)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.Invoke(() => SetStatus(message));
                return;
            }

            Workspace.SetStatus(message);
        }
        #endregion

        private void ShowLog(object sender, RoutedEventArgs e) => Services.LogViewer.Show(this);
        private void UpdateStatus(string message, double? progress)
        {
            Workspace.SetStatus(message, progress);
        }

        private void About(object sender, RoutedEventArgs e)
        {
            var dialog = new AboutWindow { Owner = this };
            dialog.ShowDialog();
        }
    }
}
