using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using Button = System.Windows.Controls.Button;
using CheckBox = System.Windows.Controls.CheckBox;
using TextBox = System.Windows.Controls.TextBox;
using MessageBox = System.Windows.MessageBox;
using FontFamily = System.Windows.Media.FontFamily;
using ListBox = System.Windows.Controls.ListBox;
using Orientation = System.Windows.Controls.Orientation;
using HorizontalAlignment = System.Windows.HorizontalAlignment;

namespace Jolly2DEngine.Controls.JollyCodeWorkspace
{
    public partial class JollyCodeWorkspace
    {
        private sealed record GrepMatch(string File, int Line, int Column, int Length, string Preview)
        {
            public override string ToString()
            {
                return $"{Path.GetFileName(File)}  ({Line},{Column})   {Preview.Trim()}";
            }
        }

        private void FindInFiles(object sender, RoutedEventArgs e)
        {
            ShowFileGrep();
        }

        private void ShowFileGrep()
        {
            Window dialog = new Window
            {
                Title = "File Grep",
                Width = 900,
                Height = 650,
                MinWidth = 620,
                MinHeight = 430,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = Window.GetWindow(this),
                Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(29, 39, 51)),
                Foreground = System.Windows.Media.Brushes.White
            };

            Grid layout = new Grid { Margin = new Thickness(12) };
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            TextBox pattern = new TextBox { Text = SearchBox.Text, MinWidth = 220, Margin = new Thickness(6) };
            TextBox filter = new TextBox { Text = "*.cs;*.xaml;*.xml;*.json;*.md;*.txt", Margin = new Thickness(6) };
            TextBox directory = new TextBox { Text = Directory.GetCurrentDirectory(), Margin = new Thickness(6) };
            CheckBox ignoreCase = new CheckBox { Content = "Ignore case", IsChecked = true, Margin = new Thickness(8) };
            CheckBox regex = new CheckBox { Content = "Regular expression", Margin = new Thickness(8) };
            CheckBox wholeWord = new CheckBox { Content = "Whole word", Margin = new Thickness(8) };
            CheckBox recursive = new CheckBox { Content = "Subdirectories", IsChecked = true, Margin = new Thickness(8) };
            CheckBox openDocuments = new CheckBox { Content = "Search open documents instead of disk", Margin = new Thickness(8) };
            ListBox results = new ListBox { Margin = new Thickness(0, 8, 0, 8), FontFamily = new FontFamily("Consolas"), FontSize = 12 };
            TextBlock status = new TextBlock { Text = "Ready", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8) };
            Button search = new Button { Content = "Search", MinWidth = 90, Margin = new Thickness(5), Padding = new Thickness(10, 5, 10, 5) };
            Button cancel = new Button { Content = "Cancel", MinWidth = 90, Margin = new Thickness(5), Padding = new Thickness(10, 5, 10, 5), IsEnabled = false };
            Button browse = new Button { Content = "Browse...", Margin = new Thickness(5) };
            CancellationTokenSource? cancellation = null;
            List<GrepMatch> found = new List<GrepMatch>();

            StackPanel row0 = new StackPanel { Orientation = Orientation.Horizontal };
            row0.Children.Add(new TextBlock { Text = "Pattern", Width = 75, VerticalAlignment = VerticalAlignment.Center });
            pattern.Width = 530;
            row0.Children.Add(pattern);
            Grid.SetRow(row0, 0);
            layout.Children.Add(row0);

            StackPanel row1 = new StackPanel { Orientation = Orientation.Horizontal };
            row1.Children.Add(new TextBlock { Text = "Files", Width = 75, VerticalAlignment = VerticalAlignment.Center });
            filter.Width = 530;
            row1.Children.Add(filter);
            Grid.SetRow(row1, 1);
            layout.Children.Add(row1);

            DockPanel row2 = new DockPanel();
            row2.Children.Add(new TextBlock { Text = "Directory", Width = 75, VerticalAlignment = VerticalAlignment.Center });
            DockPanel.SetDock(browse, Dock.Right);
            row2.Children.Add(browse);
            row2.Children.Add(directory);
            Grid.SetRow(row2, 2);
            layout.Children.Add(row2);

            WrapPanel options = new WrapPanel();
            options.Children.Add(ignoreCase);
            options.Children.Add(regex);
            options.Children.Add(wholeWord);
            options.Children.Add(recursive);
            options.Children.Add(openDocuments);
            Grid.SetRow(options, 3);
            layout.Children.Add(options);

            Grid.SetRow(results, 4);
            layout.Children.Add(results);

            DockPanel footer = new DockPanel();
            StackPanel actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            actions.Children.Add(search);
            actions.Children.Add(cancel);
            DockPanel.SetDock(actions, Dock.Right);
            footer.Children.Add(actions);
            footer.Children.Add(status);
            Grid.SetRow(footer, 5);
            layout.Children.Add(footer);
            dialog.Content = layout;

            browse.Click += (_, _) =>
            {
                OpenFolderDialog picker = new OpenFolderDialog { InitialDirectory = directory.Text };
                if (picker.ShowDialog(dialog) == true)
                {
                    directory.Text = picker.FolderName;
                }
            };

            openDocuments.Checked += (_, _) => { directory.IsEnabled = false; browse.IsEnabled = false; filter.IsEnabled = false; };
            openDocuments.Unchecked += (_, _) => { directory.IsEnabled = true; browse.IsEnabled = true; filter.IsEnabled = true; };
            cancel.Click += (_, _) => cancellation?.Cancel();
            dialog.Closed += (_, _) => cancellation?.Cancel();

