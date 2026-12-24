using MessageBox = System.Windows.MessageBox;
using OpenFileDialog = Microsoft.Win32.OpenFileDialog;
using SaveFileDialog = Microsoft.Win32.SaveFileDialog;
using OpenFolderDialog = Microsoft.Win32.OpenFolderDialog;
using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using Microsoft.Win32;
using Jolly2DEngine.Controls.JollyCodeEditor;
using System.Text.Json;

namespace Jolly2DEngine.Controls.JollyCodeWorkspace
{
    public partial class JollyCodeWorkspace : System.Windows.Controls.UserControl
    {
        public Jolly2DEngine.Controls.JollyCodeEditor.JollyCodeEditor Editor => secondPaneActive ? SecondEditorView.Editor : EditorView.Editor;
        // Public Markdown integration API; the workspace retains ownership of its tabs.
        public string? ActiveFilePath => path;
        public bool IsMarkdownDocument => path != null &&
            (path.EndsWith(".md", StringComparison.OrdinalIgnoreCase) ||
             path.EndsWith(".markdown", StringComparison.OrdinalIgnoreCase) ||
             path.EndsWith(".mdown", StringComparison.OrdinalIgnoreCase));
        public string ActiveDocumentText => Editor.Document.ToString();
        public event EventHandler? ActiveDocumentContentChanged;
        public event EventHandler? ActiveDocumentChanged;
        private string? path;
        private bool dirty, updating;
        private bool switching;
        private sealed class TabState
        {
            public string? Path;
            public CodeDocument Document = new();
            public int First;
            public int Horizontal;
            public string Language = "CSharp";
            public bool Dirty;
            public int Caret;
            public bool Hex;
            public Jolly2DEngine.Controls.JollyHexEditor.BinaryDocument? Bytes;
            public int HexCaret, HexFirst;
            public override string ToString() => (Path == null ? "Untitled" : System.IO.Path.GetFileName(Path)) + (Dirty ? " *" : "");
        }
        private TabState? activeTab;
        private readonly System.Windows.Threading.DispatcherTimer markdownRefreshTimer = new()
        {
            Interval = TimeSpan.FromMilliseconds(220)
        };

        private void StoreTab()
        {
            StoreSecondTab();
            if (activeTab == null) return;
            activeTab.Path = path;
            if (activeTab.Hex)
            {
                activeTab.HexCaret = HexEditor.Offset;
                activeTab.HexFirst = HexEditor.FirstRow;
            }
            activeTab.First = EditorView.Editor.FirstVisibleLine;
            activeTab.Horizontal = EditorView.Editor.HorizontalOffset;
            activeTab.Language = EditorView.Editor.Language;
            activeTab.Dirty = dirty;
            activeTab.Caret = EditorView.Editor.CaretOffset;
        }

        private void SwitchTab(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            if (switching || Tabs.SelectedItem is not TabState next) return;
            StoreTab();
            CloseSplitCore();
            switching = true;
            activeTab = next;
            path = next.Path;
            Editor.Language = next.Language;
            Editor.Document.Changed -= DocumentChanged;
            Editor.AttachDocument(next.Document, next.Caret);
            Editor.Document.Changed += DocumentChanged;
            Editor.ScrollToLine(next.First);
            Editor.ScrollToColumn(next.Horizontal);
            dirty = next.Dirty;
            ApplyView();
            switching = false;
            Refresh();
            UpdateMarkdownFormattingBar();
            ActiveDocumentChanged?.Invoke(this, EventArgs.Empty);
        }

        private void AddTab(TabState tab)
        {
            Tabs.Items.Add(tab);
            Tabs.SelectedItem = tab;
        }

        private void CloseTab(object sender, RoutedEventArgs e)
        {
            CloseSplitCore();
            if (activeTab == null || !Confirm()) return;
            switching = true;
            Tabs.Items.Remove(activeTab);
            activeTab = null;
            switching = false;
            if (Tabs.Items.Count == 0) AddTab(new TabState());
            else
            {
                Tabs.SelectedIndex = 0;
                SwitchTab(Tabs, null!);
            }
        }

        private void CloseTabFromButton(object sender, RoutedEventArgs e)
        {
            e.Handled = true;
            if (sender is not System.Windows.Controls.Button button || button.Tag is not TabState target)
            {
                return;
            }
            if (target == activeTab)
            {
                CloseTab(sender, e);
                return;
            }
            if (target.Dirty && MessageBox.Show("Discard unsaved changes in " + target + "?", "Code workspace", MessageBoxButton.YesNo) != MessageBoxResult.Yes)
            {
                return;
            }
            if (target == splitTab)
            {
                CloseSplitCore();
            }
            Tabs.Items.Remove(target);
        }

