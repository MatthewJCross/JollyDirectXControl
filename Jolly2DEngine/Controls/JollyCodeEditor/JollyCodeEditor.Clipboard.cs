using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using Clipboard = System.Windows.Clipboard;
using MenuItem = System.Windows.Controls.MenuItem;
using ContextMenu = System.Windows.Controls.ContextMenu;

namespace Jolly2DEngine.Controls.JollyCodeEditor
{
    public sealed partial class JollyCodeEditor
    {
        public int SelectionStart => System.Math.Min(caret, anchor);
        public int SelectionLength => System.Math.Abs(caret - anchor);
        public bool HasSelection => caret != anchor || extraSelections.Exists(x => x.Start != x.End);
        public event EventHandler? ClipboardFailed;

        public void CopySelection() => CopyOrCut(false);

        public void CutSelection() => CopyOrCut(true);

        private void CopyOrCut(bool cut)
        {
            if (!HasSelection)
            {
                return;
            }
            try
            {
                string text = extraSelections.Count > 0 ? string.Join("\n", System.Linq.Enumerable.Select(EditRanges(), x => Document.GetText(x.Start, x.End - x.Start))) : Document.GetText(System.Math.Min(caret, anchor), System.Math.Abs(caret - anchor));
                Clipboard.SetText(text.Replace("\n", "\r\n"));
                if (cut)
                {
                    Insert("");
                }
            }
            catch (ExternalException)
            {
                ClipboardFailed?.Invoke(this, EventArgs.Empty);
            }
        }

        public void PasteClipboard()
        {
            try
            {
                if (Clipboard.ContainsText())
                {
                    string text = Clipboard.GetText();
                    if (!InsertMultiple(text, distribute: rectangleOrigin >= 0))
                    {
                        Insert(text);
                    }
                }
            }
            catch (ExternalException)
            {
                ClipboardFailed?.Invoke(this, EventArgs.Empty);
            }
        }

        public void UndoEdit()
        {
            ClearExtraSelections();
            int offset = Document.Undo();
            if (offset >= 0)
            {
                Move(offset, false);
            }
        }

        public void RedoEdit()
        {
            ClearExtraSelections();
            int offset = Document.Redo();
            if (offset >= 0)
            {
                Move(offset, false);
            }
        }

        private void InstallContextMenu()
        {
            ContextMenu menu = new();
            void Add(string title, string shortcut, Action action)
            {
                MenuItem item = new() { Header = title, InputGestureText = shortcut };
                item.Click += (_, _) => { action(); Focus(); };
                menu.Items.Add(item);
            }
            Add("Undo", "Ctrl+Z", UndoEdit);
            Add("Redo", "Ctrl+Y", RedoEdit);
            Add("Cut", "Ctrl+X", CutSelection);
            Add("Copy", "Ctrl+C", CopySelection);
            Add("Paste", "Ctrl+V", PasteClipboard);
            Add("Select all", "Ctrl+A", () => Select(0, Document.Length));
            ContextMenu = menu;
        }
    }
}
