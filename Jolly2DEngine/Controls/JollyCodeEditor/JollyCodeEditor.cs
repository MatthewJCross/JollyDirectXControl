using System;
using System.Globalization;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using MouseEventArgs = System.Windows.Input.MouseEventArgs;
using Brush = System.Windows.Media.Brush;
using Point = System.Windows.Point;
using Key = System.Windows.Input.Key;
using Clipboard = System.Windows.Clipboard;

namespace Jolly2DEngine.Controls.JollyCodeEditor
{
    public sealed partial class JollyCodeEditor : FrameworkElement
    {
        private readonly DrawingVisual visual = new();
        private readonly DrawingVisual caretVisual = new();
        private readonly Dictionary<string, GlyphRun> glyphCache = new();
        private double fontSize = 14;
        private double cachedCell;
        private readonly HashSet<int> bookmarks = new();
        public bool ShowWhitespace { get; set; }
        public int HorizontalOffset => horizontal;
        public int VisibleColumns => System.Math.Max(1, (int)((TextWidth - Gutter) / Cell));
        public void ScrollToColumn(int column)
        {
            horizontal = System.Math.Clamp(column, 0, MaximumHorizontalOffset);
            Draw();
            PositionChanged?.Invoke(this, EventArgs.Empty);
        }

        public void Zoom(int delta)
        {
            fontSize = System.Math.Clamp(fontSize + delta, 8, 36);
            Appearance = Appearance with { FontSize = fontSize };
            cachedCell = 0;
            glyphCache.Clear();
            Draw();
            PositionChanged?.Invoke(this, EventArgs.Empty);
        }
        private readonly DispatcherTimer blink = new() { Interval = TimeSpan.FromMilliseconds(500) };
        private int caret;
        private int anchor;
        private int first;
        private int horizontal;
        private bool caretVisible = true;
        private const double Gutter = 62;
        private double RowHeight => fontSize + 6;
        private Typeface face = new("Consolas");
        private Brush Background = BrushOf("#151B25");
        private Brush Foreground = BrushOf("#D8E1EE");
        private Brush Keyword = BrushOf("#83B4FF");
        private Brush Comment = BrushOf("#83B879");
        private Brush Literal = BrushOf("#E3B08A");
        private Brush Muted = BrushOf("#718096");
        private Brush Selection = BrushOf("#365579");
        private Brush Current = BrushOf("#263348");
        [GeneratedRegex("//.*|\"(?:\\\\.|[^\"\\\\])*\"|\\b(?:using|namespace|class|public|private|protected|internal|static|void|int|string|bool|float|double|return|if|else|while|for|foreach|new|var|true|false|null|struct|enum|switch|case|break|const|readonly|async|await|try|catch|include|define|float4|float3|float2|LDA|STA|JMP|JSR|RTS|MOVE|ADD|SUB)\\b|\\b[0-9]+(?:\\.[0-9]+)?\\b", RegexOptions.None, 30)]
        private static partial Regex Tokens();

        [GeneratedRegex("^[ \\t]*")]
        private static partial Regex Indentation();
        public CodeDocument Document { get; private set; } = new();
        public event EventHandler? PositionChanged;
        public int CaretOffset => caret;
        public int CaretLine => Document.LineOf(caret) + 1;
        public int CaretColumn => caret - Document.LineStart(CaretLine - 1) + 1;
        public int FirstVisibleLine => first;
        public int VisibleLines => System.Math.Max(1, (int)(ActualHeight / RowHeight));
        public string Language { get; set; } = "CSharp";
        public bool ShowLineNumbers { get; set; } = true;
        public int TabSize { get; set; } = 4;
        private double Cell => cachedCell > 0 ? cachedCell : cachedCell = Format("M", Foreground).WidthIncludingTrailingWhitespace;

