using MenuItem = System.Windows.Controls.MenuItem;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Jolly2DEngine.Controls.JollyCodeWorkspace
{
    public partial class JollyCodeWorkspace
    {
        private void JumpToBracket(object sender, RoutedEventArgs e)
        {
            if (activeTab?.Hex == true)
            {
                return;
            }
            Editor.Focus();
            if (!Editor.JumpToMatchingBracket())
            {
                Status.Text = "No matching bracket found.";
            }
        }

        private void CompleteCode(object sender, RoutedEventArgs e)
        {
            if (activeTab?.Hex == true) return;
            Editor.Focus();
            Editor.ShowCompletion();
        }

        private void PopulateLanguages(object sender, RoutedEventArgs e)
        {
            if (sender is not MenuItem menu || !ReferenceEquals(e.Source, menu))
            {
                return;
            }
            menu.Items.Clear();
            foreach (string language in Editor.AvailableLanguages)
            {
                MenuItem item = new() { Header = language, IsCheckable = true, IsChecked = Editor.Language == language };
                item.Click += (_, _) =>
                {
                    EditorView.Editor.Language = language;
                    SecondEditorView.Editor.Language = language;
                    EditorView.Editor.RefreshAppearance();
                    SecondEditorView.Editor.RefreshAppearance();
                };
                menu.Items.Add(item);
            }
        }

        private void GoToDeclaration(object sender, RoutedEventArgs e)
        {
            if (activeTab?.Hex == true) return;
            string text = Editor.Document.ToString();
            var word = Regex.Matches(text, @"[A-Za-z_][A-Za-z_0-9]*").Cast<Match>().FirstOrDefault(m => m.Index <= Editor.CaretOffset && m.Index + m.Length >= Editor.CaretOffset);
            if (word == null)
            {
                return;
            }
            var labels = Regex.Matches(text, @"(?m)^\s*(" + Regex.Escape(word.Value) + @")\s*:");
            if (labels.Count == 1)
            {
                Group label = labels[0].Groups[1];
                Editor.Select(label.Index, label.Length);
                Editor.Focus();
            }
            else
            {
                Status.Text = "No unique label in this file.";
            }
        }

        protected override void OnPreviewKeyDown(KeyEventArgs e)
        {
            base.OnPreviewKeyDown(e);
            if (!e.Handled && e.Key == Key.Insert && e.KeyboardDevice.Modifiers == ModifierKeys.Shift && (Editor.IsKeyboardFocusWithin || HexEditor.IsKeyboardFocusWithin))
            {
                e.Handled = true;
                PasteEditor(this, e);
                return;
            }
            if (!e.Handled && e.KeyboardDevice.Modifiers == ModifierKeys.Control && e.Key is Key.F or Key.H or Key.G)
            {
                if (e.Key == Key.F) ShowFind(this, e);
                else if (e.Key == Key.H) ShowReplace(this, e);
                else ShowLine(this, e);
                e.Handled = true;
                return;
            }
            if (e.Key == Key.F12 && Editor.IsKeyboardFocusWithin)
            {
                GoToDeclaration(this, e);
                e.Handled = true;
            }
        }
    }
}
