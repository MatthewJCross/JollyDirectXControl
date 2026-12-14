using System.Windows.Media;
using Point = System.Windows.Point;

namespace Jolly2DEngine.Controls.JollyCodeEditor
{
    public sealed partial class JollyCodeEditor
    {
        private readonly SortedDictionary<int, int> folded = new();
        private int[]? visibleMap;
        public int DisplayLineCount => visibleMap?.Length ?? Document.LineCount;
        public int FirstDisplayLine => DisplayRow(first);

        private int DisplayRow(int line)
        {
            if (visibleMap == null)
            {
                return line;
            }
            int index = Array.BinarySearch(visibleMap, line);
            return index >= 0 ? index : System.Math.Max(0, ~index - 1);
        }

        private int SourceLine(int row)
        {
            row = System.Math.Clamp(row, 0, DisplayLineCount - 1);
            return visibleMap == null ? row : visibleMap[row];
        }

        private void ResetFolds()
        {
            folded.Clear();
            visibleMap = null;
        }

        public void ScrollToDisplayLine(int row) => ScrollToLine(SourceLine(row));

        public void ToggleFold(int line)
        {
            if (!folded.Remove(line))
            {
                string raw = Document.GetLine(line);
                string trimmed = raw.TrimStart();
                int end = -1;
                if (trimmed.StartsWith("#region", StringComparison.Ordinal))
                {
                    int depth = 1;
                    for (int i = line + 1; i < Document.LineCount; i++)
                    {
                        string text = Document.GetLine(i).TrimStart();
                        if (text.StartsWith("#region", StringComparison.Ordinal)) depth++;
                        if (text.StartsWith("#endregion", StringComparison.Ordinal) && --depth == 0) { end = i; break; }
                    }
                }
                else if (raw.Contains('{'))
                {
                    int depth = 0;
                    for (int i = line; i < Document.LineCount; i++)
                    {
                        string text = Document.GetLine(i);
                        foreach (char c in text)
                        {
                            if (c == '{') depth++;
                            if (c == '}') depth--;
                        }
                        if (depth <= 0) { end = i; break; }
                    }
                }
                if (end <= line)
                {
                    return;
                }
                folded[line] = end;
                if (Document.LineOf(caret) > line && Document.LineOf(caret) <= end)
                {
                    caret = anchor = Document.LineStart(line);
                }
            }
            List<int> rows = new();
            for (int i = 0; i < Document.LineCount; i++)
            {
                rows.Add(i);
                if (folded.TryGetValue(i, out int end)) i = end;
            }
            visibleMap = folded.Count == 0 ? null : rows.ToArray();
            Draw();
            PositionChanged?.Invoke(this, EventArgs.Empty);
        }

        private void DrawFoldMarker(DrawingContext dc, int line, double y)
        {
            if (folded.ContainsKey(line))
            {
                dc.DrawText(Format("+", Keyword), new Point(Gutter - 16, y));
            }
            else if (Document.GetLine(line).Contains('{') || Document.GetLine(line).TrimStart().StartsWith("#region", StringComparison.Ordinal))
            {
                dc.DrawText(Format("−", Muted), new Point(Gutter - 16, y));
            }
        }
    }
}
