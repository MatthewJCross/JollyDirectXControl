using System.IO;
using System.Windows;
using Microsoft.Win32;
using DataFormats = System.Windows.DataFormats;
using DragDropEffects = System.Windows.DragDropEffects;
using DragEventArgs = System.Windows.DragEventArgs;
using OpenFileDialog = Microsoft.Win32.OpenFileDialog;

namespace Jolly2DEngine.Controls.JollyCodeWorkspace
{
    public partial class JollyCodeWorkspace
    {
        private static readonly string[] MarkdownImageExtensions =
        {
            ".png", ".jpg", ".jpeg", ".gif", ".webp", ".bmp", ".svg"
        };

        private Uri? GetMarkdownBaseUri()
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return null;
            }

            string? folder = Path.GetDirectoryName(Path.GetFullPath(path));
            return folder == null ? null : new Uri(Path.GetFullPath(folder) + Path.DirectorySeparatorChar);
        }

        private void InitializeMarkdownImageDrop()
        {
            EditorView.AllowDrop = true;
            EditorView.PreviewDragOver += MarkdownImageDragOver;
            EditorView.PreviewDrop += MarkdownImageDrop;
            SecondEditorView.AllowDrop = true;
            SecondEditorView.PreviewDragOver += MarkdownImageDragOver;
            SecondEditorView.PreviewDrop += MarkdownImageDrop;
        }

        private void MarkdownImageDragOver(object sender, DragEventArgs e)
        {
            if (!IsMarkdownDocument || activeTab?.Hex == true ||
                !e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                return;
            }

            string[] files = (string[])e.Data.GetData(DataFormats.FileDrop)!;
            e.Effects = files.Length > 0 && files.All(IsSupportedMarkdownImage)
                ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        }

        private void MarkdownImageDrop(object sender, DragEventArgs e)
        {
            if (!IsMarkdownDocument || activeTab?.Hex == true ||
                !e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                return;
            }

            string[] files = (string[])e.Data.GetData(DataFormats.FileDrop)!;
            if (files.Length == 0 || !files.All(IsSupportedMarkdownImage))
            {
                return;
            }

            e.Handled = true;
            InsertMarkdownImages(files);
        }

        private static bool IsSupportedMarkdownImage(string file)
        {
            return File.Exists(file) && MarkdownImageExtensions.Contains(
                Path.GetExtension(file), StringComparer.OrdinalIgnoreCase);
        }

        private void InsertMarkdownImageFromPicker()
        {
            if (!IsMarkdownDocument)
            {
                return;
            }

            var picker = new OpenFileDialog
            {
                Title = "Insert Markdown image",
                Filter = "Images (*.png;*.jpg;*.jpeg;*.gif;*.webp;*.bmp;*.svg)|*.png;*.jpg;*.jpeg;*.gif;*.webp;*.bmp;*.svg|All files (*.*)|*.*",
                Multiselect = true,
                CheckFileExists = true
            };

            if (picker.ShowDialog() == true)
            {
                InsertMarkdownImages(picker.FileNames);
            }
        }

        private void InsertMarkdownImages(string[] sourceFiles)
        {
            if (!IsMarkdownDocument || string.IsNullOrWhiteSpace(path))
            {
                return;
            }

            try
            {
                string documentFolder = Path.GetDirectoryName(Path.GetFullPath(path))!;
                string imageFolder = Path.Combine(documentFolder, "Images");
                Directory.CreateDirectory(imageFolder);

                var references = new System.Collections.Generic.List<string>();
                foreach (string source in sourceFiles)
                {
                    if (!IsSupportedMarkdownImage(source))
                    {
                        continue;
                    }

                    string originalName = Path.GetFileName(source);
                    string destination = Path.Combine(imageFolder, originalName);
                    if (!Path.GetFullPath(source).Equals(Path.GetFullPath(destination), StringComparison.OrdinalIgnoreCase))
                    {
                        string stem = Path.GetFileNameWithoutExtension(originalName);
                        string extension = Path.GetExtension(originalName);
                        int number = 2;
                        while (File.Exists(destination))
                        {
                            destination = Path.Combine(imageFolder, $"{stem}-{number++}{extension}");
                        }
                        File.Copy(source, destination);
                    }

                    string relativePath = Path.GetRelativePath(documentFolder, destination).Replace('\\', '/');
                    string alt = Path.GetFileNameWithoutExtension(destination).Replace('[', ' ').Replace(']', ' ');
                    // Angle brackets permit paths containing spaces and parentheses.
                    references.Add($"![{alt}](<{relativePath.Replace(">", "%3E")}>)");
                }

                if (references.Count == 0)
                {
                    return;
                }

                Editor.Insert(string.Join(Environment.NewLine, references));
                Editor.Focus();
                if (splitOpen)
                {
                    MarkdownPreview.BaseUri = GetMarkdownBaseUri();
                    MarkdownPreview.MarkdownText = EditorView.Editor.Document.ToString();
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
            {
                System.Windows.MessageBox.Show(exception.Message, "Insert Markdown image",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
