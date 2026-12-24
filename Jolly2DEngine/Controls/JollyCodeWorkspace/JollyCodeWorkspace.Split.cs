using System;
using System.Windows;
using System.Windows.Controls;
using Jolly2DEngine.Controls.JollyCodeEditor;

namespace Jolly2DEngine.Controls.JollyCodeWorkspace
{
    public partial class JollyCodeWorkspace
    {
        private bool secondPaneActive;
        private bool splitOpen;
        private bool splitHorizontal;
        private bool synchronizingScroll;
        private bool scrollPending;
        private bool scrollFromSecond;
        private (int Line, int Column) primaryScroll;
        private (int Line, int Column) secondaryScroll;
        private TabState? splitTab;

        public bool SynchronizeSplitScrolling { get; set; } = true;

        private void RememberSplitScroll()
        {
            primaryScroll = (EditorView.Editor.FirstVisibleLine, EditorView.Editor.HorizontalOffset);
            secondaryScroll = (SecondEditorView.Editor.FirstVisibleLine, SecondEditorView.Editor.HorizontalOffset);
        }

        private void SynchronizeScroll(bool fromSecond, bool force = false)
        {
            if (!splitOpen || synchronizingScroll || !SynchronizeSplitScrolling)
            {
                return;
            }
            var source = fromSecond ? SecondEditorView.Editor : EditorView.Editor;
            var current = (source.FirstVisibleLine, source.HorizontalOffset);
            if (!force && current == (fromSecond ? secondaryScroll : primaryScroll))
            {
                return;
            }
            RememberSplitScroll();
            scrollFromSecond = fromSecond;
            if (scrollPending)
            {
                return;
            }
            scrollPending = true;
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, new Action(() =>
            {
                scrollPending = false;
                if (!splitOpen || !SynchronizeSplitScrolling)
                {
                    return;
                }
                var leader = scrollFromSecond ? SecondEditorView.Editor : EditorView.Editor;
                var follower = scrollFromSecond ? EditorView.Editor : SecondEditorView.Editor;
                synchronizingScroll = true;
                try
                {
                    follower.ScrollToLine(leader.FirstVisibleLine);
                    follower.ScrollToColumn(leader.HorizontalOffset);
                }
                finally
                {
                    RememberSplitScroll();
                    synchronizingScroll = false;
                }
            }));
        }

        private void ToggleSplitScrollSync(object sender, RoutedEventArgs e)
        {
            SynchronizeSplitScrolling = ((System.Windows.Controls.MenuItem)sender).IsChecked;
            SynchronizeScroll(secondPaneActive, true);
        }

        private void OpenSecondFile(object sender, RoutedEventArgs e)
        {
            if (activeTab == null || activeTab.Hex)
            {
                return;
            }
            Microsoft.Win32.OpenFileDialog dialog = new();
            if (dialog.ShowDialog() != true)
            {
                return;
            }
            try
            {
                if (IsBinaryFile(dialog.FileName))
                {
                    System.Windows.MessageBox.Show("Select a text file for the second pane.");
                    return;
                }
                var tab = System.Linq.Enumerable.FirstOrDefault(System.Linq.Enumerable.Cast<TabState>(Tabs.Items), item => string.Equals(item.Path, dialog.FileName, StringComparison.OrdinalIgnoreCase));
                if (tab == null)
                {
                    tab = new TabState { Path = dialog.FileName, Language = EditorView.Editor.Language };
                    tab.Document.Load(System.IO.File.ReadAllText(dialog.FileName));
                    Tabs.Items.Add(tab);
                }
                if (tab.Hex)
                {
                    return;
                }
                CloseSplitCore();
                OpenSplit(splitHorizontal);
                if (tab == activeTab)
                {
                    return;
                }
                splitTab = tab;
                SecondEditorView.Editor.Language = tab.Language;
                SecondEditorView.Editor.AttachDocument(tab.Document, tab.Caret);
                tab.Document.Changed += SecondDocumentChanged;
                SynchronizeScroll(false, true);
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show(ex.Message);
            }
        }

        private void SecondDocumentChanged(object? sender, EventArgs e)
        {
            if (splitTab == null)
            {
                return;
            }
            splitTab.Dirty = true;
            splitTab.Bytes = null;
            Refresh();
        }

        private void StoreSecondTab()
        {
            if (splitTab == null)
            {
                return;
            }
            splitTab.Caret = SecondEditorView.Editor.CaretOffset;
            splitTab.First = SecondEditorView.Editor.FirstVisibleLine;
            splitTab.Horizontal = SecondEditorView.Editor.HorizontalOffset;
        }

        private void InitializeSplit()
        {
            SecondEditorView.Editor.LoadDefaultLanguages();
            SecondEditorView.Editor.ClipboardFailed += (_, _) => System.Windows.MessageBox.Show("Clipboard is busy. Please try again.");
            EditorView.Editor.GotKeyboardFocus += (_, _) =>
            {
                secondPaneActive = false;
                Refresh();
            };
            SecondEditorView.Editor.GotKeyboardFocus += (_, _) =>
            {
                secondPaneActive = splitOpen;
                Refresh();
            };
            EditorView.ViewportChanged += (_, _) => SynchronizeScroll(false);
            SecondEditorView.ViewportChanged += (_, _) => SynchronizeScroll(true);
            SecondEditorView.Editor.PositionChanged += (_, _) =>
            {
                if (secondPaneActive)
                {
                    Refresh();
                }
            };
        }

        private void ToggleSplit(object sender, RoutedEventArgs e)
        {
            if (splitOpen)
            {
                CloseSplit(sender, e);
            }
            else
            {
                OpenSplit(splitHorizontal);
            }
        }

