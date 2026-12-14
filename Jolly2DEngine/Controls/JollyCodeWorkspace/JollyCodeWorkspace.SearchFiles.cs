using MessageBox = System.Windows.MessageBox;
using OpenFolderDialog = Microsoft.Win32.OpenFolderDialog;
using Button = System.Windows.Controls.Button;
using ListBox = System.Windows.Controls.ListBox;
using DockPanel = System.Windows.Controls.DockPanel;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace Jolly2DEngine.Controls.JollyCodeWorkspace
{
    public partial class JollyCodeWorkspace
    {
        private void FindInFiles(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(SearchBox.Text))
            {
                MessageBox.Show("Enter a search term in the toolbar first.");
                return;
            }
            OpenFolderDialog folder = new();
            if (folder.ShowDialog() != true)
            {
                return;
            }
            try
            {
                Regex regex = new(RegexSearch.IsChecked == true ? SearchBox.Text : Regex.Escape(SearchBox.Text), RegexOptions.None, TimeSpan.FromMilliseconds(250));
                string replacement = Replacement.Text;
                bool useRegex = RegexSearch.IsChecked == true;
                List<(string Path, string Original, string Updated, int Count)> matches = new();
                int skipped = 0;
                foreach (string file in Directory.EnumerateFiles(folder.FolderName, "*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.Hidden | FileAttributes.System }))
                {
                    if (Path.GetExtension(file).ToLowerInvariant() is not (".cs" or ".cpp" or ".c" or ".h" or ".asm" or ".s" or ".xml" or ".xaml" or ".json" or ".txt" or ".md" or ".py" or ".js" or ".hlsl" or ".sql" or ".st" or ".css" or ".html"))
                    {
                        continue;
                    }
                    try
                    {
                        if (new FileInfo(file).Length > 1024 * 1024 || Tabs.Items.Cast<TabState>().Any(t => string.Equals(t.Path, file, StringComparison.OrdinalIgnoreCase)))
                        {
                            skipped++;
                            continue;
                        }
                        byte[] bytes = File.ReadAllBytes(file);
                        if (bytes.Contains((byte)0) || bytes.AsSpan().StartsWith(new byte[] { 239, 187, 191 }))
                        {
                            skipped++;
                            continue;
                        }
                        string original = new UTF8Encoding(false, true).GetString(bytes);
                        int count = regex.Matches(original).Count;
                        if (count > 0)
                        {
                            string updated = useRegex ? regex.Replace(original, replacement) : regex.Replace(original, _ => replacement);
                            matches.Add((file, original, updated, count));
                        }
                        if (matches.Count >= 500)
                        {
                            break;
                        }
                    }
                    catch (Exception)
                    {
                        skipped++;
                    }
                }
                Window results = new() { Owner = System.Windows.Window.GetWindow(this), Title = $"Find in files — {matches.Count} files, {skipped} skipped (limit 500)", Width = 850, Height = 550 };
                DockPanel panel = new();
                Button replace = new() { Content = "Replace in listed files (creates .jollybak backups)" };
                DockPanel.SetDock(replace, Dock.Bottom);
                panel.Children.Add(replace);
                ListBox list = new() { ItemsSource = matches.Select(m => $"{m.Count} matches — {m.Path}").ToArray() };
                panel.Children.Add(list);
                list.MouseDoubleClick += (_, _) => { if (list.SelectedIndex >= 0) { LoadFile(matches[list.SelectedIndex].Path); results.Close(); } };
                replace.Click += (_, _) =>
                {
                    if (MessageBox.Show(results, $"Replace matches in {matches.Count} files?", "Code workspace", MessageBoxButton.YesNo) != MessageBoxResult.Yes)
                    {
                        return;
                    }
                    int changed = 0;
                    foreach (var match in matches)
                    {
                        try
                        {
                            if (File.ReadAllText(match.Path) != match.Original || File.Exists(match.Path + ".jollybak"))
                            {
                                continue;
                            }
                            File.Copy(match.Path, match.Path + ".jollybak");
                            File.WriteAllText(match.Path, match.Updated, new UTF8Encoding(false));
                            changed++;
                        }
                        catch (Exception ex)
                        {
                            System.Diagnostics.Debug.WriteLine(ex);
                        }
                    }
                    MessageBox.Show(results, $"Updated {changed} of {matches.Count} files.");
                    results.Close();
                };
                results.Content = panel;
                results.ShowDialog();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }
        }
    }
}