        private void ToggleWhitespace(object sender, RoutedEventArgs e)
        {
            Editor.ShowWhitespace = !Editor.ShowWhitespace;
            Editor.RefreshAppearance();
        }

        public JollyCodeWorkspace()
        {
            InitializeComponent();
            InitializeMarkdownImageDrop();
            PreviewKeyDown += (_, args) =>
            {
                if (args.Key == System.Windows.Input.Key.F &&
                    System.Windows.Input.Keyboard.Modifiers ==
                    (System.Windows.Input.ModifierKeys.Control | System.Windows.Input.ModifierKeys.Shift))
                {
                    ShowFileGrep();
                    args.Handled = true;
                }
            };
            InitializeHex();
            InitializeSplit();
            markdownRefreshTimer.Tick += (_, _) =>
            {
                markdownRefreshTimer.Stop();
                if (splitOpen && IsMarkdownDocument)
                {
                    MarkdownPreview.BaseUri = GetMarkdownBaseUri();
                    MarkdownPreview.MarkdownText = EditorView.Editor.Document.ToString();
                }
            };
            

            Editor.LoadDefaultLanguages();
            Editor.ClipboardFailed += (_, _) => MessageBox.Show("Clipboard is busy. Please try again.");
            Editor.Document.Changed += DocumentChanged;
            Editor.PositionChanged += (_, _) => Refresh();
            Editor.SizeChanged += (_, _) => Refresh();
            Editor.Document.Load("using System;\n\nnamespace JollyDemo\n{\n    public class Program\n    {\n        public static void Main()\n        {\n            Console.WriteLine(\"Hello, World!\");\n        }\n    }\n}\n");
            dirty = false;
            Refresh();
            activeTab = new TabState { Document = Editor.Document };
            switching = true;
            Tabs.Items.Add(activeTab);
            Tabs.SelectedItem = activeTab;
            switching = false;

            
        }

        public string SettingsKey { get; set; } = "JollyCodeWorkspace";
        public event EventHandler? AboutRequested;
        public void RestoreWorkspace()
        {
            LoadEditorAppearance();
            RestoreSession();
        }
        public void SaveWorkspace()
        {
            StoreTab();
            SaveSession();
        }

