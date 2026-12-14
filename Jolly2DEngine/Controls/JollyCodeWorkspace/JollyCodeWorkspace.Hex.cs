using MessageBox = System.Windows.MessageBox;
using OpenFileDialog = Microsoft.Win32.OpenFileDialog;
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using Microsoft.Win32;
using Jolly2DEngine.Controls.JollyHexEditor;

namespace Jolly2DEngine.Controls.JollyCodeWorkspace
{
    public partial class JollyCodeWorkspace
    {
        private static bool IsBinaryFile(string file) => Path.GetExtension(file).ToLowerInvariant() is ".bin" or ".rom" or ".prg" or ".d64" or ".adf" or ".exe" or ".dll" or ".zip" or ".nes" or ".z64" or ".n64" or ".v64" or ".atr";
        private static readonly UTF8Encoding StrictUtf8 = new(false, true);
        private bool hexScrolling;

        private static byte[] CurrentBytes(TabState tab)
        {
            return tab.Bytes?.ToArray() ?? StrictUtf8.GetBytes(tab.Document.ToString());
        }

        private void InitializeHex()
        {
            HexEditor.PositionChanged += (_, _) =>
            {
                hexScrolling = true;
                HexScroll.Maximum = HexEditor.MaximumRow;
                HexScroll.ViewportSize = HexEditor.VisibleRows;
                HexScroll.LargeChange = HexEditor.VisibleRows;
                HexScroll.Value = HexEditor.FirstRow;
                HexScroll.Visibility = HexEditor.MaximumRow > 0 ? Visibility.Visible : Visibility.Collapsed;
                hexScrolling = false;
                if (activeTab?.Hex == true) Refresh();
            };
        }

        private void HexScrollChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (!hexScrolling && HexEditor != null) HexEditor.ScrollToRow((int)e.NewValue);
        }

        private void ApplyView()
        {
            if (activeTab == null) return;
            bool hex = activeTab.Hex;
            if (hex)
            {
                CloseSplitCore();
            }
            TextPaneGrid.Visibility = hex ? Visibility.Collapsed : Visibility.Visible;
            SplitButton.IsEnabled = !hex;
            HexPanel.Visibility = hex ? Visibility.Visible : Visibility.Collapsed;
            HexMode.Background = hex ? new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(54, 85, 121)) : System.Windows.Media.Brushes.Transparent;
            HexModeIcon.Source = (System.Windows.Media.ImageSource)FindResource(hex ? "IconHexActive" : "IconHex");
            HexMode.ToolTip = hex ? "Switch to Text View" : "Switch to Hex View";
            HexEditor.Document.Changed -= HexChanged;
            if (hex)
            {
                activeTab.Bytes ??= new BinaryDocument(CurrentBytes(activeTab));
                HexEditor.Attach(activeTab.Bytes);
                HexEditor.Document.Changed += HexChanged;
                HexEditor.Move(activeTab.HexCaret);
                HexEditor.ScrollToRow(activeTab.HexFirst);
                HexEditor.Focus();
            }
            else Editor.Focus();
        }

        private void HexChanged(object? sender, EventArgs e)
        {
            if (activeTab?.Hex != true) return;
            dirty = true;
            Refresh();
        }

        private void ViewHex(object sender, RoutedEventArgs e)
        {
            CloseSplitCore();
            if (activeTab == null) return;
            try
            {
                if (activeTab.Hex)
                {
                    byte[] bytes = CurrentBytes(activeTab);
                    string text = StrictUtf8.GetString(bytes);
                    if (text.StartsWith('\uFEFF')) text = text[1..];
                    if (text.Contains('\0')) throw new InvalidDataException("This document contains binary data and cannot safely be edited as text.");
                    StoreTab();
                    switching = true;
                    try
                    {
                        string normalized = text.Replace("\r\n", "\n").Replace('\r', '\n');
                        if (normalized != Editor.Document.ToString()) Editor.Document.Replace(0, Editor.Document.Length, normalized);
                    }
                    finally { switching = false; }
                    activeTab.Hex = false;
                }
                else
                {
                    activeTab.Bytes ??= new BinaryDocument(CurrentBytes(activeTab));
                    activeTab.Hex = true;
                }
                ApplyView();
                Refresh();
            }
            catch (Exception ex) when (ex is DecoderFallbackException or EncoderFallbackException or InvalidDataException)
            {
                MessageBox.Show(ex.Message + " The original bytes have been retained.");
            }
        }

        private void ShowHex(string file)
        {
            try
            {
                var existing = Tabs.Items.Cast<TabState>().FirstOrDefault(t => string.Equals(t.Path, file, StringComparison.OrdinalIgnoreCase));
                if (existing != null)
                {
                    Tabs.SelectedItem = existing;
                    if (!existing.Hex) ViewHex(this, new RoutedEventArgs());
                    return;
                }
                if (new FileInfo(file).Length > 64L * 1024 * 1024) throw new IOException("Binary files are limited to 64 MiB.");
                AddTab(new TabState { Path = file, Hex = true, Bytes = new BinaryDocument(File.ReadAllBytes(file)), Language = "PlainText" });
            }
            catch (Exception ex) { MessageBox.Show(ex.Message); }
        }

        private void OpenHex(object sender, RoutedEventArgs e)
        {
            OpenFileDialog dialog = new();
            if (dialog.ShowDialog() == true) ShowHex(dialog.FileName);
        }

        private void NewHex(object sender, RoutedEventArgs e)
        {
            AddTab(new TabState { Hex = true, Bytes = new BinaryDocument(Array.Empty<byte>()), Language = "PlainText" });
        }
    }
}
