using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using Point = System.Windows.Point;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using Key = System.Windows.Input.Key;
using Clipboard = System.Windows.Clipboard;

namespace Jolly2DEngine.Controls.JollyHexEditor
{
    public sealed class JollyHexEditor : FrameworkElement
    {
        private int first, caret, anchor, nibble;
        private bool ascii;
        private int columns = 16;
        private const double Row = 22, Left = 100, Cell = 26, AsciiCell = 10;
        public BinaryDocument Document { get; private set; } = new(Array.Empty<byte>());
        public event EventHandler? PositionChanged;
        public bool InsertMode { get; set; }
        public int Offset => caret;
        public int SelectionStart => System.Math.Min(caret, anchor);
        public int SelectionLength => System.Math.Abs(caret - anchor);
        public int VisibleRows => System.Math.Max(1, (int)(ActualHeight / Row) - 1);
        public int MaximumRow => System.Math.Max(0, Document.Length / columns + 1 - VisibleRows);
        public int FirstRow => first;
        public int BytesPerRow
        {
            get => columns;
            set { if (value is not (8 or 16 or 32)) throw new ArgumentOutOfRangeException(nameof(value)); columns = value; Move(caret, false); }
        }

        public JollyHexEditor()
        {
            Focusable = true;
            ClipToBounds = true;
            SizeChanged += (_, _) => Refresh();
            Document.Changed += Changed;
        }

        public void Attach(BinaryDocument document)
        {
            Document.Changed -= Changed;
            Document = document;
            Document.Changed += Changed;
            first = caret = anchor = nibble = 0;
            Refresh();
        }

        private void Changed(object? sender, EventArgs e) => Refresh();

        private void Refresh()
        {
            caret = System.Math.Clamp(caret, 0, Document.Length);
            anchor = System.Math.Clamp(anchor, 0, Document.Length);
            first = System.Math.Clamp(first, 0, MaximumRow);
            InvalidateVisual();
            PositionChanged?.Invoke(this, EventArgs.Empty);
        }

        public void ScrollToRow(int row)
        {
            first = System.Math.Clamp(row, 0, MaximumRow);
            Refresh();
        }

        public void Move(int offset, bool extend = false)
        {
            caret = System.Math.Clamp(offset, 0, Document.Length);
            if (!extend) anchor = caret;
            nibble = 0;
            int row = caret / columns;
            if (row < first) first = row;
            if (row >= first + VisibleRows) first = row - VisibleRows + 1;
            Refresh();
        }

        private void Text(DrawingContext dc, string text, double x, double y, Brush brush)
        {
            dc.DrawText(new FormattedText(text, CultureInfo.InvariantCulture, global::System.Windows.FlowDirection.LeftToRight, new Typeface("Consolas"), 14, brush, VisualTreeHelper.GetDpi(this).PixelsPerDip), new Point(x, y));
        }

        protected override void OnRender(DrawingContext dc)
        {
            dc.DrawRectangle(new SolidColorBrush(System.Windows.Media.Color.FromRgb(21, 27, 37)), null, new Rect(0, 0, ActualWidth, ActualHeight));
            double asciiX = Left + columns * Cell + 12;
            Text(dc, "Offset", 8, 0, Brushes.LightSkyBlue);
            Text(dc, "ASCII", asciiX, 0, Brushes.LightSkyBlue);
            for (int c = 0; c < columns; c++) Text(dc, c.ToString("X2"), Left + c * Cell, 0, Brushes.LightSkyBlue);
            for (int r = 0; r < VisibleRows + 1; r++)
            {
                long start = (long)(first + r) * columns;
                if (start > Document.Length) break;
                double y = (r + 1) * Row;
                Text(dc, start.ToString("X8"), 8, y, Brushes.LightSlateGray);
                for (int c = 0; c < columns && start + c <= Document.Length; c++)
                {
                    int i = (int)(start + c);
                    double x = Left + c * Cell;
                    double ax = asciiX + c * AsciiCell;
                    if (i >= SelectionStart && i < SelectionStart + SelectionLength || i == caret)
                    {
                        dc.DrawRectangle(Brushes.DarkSlateBlue, null, new Rect(x, y, Cell, Row));
                        dc.DrawRectangle(Brushes.DarkSlateBlue, null, new Rect(ax, y, AsciiCell, Row));
                    }
                    if (i == Document.Length) break;
                    byte b = Document[i];
                    Text(dc, b.ToString("X2"), x, y, Brushes.WhiteSmoke);
                    Text(dc, b >= 32 && b < 127 ? ((char)b).ToString() : ".", ax, y, Brushes.LightGreen);
                }
            }
        }

