using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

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

            // Listen on the workspace too: its editor may mark drag events handled.
            AllowDrop = true;
            Workspace.AllowDrop = true;
            AddHandler(DragDrop.PreviewDragEnterEvent, new DragEventHandler(OnFileDragOver), true);
            AddHandler(DragDrop.PreviewDragOverEvent, new DragEventHandler(OnFileDragOver), true);
            AddHandler(DragDrop.PreviewDropEvent, new DragEventHandler(OnFileDrop), true);
            Workspace.AddHandler(DragDrop.PreviewDragEnterEvent, new DragEventHandler(OnFileDragOver), true);
            Workspace.AddHandler(DragDrop.PreviewDragOverEvent, new DragEventHandler(OnFileDragOver), true);
            Workspace.AddHandler(DragDrop.PreviewDropEvent, new DragEventHandler(OnFileDrop), true);

            Closing += (_, _) => Workspace.SaveWorkspace();
        }

        private void OnFileDragOver(object sender, DragEventArgs e)
        {
            e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop)
                ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        }

        private void OnFileDrop(object sender, DragEventArgs e)
        {
            if (e.Data.GetData(DataFormats.FileDrop) is not string[] paths)
            {
                return;
            }
            e.Handled = true;
            int opened = 0;
            int failed = 0;
            foreach (string item in paths)
            {
                try
                {
                    if (File.Exists(item))
                    {
                        Workspace.LoadFile(item);
                        opened++;
                    }
                    else if (Directory.Exists(item))
                    {
                        // Existing workspace Explorer list, not an invented OpenFolder(string) API.
                        if (Workspace.FindName("Files") is System.Windows.Controls.ListBox files)
                        {
                            files.ItemsSource = Directory.GetFiles(item);
                            opened++;
                        }
                        else
                        {
                            failed++;
                        }
                    }
                    else
                    {
                        failed++;
                    }
                }
                catch (Exception ex)
                {
                    failed++;
                    System.Diagnostics.Debug.WriteLine($"Dropped item '{item}' failed: {ex}");
                }
            }
            Workspace.SetStatus($"Opened {opened} dropped item(s)" + (failed > 0 ? $"; {failed} failed." : "."));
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

        public void SetStatus(string message)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.Invoke(() => SetStatus(message));
                return;
            }

            Workspace.SetStatus(message);
        }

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