        public void SetStatus(string message, double? progress = null)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.Invoke(() => SetStatus(message, progress));
                return;
            }
            Status.Text = message;
            StatusProgress.Visibility = progress.HasValue ? Visibility.Visible : Visibility.Collapsed;
            StatusProgress.Value = progress ?? 0;
        }

        private void About(object sender, RoutedEventArgs e) => AboutRequested?.Invoke(this, EventArgs.Empty);

        private void DocumentChanged(object? sender, EventArgs e)
        {
            if (!switching)
            {
                if (activeTab != null) activeTab.Bytes = null;
                dirty = true;
                Refresh();
                if (splitOpen && IsMarkdownDocument)
                {
                    markdownRefreshTimer.Stop();
                    markdownRefreshTimer.Start();
                }
                ActiveDocumentContentChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        private sealed record RecoveryTab(string? Path, string? Text, string Language, int Caret, int First, int Horizontal, bool Hex = false, byte[]? Bytes = null);

        private string SessionPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), SettingsKey, "session-v6.json");

        private void SaveSession()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(SessionPath)!);
                var files = Tabs.Items.Cast<TabState>().Where(t => t.Path != null || t.Dirty).Select(t => new RecoveryTab(t.Path, t.Dirty ? t.Document.ToString() : null, t.Language, t.Caret, t.First, t.Horizontal, t.Hex, t.Bytes?.ToArray())).ToArray();
                File.WriteAllText(SessionPath, JsonSerializer.Serialize(files));
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        private void RestoreSession()
        {
            try
            {
                if (!File.Exists(SessionPath))
                {
                    return;
                }
                var files = JsonSerializer.Deserialize<RecoveryTab[]>(File.ReadAllText(SessionPath)) ?? Array.Empty<RecoveryTab>();
                foreach (var file in files)
                {
                    if (file.Text == null && file.Bytes == null && !File.Exists(file.Path))
                    {
                        continue;
                    }
                    TabState tab = new() { Path = file.Path, Language = file.Language, Dirty = file.Text != null, Caret = file.Caret, First = file.First, Horizontal = file.Horizontal };
                    tab.Hex = file.Hex;
                    if (file.Bytes != null) tab.Bytes = new Jolly2DEngine.Controls.JollyHexEditor.BinaryDocument(file.Bytes);
                    tab.Document.Load(file.Text ?? (file.Hex ? "" : File.ReadAllText(file.Path!)));
                    AddTab(tab);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                Status.Text = "Previous session could not be restored.";
            }
        }

        private void Refresh()
        {
            if (updating || Editor == null || Tabs == null) return;
            updating = true;
            Status.Text = $"Ln {Editor.CaretLine}, Col {Editor.CaretColumn}    |    {Editor.Document.LineCount:N0} lines    |    {Editor.Document.Length:N0} characters    |    {Editor.Language}";
            if (activeTab?.Hex == true) Status.Text = $"Offset {HexEditor.Offset:X8} | {HexEditor.Document.Length:N0} bytes";
            FileTitle.Text = (path == null ? "Untitled" : Path.GetFileName(path)) + (dirty ? " *" : "");
            if (!switching && activeTab != null && (activeTab.Path != path || activeTab.Dirty != dirty))
            {
                activeTab.Path = path;
                activeTab.Dirty = dirty;
                int selected = Tabs.SelectedIndex;
                switching = true;
                Tabs.Items.Refresh();
                Tabs.SelectedIndex = selected;
                switching = false;
            }
            UpdateMarkdownFormattingBar();
            updating = false;
        }

        private bool Confirm() => !dirty || MessageBox.Show("Discard unsaved changes?", "Code workspace", MessageBoxButton.YesNo) == MessageBoxResult.Yes;
        private void ScrollChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (!updating && Editor != null) Editor.ScrollToDisplayLine((int)e.NewValue);
        }

        public void LoadFile(string file)
        {
            if (IsBinaryFile(file))
            {
                ShowHex(file);
                return;
            }
            try
            {
                var existing = Tabs.Items.Cast<TabState>().FirstOrDefault(t => string.Equals(t.Path, file, StringComparison.OrdinalIgnoreCase));
                if (existing != null)
                {
                    Tabs.SelectedItem = existing;
                    return;
                }
                string text = File.ReadAllText(file);
                string language = Path.GetExtension(file).ToLowerInvariant() switch { ".cs" => "CSharp", ".cpp" or ".c" or ".h" => "Cpp", ".asm" or ".s" => "AssemblyX64", ".js" => "JavaScript", ".html" => "HTML", ".css" => "CSS", ".sql" => "SQL", ".md" => "Markdown", ".st" => "StructuredText", ".xml" or ".xaml" => "XML", ".json" => "JSON", ".py" => "Python", ".hlsl" => "HLSL", _ => "PlainText" };
                TabState tab = new() { Path = file, Language = language };
                tab.Document.Load(text);
                tab.Bytes = new Jolly2DEngine.Controls.JollyHexEditor.BinaryDocument(File.ReadAllBytes(file));
                AddTab(tab);
            }
            catch (Exception ex) { MessageBox.Show(ex.Message); }
        }

        private void NewFile(object sender, RoutedEventArgs e)
        {
            AddTab(new TabState());
        }

        private void OpenFile(object sender, RoutedEventArgs e)
        {
            OpenFileDialog dialog = new();
            if (dialog.ShowDialog() == true) LoadFile(dialog.FileName);
        }

        private void SaveFile(object sender, RoutedEventArgs e)
        {
            if (secondPaneActive && splitTab != null)
            {
                SaveSecondFile(false);
                return;
            }
            if (path == null) { SaveAs(sender, e); return; }
            Write(path);
        }

        private void SaveAs(object sender, RoutedEventArgs e)
        {
            if (secondPaneActive && splitTab != null)
            {
                SaveSecondFile(true);
                return;
            }
            SaveFileDialog dialog = new() { FileName = path == null ? "Untitled.cs" : Path.GetFileName(path) };
            if (dialog.ShowDialog() == true) Write(dialog.FileName);
        }

        private void SaveSecondFile(bool saveAs)
        {
            if (splitTab == null)
            {
                return;
            }
            string? file = splitTab.Path;
            if (saveAs || file == null)
            {
                SaveFileDialog dialog = new() { FileName = file == null ? "Untitled.cs" : Path.GetFileName(file) };
                if (dialog.ShowDialog() != true)
                {
                    return;
                }
                file = dialog.FileName;
            }
            try
            {
                File.WriteAllBytes(file, CurrentBytes(splitTab));
                splitTab.Path = file;
                splitTab.Dirty = false;
                switching = true;
                try { Tabs.Items.Refresh(); }
                finally { switching = false; }
                Refresh();
            }
            catch (Exception ex) { MessageBox.Show(ex.Message); }
        }

        private void Write(string file)
        {
            try
            {
                File.WriteAllBytes(file, activeTab == null ? StrictUtf8.GetBytes(Editor.Document.ToString()) : CurrentBytes(activeTab));
                path = file;
                dirty = false;
                Refresh();
            }
            catch (Exception ex) { MessageBox.Show(ex.Message); }
        }

        private void OpenFolder(object sender, RoutedEventArgs e)
        {
            OpenFolderDialog dialog = new();
            if (dialog.ShowDialog() != true) return;
            try { Files.ItemsSource = Directory.GetFiles(dialog.FolderName); }
            catch (Exception ex) { MessageBox.Show(ex.Message); }
        }

        private void OpenSelected(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (Files.SelectedItem is string file) LoadFile(file);
        }

        private void FindNext(object sender, RoutedEventArgs e)
        {
            if (activeTab?.Hex == true) return;
            string query = SearchBox.Text;
            if (query.Length == 0) return;
            string text = Editor.Document.ToString();
            try
            {
                string pattern = RegexSearch.IsChecked == true ? query : Regex.Escape(query);
                Regex regex = new(pattern, RegexOptions.None, TimeSpan.FromMilliseconds(250));
                Editor.SetSearchMatches(regex.Matches(text).Cast<Match>().Select(m => (m.Index, m.Length)));
                Match match = regex.Match(text, System.Math.Min(text.Length, Editor.CaretOffset));
                if (!match.Success)
                {
                    match = regex.Match(text);
                }
                if (match.Success)
                {
                    Editor.Select(match.Index, match.Length);
                    Editor.Focus();
                }
            }
            catch (Exception ex) when (ex is ArgumentException or RegexMatchTimeoutException)
            {
                MessageBox.Show(ex.Message);
            }
        }

        private void ReplaceAll(object sender, RoutedEventArgs e)
        {
            if (activeTab?.Hex == true) return;
            if (SearchBox.Text.Length == 0)
            {
                return;
            }
            try
            {
                string text = Editor.Document.ToString();
                string result = RegexSearch.IsChecked == true
                    ? Regex.Replace(text, SearchBox.Text, Replacement.Text, RegexOptions.None, TimeSpan.FromMilliseconds(250))
                    : text.Replace(SearchBox.Text, Replacement.Text, StringComparison.Ordinal);
                Editor.Document.Replace(0, Editor.Document.Length, result);
            }
            catch (Exception ex) when (ex is ArgumentException or RegexMatchTimeoutException)
            {
                MessageBox.Show(ex.Message);
            }
        }

        private void GoToLine(object sender, RoutedEventArgs e)
        {
            if (activeTab?.Hex == true) return;
            if (int.TryParse(LineBox.Text, out int line) && line >= 1 && line <= Editor.Document.LineCount)
            {
                Editor.Select(Editor.Document.LineStart(line - 1), 0);
                Editor.Focus();
            }
        }

        private void HorizontalChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (!updating && Editor != null)
            {
                Editor.ScrollToColumn((int)e.NewValue);
            }
        }

        private void CutEditor(object sender, RoutedEventArgs e)
        {
            if (activeTab?.Hex == true)
            {
                try { HexEditor.Copy(); HexEditor.DeleteSelection(); HexEditor.Focus(); }
                catch (Exception ex) { MessageBox.Show(ex.Message); }
                return;
            }
            Editor.CutSelection();
            Editor.Focus();
        }

        private void CopyEditor(object sender, RoutedEventArgs e)
        {
            if (activeTab?.Hex == true)
            {
                try { HexEditor.Copy(); HexEditor.Focus(); }
                catch (Exception ex) { MessageBox.Show(ex.Message); }
                return;
            }
            Editor.CopySelection();
            Editor.Focus();
        }

        private void PasteEditor(object sender, RoutedEventArgs e)
        {
            if (activeTab?.Hex == true)
            {
                try { HexEditor.Paste(); HexEditor.Focus(); }
                catch (Exception ex) { MessageBox.Show(ex.Message); }
                return;
            }
            Editor.PasteClipboard();
            Editor.Focus();
        }

        private void UndoEditor(object sender, RoutedEventArgs e)
        {
            if (activeTab?.Hex == true)
            {
                try { HexEditor.Document.Undo(); HexEditor.Focus(); }
                catch (Exception ex) { MessageBox.Show(ex.Message); }
                return;
            }
            Editor.UndoEdit();
            Editor.Focus();
        }

        private void RedoEditor(object sender, RoutedEventArgs e)
        {
            if (activeTab?.Hex == true)
            {
                try { HexEditor.Document.Redo(); HexEditor.Focus(); }
                catch (Exception ex) { MessageBox.Show(ex.Message); }
                return;
            }
            Editor.RedoEdit();
            Editor.Focus();
        }

        private void SelectAllEditor(object sender, RoutedEventArgs e)
        {
            if (activeTab?.Hex == true)
            {
                try { HexEditor.Move(0); HexEditor.Move(HexEditor.Document.Length, true); HexEditor.Focus(); }
                catch (Exception ex) { MessageBox.Show(ex.Message); }
                return;
            }
            Editor.Select(0, Editor.Document.Length);
            Editor.Focus();
        }

    }
}
