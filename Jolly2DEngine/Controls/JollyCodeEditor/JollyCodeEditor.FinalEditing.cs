using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace Jolly2DEngine.Controls.JollyCodeEditor
{
    public sealed partial class JollyCodeEditor
    {
        private readonly Dictionary<int, bool> comparisonLines = new();
        private static readonly System.Windows.Media.Brush AddedLine = BrushOf("#294B39");
        private static readonly System.Windows.Media.Brush RemovedLine = BrushOf("#56323A");

        public void SetComparisonLines(IEnumerable<int> lines, bool added)
        {
            comparisonLines.Clear();
            foreach (int line in lines) comparisonLines[line] = added;
            Draw();
        }

        private void DrawComparisonLine(DrawingContext dc, int line, double y)
        {
            if (comparisonLines.TryGetValue(line, out bool added))
            {
                dc.DrawRectangle(added ? AddedLine : RemovedLine, null, new Rect(Gutter, y, System.Math.Max(0, TextWidth - Gutter), RowHeight));
            }
        }

        private void DrawOccurrenceHighlights(DrawingContext dc, string raw, int start, double y)
        {
            int length = System.Math.Abs(caret - anchor);
            if (length == 0 || length > 256) return;
            string needle = Document.GetText(System.Math.Min(caret, anchor), length);
            if (string.IsNullOrWhiteSpace(needle) || needle.Contains('\n')) return;
            for (int i = raw.IndexOf(needle, StringComparison.Ordinal); i >= 0; i = raw.IndexOf(needle, i + length, StringComparison.Ordinal))
            {
                if (start + i == System.Math.Min(caret, anchor)) continue;
                int a = Column(raw, i);
                int b = Column(raw, i + length);
                dc.DrawRectangle(MatchBrush, null, new Rect(Gutter + (a - horizontal) * Cell, y, (b - a) * Cell, RowHeight));
            }
        }

        public void SelectNextOccurrence()
        {
            int low = System.Math.Min(caret, anchor);
            int high = System.Math.Max(caret, anchor);
            string text = Document.ToString();
            if (low == high)
            {
                while (low > 0 && (char.IsLetterOrDigit(text[low - 1]) || text[low - 1] == '_')) low--;
                while (high < text.Length && (char.IsLetterOrDigit(text[high]) || text[high] == '_')) high++;
                if (high > low) Select(low, high - low);
                return;
            }
            string needle = text[low..high];
            int next = text.IndexOf(needle, high, StringComparison.Ordinal);
            if (next < 0) next = text.IndexOf(needle, StringComparison.Ordinal);
            if (next >= 0 && next != low) Select(next, needle.Length);
        }

        public void EditLines(string operation)
        {
            int low = System.Math.Min(caret, anchor);
            int high = System.Math.Max(caret, anchor);
            int a = Document.LineOf(low);
            int b = Document.LineOf(high);
            if (high > low && high == Document.LineStart(b)) b--;
            int start = Document.LineStart(a);
            int end = Document.LineEnd(b);
            string original = Document.GetText(start, end - start);
            string[] lines = original.Split('\n');
            string result = original;
            switch (operation)
            {
                case "Upper": case "Lower":
                    if (low == high) return;
                    start = low;
                    end = high;
                    result = Document.GetText(low, high - low);
                    result = operation == "Upper" ? result.ToUpperInvariant() : result.ToLowerInvariant();
                    break;
                case "Sort": result = string.Join("\n", lines.OrderBy(x => x, StringComparer.Ordinal)); break;
                case "Unique": result = string.Join("\n", lines.Distinct(StringComparer.Ordinal)); break;
                case "Trim": result = string.Join("\n", lines.Select(x => x.TrimEnd(' ', '\t'))); break;
                case "Duplicate": result = original + "\n" + original; break;
                case "Delete":
                    if (end < Document.Length) end++;
                    else if (start > 0) start--;
                    result = "";
                    break;
                case "Up":
                    if (a == 0) return;
                    start = Document.LineStart(a - 1);
                    result = original + "\n" + Document.GetLine(a - 1);
                    break;
                case "Down":
                    if (b + 1 >= Document.LineCount) return;
                    end = Document.LineEnd(b + 1);
                    result = Document.GetLine(b + 1) + "\n" + original;
                    break;
                case "Indent":
                    if (!UsesBraceIndentation) return;
                    int depth = 0;
                    for (int row = 0; row <= b; row++)
                    {
                        string raw = Document.GetLine(row);
                        string trimmed = raw.Trim();
                        int indent = System.Math.Max(0, depth - (trimmed.StartsWith('}') ? 1 : 0));
                        if (row >= a) lines[row - a] = trimmed.Length == 0 ? "" : new string(' ', indent * System.Math.Max(1, TabSize)) + trimmed;
                        for (int i = 0; i < raw.Length; i++)
                        {
                            if (raw[i] is not ('{' or '}') || !IsCodeBrace(raw, row, i)) continue;
                            depth = System.Math.Max(0, depth + (raw[i] == '{' ? 1 : -1));
                        }
                    }
                    result = string.Join("\n", lines);
                    break;
                default: return;
            }
            Document.Replace(start, end - start, result);
            Select(start, result.Length);
        }
    }
}
