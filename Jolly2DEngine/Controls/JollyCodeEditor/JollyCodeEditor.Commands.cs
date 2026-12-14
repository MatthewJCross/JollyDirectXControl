using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using Brush = System.Windows.Media.Brush;

namespace Jolly2DEngine.Controls.JollyCodeEditor
{
    public sealed partial class JollyCodeEditor
    {
        private int longestColumns = -1;
        private readonly List<(int Start, int Length)> searchMatches = new();
        private static readonly Brush MatchBrush = BrushOf("#665329");
        private static readonly Brush BracketBrush = BrushOf("#426B58");

        public int MaximumHorizontalOffset
        {
            get
            {
                if (longestColumns < 0)
                {
                    longestColumns = 0;
                    for (int line = 0; line < Document.LineCount; line++)
                    {
                        string text = Document.GetLine(line);
                        longestColumns = System.Math.Max(longestColumns, Column(text, text.Length));
                    }
                }
                return System.Math.Max(0, longestColumns - VisibleColumns + 1);
            }
        }

        private void InvalidateSyntax()
        {
            commentStates.Clear();
            commentStates.Add(false);
        }

        public void SetSearchMatches(IEnumerable<(int Start, int Length)> matches)
        {
            searchMatches.Clear();
            searchMatches.AddRange(matches);
            Draw();
        }

        public void RefreshAppearance()
        {
            Draw();
        }

        public bool JumpToMatchingBracket(bool extendSelection = false)
        {
            var (source, target) = FindBrackets();
            if (source < 0 || target < 0)
            {
                return false;
            }
            if (extendSelection)
            {
                int start = System.Math.Min(source, target);
                int end = System.Math.Max(source, target) + 1;
                Select(start, end - start);
            }
            else
            {
                Move(target, false);
            }
            return true;
        }

        private (int, int) FindBrackets()
        {
            int pos = caret;
            const string pairs = "()[]{}";
            if (pos >= Document.Length || !pairs.Contains(Document.GetText(pos, 1), StringComparison.Ordinal))
            {
                pos--;
            }
            if (pos < 0 || pos >= Document.Length)
            {
                return (-1, -1);
            }
            int kind = pairs.IndexOf(Document.GetText(pos, 1), StringComparison.Ordinal);
            if (kind < 0)
            {
                return (-1, -1);
            }
            int direction = kind % 2 == 0 ? 1 : -1;
            int depth = 0;
            for (int i = pos; i >= 0 && i < Document.Length && System.Math.Abs(i - pos) < 20000; i += direction)
            {
                char c = Document.GetText(i, 1)[0];
                if (c == pairs[kind])
                {
                    depth++;
                }
                else if (c == pairs[kind ^ 1] && --depth == 0)
                {
                    return (pos, i);
                }
            }
            return (-1, -1);
        }

        private void DrawHighlights(DrawingContext dc, string raw, int start, double y, (int, int) brackets)
        {
            void Paint(int offset, int length, Brush brush)
            {
                int a = System.Math.Max(start, offset);
                int b = System.Math.Min(start + raw.Length, offset + length);
                if (b <= a)
                {
                    return;
                }
                int left = Column(raw, a - start);
                int right = Column(raw, b - start);
                dc.DrawRectangle(brush, null, new Rect(Gutter + (left - horizontal) * Cell, y, (right - left) * Cell, RowHeight));
            }
            foreach (var match in searchMatches)
            {
                Paint(match.Start, match.Length, MatchBrush);
            }
            Paint(brackets.Item1, 1, BracketBrush);
            Paint(brackets.Item2, 1, BracketBrush);
        }

        private void MoveLine(int direction)
        {
            int line = Document.LineOf(caret);
            int other = line + direction;
            if (other < 0 || other >= Document.LineCount)
            {
                return;
            }
            int firstLine = System.Math.Min(line, other);
            int lastLine = System.Math.Max(line, other);
            int start = Document.LineStart(firstLine);
            int column = caret - Document.LineStart(line);
            string text = Document.GetLine(lastLine) + "\n" + Document.GetLine(firstLine);
            Document.Replace(start, Document.LineEnd(lastLine) - start, text);
            Move(Document.LineStart(other) + column, false);
        }

        public void CommentSelection()
        {
            ChangeComment(false);
        }

        public void UncommentSelection()
        {
            ChangeComment(true);
        }

        private void ToggleComment()
        {
            ChangeComment(null);
        }

        private void ChangeComment(bool? remove)
        {
            string prefix = Language switch
            {
                "Python" => "#",
                "AssemblyARM32" or "AssemblyARM64" => "//",
                "AssemblyMIPS" or "AssemblyRISCV" => "#",
                "SQL" => "--",
                "CSharp" or "C" or "Cpp" or "HLSL" or "JavaScript" or "StructuredText" => "//",
                _ when Language.StartsWith("Assembly", StringComparison.Ordinal) => ";",
                _ => ""
            };
            if (prefix.Length == 0)
            {
                return;
            }
            int low = System.Math.Min(anchor, caret);
            int high = System.Math.Max(anchor, caret);
            int firstLine = Document.LineOf(low);
            int lastLine = Document.LineOf(high);
            if (high > low && high == Document.LineStart(lastLine))
            {
                lastLine--;
            }
            int start = Document.LineStart(firstLine);
            int end = Document.LineEnd(lastLine);
            string original = Document.GetText(start, end - start);
            string[] lines = original.Split('\n');
            bool uncomment = remove ?? Array.TrueForAll(lines, line => string.IsNullOrWhiteSpace(line) || line.TrimStart().StartsWith(prefix, StringComparison.Ordinal));
            for (int i = 0; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i]))
                {
                    continue;
                }
                int indent = lines[i].Length - lines[i].TrimStart().Length;
                bool commented = lines[i].TrimStart().StartsWith(prefix, StringComparison.Ordinal);
                if (uncomment && commented)
                {
                    lines[i] = lines[i].Remove(indent, prefix.Length);
                }
                else if (!uncomment && !commented)
                {
                    lines[i] = lines[i].Insert(indent, prefix);
                }
            }
            string replacement = string.Join("\n", lines);
            if (replacement != original)
            {
                Document.Replace(start, end - start, replacement);
                Select(start, replacement.Length);
            }
        }
    }
}
