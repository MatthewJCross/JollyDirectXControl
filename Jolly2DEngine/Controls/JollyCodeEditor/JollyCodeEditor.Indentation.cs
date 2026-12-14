using System;

namespace Jolly2DEngine.Controls.JollyCodeEditor
{
    public sealed partial class JollyCodeEditor
    {
        public bool SmartIndentation { get; set; } = true;

        private bool UsesBraceIndentation => Language is "CSharp" or "C" or "Cpp" or "HLSL" or "JavaScript" or "CSS" or "JSON";

        private bool IsCodeBrace(string text, int line, int index)
        {
            foreach (var span in SyntaxSpans(text, line))
            {
                if (index >= span.Start && index < span.End && (span.Color == Comment || span.Color == Literal))
                {
                    return false;
                }
            }
            return true;
        }

        private void InsertSmartNewLine()
        {
            int offset = System.Math.Min(caret, anchor);
            int line = Document.LineOf(offset);
            int start = Document.LineStart(line);
            string raw = Document.GetLine(line);
            string prefix = raw[..(offset - start)];
            string indent = Indentation().Match(prefix).Value;
            string trimmed = prefix.TrimEnd();
            bool opens = SmartIndentation && UsesBraceIndentation && trimmed.EndsWith('{') && IsCodeBrace(raw, line, trimmed.Length - 1);
            string unit = indent.Contains('\t') ? "\t" : new string(' ', System.Math.Max(1, TabSize));
            string inner = opens ? indent + unit : indent;
            if (opens && caret == anchor && extraSelections.Count == 0)
            {
                string suffix = raw[(offset - start)..];
                string rest = suffix.TrimStart(' ', '\t');
                if (rest.StartsWith('}') && IsCodeBrace(raw, line, raw.Length - rest.Length))
                {
                    Document.Replace(offset, suffix.Length - rest.Length, "\n" + inner + "\n" + indent);
                    Move(offset + 1 + inner.Length, false);
                    return;
                }
            }
            Insert("\n" + inner);
        }

        private bool TrySmartClosingBrace()
        {
            if (!SmartIndentation || !UsesBraceIndentation || caret != anchor || extraSelections.Count != 0)
            {
                return false;
            }
            int line = Document.LineOf(caret);
            int start = Document.LineStart(line);
            string raw = Document.GetLine(line);
            int column = caret - start;
            string prefix = raw[..column];
            if (!IsCodeBrace(raw.Insert(column, "}"), line, column))
            {
                return false;
            }
            bool existing = column < raw.Length && raw[column] == '}';
            if (prefix.Trim(' ', '\t').Length != 0)
            {
                if (existing)
                {
                    Move(caret + 1, false);
                    return true;
                }
                return false;
            }
            int depth = 0;
            for (int row = line - 1; row >= 0; row--)
            {
                string text = Document.GetLine(row);
                var spans = SyntaxSpans(text, row);
                int spanIndex = spans.Count - 1;
                for (int i = text.Length - 1; i >= 0; i--)
                {
                    if (text[i] is not ('{' or '}'))
                    {
                        continue;
                    }
                    while (spanIndex >= 0 && spans[spanIndex].Start > i)
                    {
                        spanIndex--;
                    }
                    if (spanIndex >= 0 && i < spans[spanIndex].End && (spans[spanIndex].Color == Comment || spans[spanIndex].Color == Literal))
                    {
                        continue;
                    }
                    if (text[i] == '}')
                    {
                        depth++;
                    }
                    else if (depth == 0)
                    {
                        string indent = Indentation().Match(text).Value;
                        Document.Replace(start, column + (existing ? 1 : 0), indent + "}");
                        Move(start + indent.Length + 1, false);
                        return true;
                    }
                    else
                    {
                        depth--;
                    }
                }
            }
            if (existing)
            {
                Move(caret + 1, false);
                return true;
            }
            return false;
        }
    }
}