        private int Hit(Point p)
        {
            double ax = Left + columns * Cell + 12;
            ascii = p.X >= ax;
            int col = System.Math.Clamp((int)((p.X - (ascii ? ax : Left)) / (ascii ? AsciiCell : Cell)), 0, columns - 1);
            return (int)System.Math.Clamp(((long)first + System.Math.Max(0, (int)(p.Y / Row) - 1)) * columns + col, 0, Document.Length);
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            Focus();
            Move(Hit(e.GetPosition(this)), Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
            CaptureMouse();
            e.Handled = true;
        }

        protected override void OnMouseMove(System.Windows.Input.MouseEventArgs e)
        {
            if (IsMouseCaptured && e.LeftButton == MouseButtonState.Pressed) Move(Hit(e.GetPosition(this)), true);
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) => ReleaseMouseCapture();

        protected override void OnMouseWheel(MouseWheelEventArgs e)
        {
            ScrollToRow(first - e.Delta / 120 * 3);
            e.Handled = true;
        }

        public void WriteBytes(byte[] data)
        {
            int start = SelectionStart;
            int count = SelectionLength > 0 ? SelectionLength : InsertMode ? 0 : System.Math.Min(data.Length, Document.Length - start);
            Document.Replace(start, count, data);
            Move(start + data.Length);
        }

        public void Copy()
        {
            int count = SelectionLength > 0 ? SelectionLength : System.Math.Min(1, Document.Length - caret);
            if (count > 0) Clipboard.SetText(string.Join(" ", Document.Read(SelectionStart, count).Select(b => b.ToString("X2"))));
        }

        public void DeleteSelection()
        {
            int start = SelectionStart;
            int count = SelectionLength > 0 ? SelectionLength : System.Math.Min(1, Document.Length - start);
            if (count > 0) Document.Replace(start, count, Array.Empty<byte>());
            Move(start);
        }

        public void Paste() => WriteBytes(Convert.FromHexString(string.Concat(Clipboard.GetText().Where(c => !char.IsWhiteSpace(c)))));

        protected override void OnTextInput(System.Windows.Input.TextCompositionEventArgs e)
        {
            if (e.Text.Length != 1) return;
            char ch = e.Text[0];
            if (ascii && ch >= 32 && ch < 127) WriteBytes(new[] { (byte)ch });
            else if (!ascii && int.TryParse(e.Text, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int digit))
            {
                if (nibble == 0)
                {
                    int start = SelectionStart;
                    int count = SelectionLength > 0 ? SelectionLength : InsertMode || start == Document.Length ? 0 : 1;
                    byte low = count == 1 && !InsertMode ? (byte)(Document[start] & 15) : (byte)0;
                    Document.Replace(start, count, new[] { (byte)((digit << 4) | low) });
                    Move(start);
                    nibble = 1;
                }
                else
                {
                    Document.Replace(caret, 1, new[] { (byte)((Document[caret] & 240) | digit) });
                    Move(caret + 1);
                }
            }
            e.Handled = true;
        }

        protected override void OnPreviewKeyDown(KeyEventArgs e)
        {
            base.OnPreviewKeyDown(e);
            if (e.Handled || e.Key != Key.Insert || e.KeyboardDevice.Modifiers != ModifierKeys.Shift) return;
            e.Handled = true;
            try
            {
                Paste();
            }
            catch (Exception ex) when (ex is FormatException or System.Runtime.InteropServices.ExternalException)
            {
                System.Windows.MessageBox.Show(ex.Message);
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            bool shift = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
            try
            {
                if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
                {
                    switch (e.Key)
                    {
                        case Key.A: Move(0); Move(Document.Length, true); break;
                        case Key.C: Copy(); break;
                        case Key.X: Copy(); DeleteSelection(); break;
                        case Key.V: Paste(); break;
                        case Key.Z: Document.Undo(); break;
                        case Key.Y: Document.Redo(); break;
                        default: return;
                    }
                }
                else
                {
                    switch (e.Key)
                    {
                        case Key.Left: Move(caret - 1, shift); break;
                        case Key.Right: Move(caret + 1, shift); break;
                        case Key.Up: Move(caret - columns, shift); break;
                        case Key.Down: Move(caret + columns, shift); break;
                        case Key.PageUp: Move(caret - columns * VisibleRows, shift); break;
                        case Key.PageDown: Move(caret + columns * VisibleRows, shift); break;
                        case Key.Delete: DeleteSelection(); break;
                        case Key.Insert: InsertMode = !InsertMode; Refresh(); break;
                        default: return;
                    }
                }
            }
            catch (Exception ex) when (ex is FormatException or System.Runtime.InteropServices.ExternalException)
            {
                System.Windows.MessageBox.Show(ex.Message);
            }
            e.Handled = true;
        }
    }
}
