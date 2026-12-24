using System;
using System.Windows;
using System.Windows.Controls;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Win32;
using Microsoft.Web.WebView2.Wpf;
using Jolly2DEngine.Controls.JollyMarkdown;

namespace Jolly2DEngine.Controls.JollyCodeWorkspace
{
    public partial class JollyCodeWorkspace
    {
        private void UpdateMarkdownFormattingBar()
        {
            if (MarkdownMenu != null)
            {
                MarkdownMenu.Visibility = IsMarkdownDocument && activeTab?.Hex != true ? Visibility.Visible : Visibility.Collapsed;
            }

            if (MarkdownFormattingBar != null)
            {
                MarkdownFormattingBar.Visibility = IsMarkdownDocument && activeTab?.Hex != true
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            }
        }

        private void MarkdownFormat(object sender, RoutedEventArgs e)
        {
            if (sender is System.Windows.Controls.Button button && button.Tag is string command)
            {
                ApplyMarkdownFormat(command);
            }
        }

        private void MarkdownFormatMenu(object sender, RoutedEventArgs e)
        {
            if (sender is System.Windows.Controls.MenuItem item && item.Tag is string command)
            {
                ApplyMarkdownFormat(command);
            }
        }

        private void ApplyMarkdownFormat(string command)
        {
            if (!IsMarkdownDocument)
            {
                return;
            }

            var editor = Editor;
            int start = editor.SelectionStart;
            int length = editor.SelectionLength;
            string selected = editor.Document.GetText(start, length);
            string replacement;
            int selectionOffset = 0;
            int selectionLength = 0;

            switch (command)
            {
                case "Bold":
                    replacement = "**" + (length > 0 ? selected : "bold text") + "**";
                    selectionOffset = 2;
                    selectionLength = length > 0 ? length : 9;
                    break;
                case "Italic":
                    replacement = "*" + (length > 0 ? selected : "italic text") + "*";
                    selectionOffset = 1;
                    selectionLength = length > 0 ? length : 11;
                    break;
                case "Link":
                    replacement = "[" + (length > 0 ? selected : "link text") + "](https://example.com)";
                    selectionOffset = 1;
                    selectionLength = length > 0 ? length : 9;
                    break;
                case "Strike":
                    replacement = "~~" + (length > 0 ? selected : "strikethrough") + "~~";
                    selectionOffset = 2;
                    selectionLength = length > 0 ? length : 13;
                    break;
                case "Underline":
                    replacement = "<u>" + (length > 0 ? selected : "underlined text") + "</u>";
                    break;
                case "Super":
                    replacement = "^" + (length > 0 ? selected : "superscript") + "^";
                    break;
                case "Sub":
                    replacement = "~" + (length > 0 ? selected : "subscript") + "~";
                    break;
                case "Autolink":
                    replacement = "<" + (length > 0 ? selected : "https://example.com") + ">";
                    break;
                case "Image":
                    InsertMarkdownImageFromPicker();
                    return;
                case "Reference":
                    replacement = "[" + (length > 0 ? selected : "link text") + "][reference]\n\n[reference]: https://example.com";
                    break;
                case "Footnote":
                    replacement = "[^1]\n\n[^1]: " + (length > 0 ? selected : "Footnote text");
                    break;
                case "Table":
                    replacement = "| Column 1 | Column 2 |\n| --- | --- |\n| Value 1 | Value 2 |";
                    break;
                case "Definition":
                    replacement = (length > 0 ? selected : "Term") + "\n: Definition";
                    break;
                case "Abbreviation":
                    replacement = (length > 0 ? selected : "HTML") + "\n\n*[HTML]: HyperText Markup Language";
                    break;
                case "Emoji":
                    replacement = ":smile:";
                    break;
                case "CodeBlock":
                    replacement = "```\n" + selected + "\n```";
                    break;
                case "Code":
                    if (selected.Contains('\n'))
                    {
                        replacement = "```\n" + selected.TrimEnd('\n') + "\n```";
                        selectionOffset = 4;
                        selectionLength = selected.TrimEnd('\n').Length;
                    }
                    else
                    {
                        replacement = "`" + (length > 0 ? selected : "code") + "`";
                        selectionOffset = 1;
                        selectionLength = length > 0 ? length : 4;
                    }
                    break;
                case "Rule":
                    replacement = "\n---\n";
                    break;
                case "H1":
                case "H2":
                case "H3":
                case "H4":
                case "H5":
                case "H6":
                case "Task":
                case "Bullet":
                case "Number":
                case "Quote":
                    // Prefix the complete selected lines, not just the selected characters.
                    int firstLine = editor.Document.LineOf(start);
                    int lastLine = editor.Document.LineOf(System.Math.Max(start, start + length - (length > 0 ? 1 : 0)));
                    start = editor.Document.LineStart(firstLine);
                    int end = lastLine + 1 < editor.Document.LineCount
                        ? editor.Document.LineStart(lastLine + 1) - 1
                        : editor.Document.Length;
                    length = end - start;
                    selected = editor.Document.GetText(start, length);
                    string prefix = command switch
                    {
                        "H1" => "# ",
                        "H2" => "## ",
                        "H3" => "### ",
                        "H4" => "#### ",
                        "H5" => "##### ",
                        "H6" => "###### ",
                        "Task" => "- [ ] ",
                        "Bullet" => "- ",
                        "Quote" => "> ",
                        _ => "1. "
                    };
                    string[] lines = selected.Split('\n');
                    for (int i = 0; i < lines.Length; i++)
                    {
                        lines[i] = command == "Number" ? $"{i + 1}. {lines[i]}" : prefix + lines[i];
                    }
                    replacement = string.Join("\n", lines);
                    break;
                default:
                    return;
            }

            editor.Select(start, length);
            editor.Insert(replacement);
            if (selectionLength > 0)
            {
                editor.Select(start + selectionOffset, selectionLength);
            }
            editor.Focus();
        }

        private async void MarkdownExportPdf(object sender, RoutedEventArgs e)
        {
            if (!IsMarkdownDocument)
            {
                return;
            }

            var dialog = new System.Windows.Forms.SaveFileDialog
            {
                Title = "Export Markdown to PDF",
                Filter = "PDF document (*.pdf)|*.pdf",
                DefaultExt = ".pdf",
                FileName = Path.GetFileNameWithoutExtension(path ?? "Document.md") + ".pdf"
            };

            if (dialog.ShowDialog() != System.Windows.Forms.DialogResult.OK)
            {
                return;
            }

            WebView2? browser = null;
            System.Windows.Window? printWindow = null;

            try
            {
                browser = new WebView2();
                printWindow = new System.Windows.Window
                {
                    Title = "Exporting Markdown",
                    Width = 480,
                    Height = 300,
                    ShowInTaskbar = false,
                    WindowStartupLocation = WindowStartupLocation.CenterOwner,
                    Owner = Window.GetWindow(this),
                    Content = browser
                };
                printWindow.Show();
                var exporter = new MarkdownExportService();
                string markdown = Editor.Document.ToString();
                bool exported = await exporter.ExportPdfAsync(browser, dialog.FileName, markdown,
                    new MarkdownRenderOptions { BaseUri = GetMarkdownBaseUri() });
                if (!exported)
                {
                    throw new IOException("WebView2 did not complete the PDF export.");
                }
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show(ex.Message, "Markdown PDF export failed", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
            }
            finally
            {
                printWindow?.Close();
                browser?.Dispose();
            }
        }
    }
}