        public JollyCodeEditor()
        {
            Focusable = true;
            InstallContextMenu();
            ClipToBounds = true;
            AddVisualChild(visual);
            AddVisualChild(caretVisual);
            Document.Changed += OnDocumentChanged;
            SizeChanged += (_, _) =>
            {
                Draw();
                PositionChanged?.Invoke(this, EventArgs.Empty);
            };
            blink.Tick += (_, _) =>
            {
                caretVisible = !caretVisible;
                DrawCaret();
            };
            GotKeyboardFocus += (_, _) =>
            {
                caretVisible = true;
                blink.Start();
                Draw();
            };
            LostKeyboardFocus += (_, _) =>
            {
                blink.Stop();
                Draw();
            };
            Unloaded += (_, _) => blink.Stop();
        }

        private void OnDocumentChanged(object? sender, EventArgs e)
        {
            ResetFolds();
            ClearExtraSelections();
            analysisCancellation?.Cancel();
            diagnostics.Clear();
            ToolTip = null;
            minimapLengths = null;
            int keep = System.Math.Clamp(Document.ChangedFromLine + 1, 1, System.Math.Max(1, commentStates.Count));
            if (commentStates.Count > keep)
            {
                commentStates.RemoveRange(keep, commentStates.Count - keep);
            }
            if (commentStates.Count == 0)
            {
                commentStates.Add(false);
            }
            longestColumns = -1;
            caret = System.Math.Min(caret, Document.Length);
            anchor = System.Math.Min(anchor, Document.Length);
            Draw();
            PositionChanged?.Invoke(this, EventArgs.Empty);
        }

        public void AttachDocument(CodeDocument document, int offset = 0)
        {
            ArgumentNullException.ThrowIfNull(document);
            Document.Changed -= OnDocumentChanged;
            Document = document;
            ResetFolds();
            ClearExtraSelections();
            analysisCancellation?.Cancel();
            diagnostics.Clear();
            ToolTip = null;
            minimapLengths = null;
            Document.Changed += OnDocumentChanged;
            commentStates.Clear();
            commentStates.Add(false);
            searchMatches.Clear();
            bookmarks.Clear();
            longestColumns = -1;
            first = 0;
            horizontal = 0;
            Move(offset, false);
        }

        protected override int VisualChildrenCount => 2;
        protected override Visual GetVisualChild(int index) => index == 0 ? visual : index == 1 ? caretVisual : throw new ArgumentOutOfRangeException(nameof(index));
        private static Brush BrushOf(string value)
        {
            var brush = (Brush)new BrushConverter().ConvertFromString(value)!;
            brush.Freeze();
            return brush;
        }

        private FormattedText Format(string text, Brush brush) => new(text, CultureInfo.InvariantCulture, global::System.Windows.FlowDirection.LeftToRight, face, fontSize, brush, VisualTreeHelper.GetDpi(this).PixelsPerDip);
        private int Column(string text, int count)
        {
            int col = 0;
            int tab = System.Math.Max(1, TabSize);
            for (int i = 0; i < count; i++)
            {
                col += text[i] == '\t' ? tab - col % tab : 1;
            }
            return col;
        }

        private string Expand(string text)
        {
            var result = new System.Text.StringBuilder();
            int tab = System.Math.Max(1, TabSize);
            foreach (char c in text)
            {
                if (c == '\t')
                {
                    result.Append(' ', tab - result.Length % tab);
                }
                else
                {
                    result.Append(c);
                }
            }
            return result.ToString();
        }