        private void SplitSideBySide(object sender, RoutedEventArgs e)
        {
            OpenSplit(false);
        }

        private void SplitTopBottom(object sender, RoutedEventArgs e)
        {
            OpenSplit(true);
        }

        private void CloseSplit(object sender, RoutedEventArgs e)
        {
            CloseSplitCore();
            if (activeTab?.Hex != true)
            {
                EditorView.Editor.Focus();
            }
            Refresh();
        }

        private void OpenSplit(bool horizontal)
        {
            if (activeTab == null || activeTab.Hex)
            {
                return;
            }
            if (IsMarkdownDocument)
            {
                horizontal = false;
            }
            var primary = EditorView.Editor;
            var secondary = SecondEditorView.Editor;
            if (!splitOpen)
            {
                secondary.Language = primary.Language;
                secondary.TabSize = primary.TabSize;
                secondary.ShowLineNumbers = primary.ShowLineNumbers;
                secondary.ShowWhitespace = primary.ShowWhitespace;
                secondary.ShowMinimap = primary.ShowMinimap;
                secondary.ApplyAppearance(primary.Appearance);
                secondary.AttachDocument(primary.Document, primary.CaretOffset);
                secondary.ScrollToLine(primary.FirstVisibleLine);
                secondary.ScrollToColumn(primary.HorizontalOffset);
            }
            RememberSplitScroll();
            splitOpen = true;
            splitHorizontal = horizontal;
            ConfigureSplitLayout();
            bool markdown = IsMarkdownDocument;
            SecondEditorView.Visibility = markdown ? Visibility.Collapsed : Visibility.Visible;
            MarkdownPreviewFrame.Visibility = markdown ? Visibility.Visible : Visibility.Collapsed;
            if (markdown)
            {
                MarkdownPreview.BaseUri = GetMarkdownBaseUri();
                MarkdownPreview.MarkdownText = EditorView.Editor.Document.ToString();
            }
            SplitDivider.Visibility = Visibility.Visible;
            SplitButton.Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(54, 85, 121));
            if (!markdown)
            {
                secondary.Focus();
            }
            UpdateMarkdownPreviewWidth();
            SynchronizeScroll(false, true);
        }

        private void ConfigureSplitLayout()
        {
            GridLength star = new(1, GridUnitType.Star);
            GridLength zero = new(0);
            GridLength divider = new(5);
            TextPaneGrid.ColumnDefinitions[0].Width = star;
            TextPaneGrid.ColumnDefinitions[1].Width = splitHorizontal ? zero : divider;
            TextPaneGrid.ColumnDefinitions[2].Width = splitHorizontal ? zero : star;
            TextPaneGrid.RowDefinitions[0].Height = star;
            TextPaneGrid.RowDefinitions[1].Height = splitHorizontal ? divider : zero;
            TextPaneGrid.RowDefinitions[2].Height = splitHorizontal ? star : zero;
            Grid.SetColumn(SecondEditorView, splitHorizontal ? 0 : 2);
            Grid.SetColumn(MarkdownPreviewFrame, splitHorizontal ? 0 : 2);
            Grid.SetRow(MarkdownPreviewFrame, splitHorizontal ? 2 : 0);
            Grid.SetRow(SecondEditorView, splitHorizontal ? 2 : 0);
            Grid.SetColumn(SplitDivider, splitHorizontal ? 0 : 1);
            Grid.SetRow(SplitDivider, splitHorizontal ? 1 : 0);
            SplitDivider.ResizeDirection = splitHorizontal ? GridResizeDirection.Rows : GridResizeDirection.Columns;
            SplitDivider.ResizeBehavior = GridResizeBehavior.PreviousAndNext;
            UpdateMarkdownPreviewWidth();
        }

        private void TextPaneGrid_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            UpdateMarkdownPreviewWidth();
        }

        private void UpdateMarkdownPreviewWidth()
        {
            if (!splitOpen || !IsMarkdownDocument || splitHorizontal)
            {
                MarkdownPreviewFrame.MaxWidth = double.PositiveInfinity;
                return;
            }

            double available = TextPaneGrid.ActualWidth;
            if (available <= 5)
            {
                return;
            }

            // Prevent WebView2's desired size from widening its star column.
            // Use the allocated right-column width after Grid layout, allowing
            // users to resize the panes with the existing splitter.
            double allocated = TextPaneGrid.ColumnDefinitions[2].ActualWidth;
            MarkdownPreviewFrame.MaxWidth = allocated > 0 ? allocated : System.Math.Max(0, (available - 5) / 2);
        }

        private void CloseSplitCore()
        {
            if (!splitOpen)
            {
                return;
            }
            StoreSecondTab();
            EditorView.Editor.SetComparisonLines(Array.Empty<int>(), false);
            SecondEditorView.Editor.SetComparisonLines(Array.Empty<int>(), true);
            differences.Clear();
            differenceIndex = -1;
            if (splitTab != null)
            {
                splitTab.Document.Changed -= SecondDocumentChanged;
                splitTab = null;
            }
            secondPaneActive = false;
            splitOpen = false;
            SecondEditorView.Visibility = Visibility.Collapsed;
            MarkdownPreviewFrame.Visibility = Visibility.Collapsed;
            SplitDivider.Visibility = Visibility.Collapsed;
            SecondEditorView.Editor.AttachDocument(new CodeDocument());
            TextPaneGrid.ColumnDefinitions[1].Width = new GridLength(0);
            TextPaneGrid.ColumnDefinitions[2].Width = new GridLength(0);
            TextPaneGrid.RowDefinitions[1].Height = new GridLength(0);
            TextPaneGrid.RowDefinitions[2].Height = new GridLength(0);
            SplitButton.Background = System.Windows.Media.Brushes.Transparent;
        }
    }
}