            results.MouseDoubleClick += (_, _) =>
            {
                if (results.SelectedItem is not GrepMatch match)
                {
                    return;
                }
                LoadFile(match.File);
                if (activeTab == null || !string.Equals(activeTab.Path, match.File, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                // Use the active document, not the disk copy: open tabs can contain unsaved edits.
                int lineIndex = System.Math.Clamp(match.Line - 1, 0, Editor.Document.LineCount - 1);
                int lineStart = Editor.Document.LineStart(lineIndex);
                int lineEnd = lineIndex + 1 < Editor.Document.LineCount
                    ? Editor.Document.LineStart(lineIndex + 1)
                    : Editor.Document.Length;

                // Select the complete line, excluding its line break.
                int lineLength = System.Math.Max(0, lineEnd - lineStart);
                if (lineLength > 0 && Editor.Document.ToString().AsSpan(lineStart, lineLength).EndsWith("\n"))
                {
                    lineLength--;
                }
                if (lineLength > 0 && Editor.Document.ToString()[lineStart + lineLength - 1] == '\r')
                {
                    lineLength--;
                }
                Editor.Select(lineStart, lineLength);
                Editor.ScrollToLine(System.Math.Max(0, lineIndex - System.Math.Max(1, Editor.VisibleLines / 3)));
                Editor.Focus();
            };

            search.Click += async (_, _) =>
            {
                if (string.IsNullOrWhiteSpace(pattern.Text))
                {
                    MessageBox.Show(dialog, "Enter a search pattern.", "File Grep");
                    return;
                }
                if (openDocuments.IsChecked != true && !Directory.Exists(directory.Text))
                {
                    MessageBox.Show(dialog, "Select an existing directory.", "File Grep");
                    return;
                }

                Regex expression;
                try
                {
                    string term = regex.IsChecked == true ? pattern.Text : Regex.Escape(pattern.Text);
                    if (wholeWord.IsChecked == true)
                    {
                        term = @"\b(?:" + term + @")\b";
                    }
                    expression = new Regex(term,
                        (ignoreCase.IsChecked == true ? RegexOptions.IgnoreCase : RegexOptions.None) | RegexOptions.Compiled,
                        TimeSpan.FromMilliseconds(300));
                }
                catch (ArgumentException ex)
                {
                    MessageBox.Show(dialog, ex.Message, "Invalid regular expression");
                    return;
                }

                cancellation?.Dispose();
                cancellation = new CancellationTokenSource();
                CancellationToken token = cancellation.Token;
                search.IsEnabled = false;
                cancel.IsEnabled = true;
                results.ItemsSource = null;
                status.Text = "Searching...";

                string root = directory.Text;
                string[] patterns = filter.Text.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                bool includeSubdirectories = recursive.IsChecked == true;
                bool useOpenDocuments = openDocuments.IsChecked == true;
                var documents = useOpenDocuments
                    ? Tabs.Items.Cast<TabState>().Where(t => t.Path != null)
                        .Select(t => (File: t.Path!, Text: t.Document.ToString())).ToArray()
                    : Array.Empty<(string File, string Text)>();

                try
                {
                    found = await Task.Run(() =>
                    {
                        List<GrepMatch> matches = new List<GrepMatch>();
                        IEnumerable<(string File, string Text)> sources;
                        if (useOpenDocuments)
                        {
                            sources = documents;
                        }
                        else
                        {
                            EnumerationOptions enumeration = new EnumerationOptions
                            {
                                RecurseSubdirectories = includeSubdirectories,
                                IgnoreInaccessible = true,
                                AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.System
                            };
                            sources = Directory.EnumerateFiles(root, "*", enumeration)
                                .Where(f => patterns.Length == 0 || patterns.Any(p => System.IO.Enumeration.FileSystemName.MatchesSimpleExpression(p, Path.GetFileName(f), true)))
                                .Select(f =>
                                {
                                    try
                                    {
                                        if (new FileInfo(f).Length > 4 * 1024 * 1024)
                                        {
                                            return (File: f, Text: string.Empty);
                                        }
                                        string content = File.ReadAllText(f);
                                        return content.IndexOf('\0') >= 0 ? (File: f, Text: string.Empty) : (File: f, Text: content);
                                    }
                                    catch (Exception)
                                    {
                                        return (File: f, Text: string.Empty);
                                    }
                                });
                        }
                        foreach (var source in sources)
                        {
                            token.ThrowIfCancellationRequested();
                            if (string.IsNullOrEmpty(source.Text))
                            {
                                continue;
                            }
                            string[] lines = source.Text.Split('\n');
                            for (int line = 0; line < lines.Length; line++)
                            {
                                token.ThrowIfCancellationRequested();
                                foreach (Match match in expression.Matches(lines[line]))
                                {
                                    matches.Add(new GrepMatch(source.File, line + 1, match.Index + 1, match.Length, lines[line].TrimEnd('\r')));
                                    if (matches.Count >= 10000)
                                    {
                                        return matches;
                                    }
                                }
                            }
                        }
                        return matches;
                    }, token);
                    results.ItemsSource = found;
                    status.Text = $"{found.Count} matches in {found.Select(m => m.File).Distinct(StringComparer.OrdinalIgnoreCase).Count()} files";
                }
                catch (OperationCanceledException)
                {
                    status.Text = "Search cancelled";
                }
                catch (Exception ex)
                {
                    status.Text = "Search failed";
                    MessageBox.Show(dialog, ex.Message, "File Grep");
                }
                finally
                {
                    search.IsEnabled = true;
                    cancel.IsEnabled = false;
                }
            };

            dialog.PreviewKeyDown += (_, e) =>
            {
                if (e.Key == Key.Escape && cancel.IsEnabled)
                {
                    cancellation?.Cancel();
                    e.Handled = true;
                }
            };
            pattern.Focus();
            dialog.Show();
        }
    }
}