        private void Draw()
        {
            if (ActualWidth <= 0 || ActualHeight <= 0)
            {
                return;
            }
            first = SourceLine(System.Math.Clamp(DisplayRow(first), 0, System.Math.Max(0, DisplayLineCount - VisibleLines)));
            horizontal = System.Math.Clamp(horizontal, 0, MaximumHorizontalOffset);
            double cell = Cell;
            using DrawingContext dc = visual.RenderOpen();
            dc.DrawRectangle(Background, null, new Rect(0, 0, ActualWidth, ActualHeight));
            int active = Document.LineOf(caret);
            int activeIndent = GuideIndent(active);
            var brackets = FindBrackets();
            int lo = System.Math.Min(caret, anchor);
            int hi = System.Math.Max(caret, anchor);
            for (int row = DisplayRow(first); row < System.Math.Min(DisplayLineCount, DisplayRow(first) + VisibleLines + 1); row++)
            {
                int line = SourceLine(row);
                double y = (row - DisplayRow(first)) * RowHeight;
                DrawFoldMarker(dc, line, y);
                int start = Document.LineStart(line);
                string raw = Document.GetLine(line);
                if (AlternateLineBackgrounds && (line & 1) != 0)
                {
                    dc.DrawRectangle(alternateBackground, null, new Rect(Gutter, y, System.Math.Max(0, TextWidth - Gutter), RowHeight));
                }
                if (HighlightCurrentLine && line == active)
                {
                    dc.DrawRectangle(Current, null, new Rect(Gutter, y, System.Math.Max(0, TextWidth - Gutter), RowHeight));
                }
                DrawComparisonLine(dc, line, y);
                if (bookmarks.Contains(line))
                {
                    dc.DrawEllipse(Keyword, null, new Point(Gutter - 8, y + RowHeight / 2), 3, 3);
                }
                if (ShowLineNumbers)
                {
                    dc.DrawText(Format((line + 1).ToString(), Muted), new Point(5, y));
                }
                dc.PushClip(new RectangleGeometry(new Rect(Gutter, y, System.Math.Max(0, TextWidth - Gutter), RowHeight)));
                if (lo < hi && lo <= start + raw.Length && hi > start)
                {
                    int a = Column(raw, System.Math.Clamp(lo - start, 0, raw.Length));
                    int b = Column(raw, System.Math.Clamp(hi - start, 0, raw.Length));
                    if (hi > start + raw.Length)
                    {
                        b++;
                    }
                    dc.DrawRectangle(Selection, null, new Rect(Gutter + (a - horizontal) * cell, y, (b - a) * cell, RowHeight));
                }
                DrawIndentationGuides(dc, line, raw, y, activeIndent);
                DrawOccurrenceHighlights(dc, raw, start, y);
                DrawHighlights(dc, raw, start, y, brackets);
                DrawExtraSelections(dc, raw, start, y);
                DrawDiagnostics(dc, raw, start, y);
                string expanded = Expand(raw);
                int from = System.Math.Min(horizontal, expanded.Length);
                int count = System.Math.Min(expanded.Length - from, (int)(TextWidth / cell) + 2);
                if (count > 0)
                {
                    DrawCode(dc, expanded, from, count, y, line);

                }
                dc.Pop();
            }
            DrawMinimap(dc);
            DrawCaret();
        }

        public void ScrollToLine(int line)
        {
            first = SourceLine(System.Math.Clamp(DisplayRow(line), 0, System.Math.Max(0, DisplayLineCount - VisibleLines)));
            Draw();
            PositionChanged?.Invoke(this, EventArgs.Empty);
        }

        public void Select(int offset, int length)
        {
            ClearExtraSelections();
            anchor = System.Math.Clamp(offset, 0, Document.Length);
            Move(System.Math.Clamp(offset + length, 0, Document.Length), true);
        }

        private void Move(int offset, bool extend)
        {
            ClearExtraSelections();
            caret = System.Math.Clamp(offset, 0, Document.Length);
            if (!extend)
            {
                anchor = caret;
            }
            int line = Document.LineOf(caret);
            if (SourceLine(DisplayRow(line)) != line)
            {
                ResetFolds();
            }
            if (line < first)
            {
                first = line;
            }
            if (DisplayRow(line) >= DisplayRow(first) + VisibleLines)
            {
                first = SourceLine(DisplayRow(line) - VisibleLines + 1);
            }
            int col = Column(Document.GetLine(line), caret - Document.LineStart(line));
            int width = System.Math.Max(1, (int)((TextWidth - Gutter) / Cell));
            if (col < horizontal)
            {
                horizontal = col;
            }
            if (col >= horizontal + width)
            {
                horizontal = col - width + 1;
            }
            caretVisible = true;
            Draw();
            PositionChanged?.Invoke(this, EventArgs.Empty);
        }

        public void Insert(string text)
        {
            if (InsertMultiple(text))
            {
                return;
            }
            int start = System.Math.Min(caret, anchor);
            Document.Replace(start, System.Math.Abs(caret - anchor), text);
            Move(start + CodeDocument.Normalize(text).Length, false);
        }

        protected override void OnTextInput(TextCompositionEventArgs e)
        {
            base.OnTextInput(e);
            if (!string.IsNullOrEmpty(e.Text) && !char.IsControl(e.Text[0]))
            {
                if (e.Text == "}" && TrySmartClosingBrace())
                {
                    e.Handled = true;
                    return;
                }
                if (extraSelections.Count == 0 && e.Text.Length == 1 && "([{\"".Contains(e.Text[0]) && Language != "PlainText")
                {
                    char closing = e.Text[0] switch { '(' => ')', '[' => ']', '{' => '}', _ => '"' };
                    int start = System.Math.Min(caret, anchor);
                    string selected = Document.GetText(start, System.Math.Abs(caret - anchor));
                    Insert(e.Text + selected + closing);
                    Move(start + 1 + selected.Length, false);
                }
                else
                {
                    Insert(e.Text);
                }
                e.Handled = true;
            }
        }

        protected override void OnPreviewKeyDown(KeyEventArgs e)
        {
            base.OnPreviewKeyDown(e);
            if (e.Handled) return;
            if (e.Key == Key.Insert && e.KeyboardDevice.Modifiers == ModifierKeys.Shift)
            {
                PasteClipboard();
                e.Handled = true;
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            bool shift = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
            bool ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
            if (Keyboard.Modifiers.HasFlag(ModifierKeys.Alt) && e.Key is Key.Up or Key.Down)
            {
                EditLines(e.Key == Key.Up ? "Up" : "Down");
                e.Handled = true;
                return;
            }
            int line = Document.LineOf(caret);
            int start = Document.LineStart(line);
            int end = Document.LineEnd(line);
            if (ctrl)
            {
                switch (e.Key)
                {
                    case Key.Left:
                        MoveWord(-1, shift);
                        break;
                    case Key.Right:
                        MoveWord(1, shift);
                        break;
                    case Key.Oem6:
                        JumpToMatchingBracket(shift);
                        break;
                    case Key.Space:
                        ShowCompletion();
                        break;
                    case Key.K:
                        CommentSelection();
                        break;
                    case Key.U:
                        UncommentSelection();
                        break;
                    case Key.OemQuestion:
                        ToggleComment();
                        break;
                    case Key.D:
                        if (shift) EditLines("Duplicate");
                        else SelectNextOccurrence();
                        break;
                    case Key.L when shift:
                        EditLines("Delete");
                        break;
                    case Key.OemPlus:
                        Zoom(1);
                        break;
                    case Key.OemMinus:
                        Zoom(-1);
                        break;
                    case Key.M:
                        ShowMinimap = !ShowMinimap;
                        break;
                    case Key.F2:
                        if (!bookmarks.Add(line))
                        {
                            bookmarks.Remove(line);
                        }
                        Draw();
                        break;
                    case Key.A:
                        Select(0, Document.Length);
                        break;
                    case Key.C:
                    case Key.Insert:
                        CopySelection();
                        break;
                    case Key.X:
                        CutSelection();
                        break;
                    case Key.V:
                        PasteClipboard();
                        break;
                    case Key.Z:
                        UndoEdit();
                        break;
                    case Key.Y:
                        RedoEdit();
                        break;
                    case Key.Home:
                        Move(0, shift);
                        break;
                    case Key.End:
                        Move(Document.Length, shift);
                        break;
                    default:
                        return;
                }
            }
            else
            {
                switch (e.Key)
                {
                    case Key.Left:
                        Move(!shift && caret != anchor ? System.Math.Min(caret, anchor) : caret - 1, shift);
                        break;
                    case Key.Right:
                        Move(!shift && caret != anchor ? System.Math.Max(caret, anchor) : caret + 1, shift);
                        break;
                    case Key.Home:
                        Move(start, shift);
                        break;
                    case Key.End:
                        Move(end, shift);
                        break;
                    case Key.Up:
                    case Key.Down:
                    case Key.PageUp:
                    case Key.PageDown:
                        int delta = e.Key == Key.Up ? -1 : e.Key == Key.Down ? 1 : e.Key == Key.PageUp ? -VisibleLines : VisibleLines;
                        int target = System.Math.Clamp(line + delta, 0, Document.LineCount - 1);
                        Move(System.Math.Min(Document.LineStart(target) + caret - start, Document.LineEnd(target)), shift);
                        break;
                    case Key.Back:
                        if (InsertMultiple("", -1)) { break; }
                        if (caret == anchor && caret > 0)
                        {
                            anchor--;
                        }
                        Insert("");
                        break;
                    case Key.Delete:
                        if (shift)
                        {
                            CutSelection();
                            break;
                        }
                        if (InsertMultiple("", 1))
                        {
                            break;
                        }
                        if (caret == anchor && caret < Document.Length)
                        {
                            anchor++;
                        }
                        Insert("");
                        break;
                    case Key.Tab:
                        if (shift || (HasSelection && extraSelections.Count == 0))
                        {
                            IndentSelection(shift);
                        }
                        else
                        {
                            Insert(new string(' ', System.Math.Max(1, TabSize)));
                        }
                        break;
                    case Key.Enter:
                        InsertSmartNewLine();
                        break;
                    case Key.Insert:
                        if (!shift)
                        {
                            return;
                        }
                        PasteClipboard();
                        break;
                    default:
                        return;
                }
            }
            e.Handled = true;
        }

        private int Hit(Point p)
        {
            int line = SourceLine(DisplayRow(first) + (int)System.Math.Floor(p.Y / RowHeight));
            string text = Document.GetLine(line);
            int target = System.Math.Max(0, horizontal + (int)System.Math.Round((p.X - Gutter) / Cell));
            int col = 0;
            int i = 0;
            int tab = System.Math.Max(1, TabSize);
            while (i < text.Length && col < target)
            {
                col += text[i] == '\t' ? tab - col % tab : 1;
                i++;
            }
            return Document.LineStart(line) + i;
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            Focus();
            if (e.GetPosition(this).X >= Gutter - 18 && e.GetPosition(this).X < Gutter)
            {
                ToggleFold(SourceLine(DisplayRow(first) + (int)(e.GetPosition(this).Y / RowHeight)));
                e.Handled = true;
                return;
            }
            if (TryMinimapScroll(e.GetPosition(this)))
            {
                minimapDragging = true;
                CaptureMouse();
                e.Handled = true;
                return;
            }
            if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
            {
                int offset = Hit(e.GetPosition(this));
                extraSelections.Add((offset, offset));
                Draw();
                e.Handled = true;
                return;
            }
            ClearExtraSelections();
            if (Keyboard.Modifiers.HasFlag(ModifierKeys.Alt))
            {
                rectangleOrigin = Hit(e.GetPosition(this));
                CaptureMouse();
                SetRectangle(rectangleOrigin, rectangleOrigin);
                e.Handled = true;
                return;
            }
            CaptureMouse();
            Move(Hit(e.GetPosition(this)), Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
            e.Handled = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            UpdateDiagnosticTooltip(e.GetPosition(this));
            if (IsMouseCaptured && e.LeftButton == MouseButtonState.Pressed)
            {
                if (minimapDragging)
                {
                    ScrollMinimap(e.GetPosition(this).Y);
                }
                else if (rectangleOrigin >= 0)
                {
                    SetRectangle(rectangleOrigin, Hit(e.GetPosition(this)));
                }
                else
                {
                    Move(Hit(e.GetPosition(this)), true);
                }
            }
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            minimapDragging = false;
            ReleaseMouseCapture();
        }

        protected override void OnMouseWheel(MouseWheelEventArgs e)
        {
            if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
            {
                Zoom(e.Delta > 0 ? 1 : -1);
            }
            else if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
            {
                ScrollToColumn(horizontal - e.Delta / 120 * 3);
            }
            else
            {
                ScrollToDisplayLine(DisplayRow(first) - e.Delta / 120 * 3);
            }
            e.Handled = true;
        }
    }
}
