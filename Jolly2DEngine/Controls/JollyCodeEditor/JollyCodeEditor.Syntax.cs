using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Brush = System.Windows.Media.Brush;

namespace Jolly2DEngine.Controls.JollyCodeEditor
{
    public sealed partial class JollyCodeEditor
    {
        private readonly List<bool> commentStates = new() { false };
        private string syntaxLanguage = "";

        private List<(int Start, int End, Brush Color)> SyntaxSpans(string text, int line)
        {
            List<(int Start, int End, Brush Color)> spans = new();
            if (Language == "PlainText")
            {
                return spans;
            }

            if (syntaxLanguage != Language || commentStates.Count == 0)
            {
                commentStates.Clear();
                commentStates.Add(false);
                syntaxLanguage = Language;
            }

            while (commentStates.Count <= line)
            {
                int previous = commentStates.Count - 1;
                Scan(Document.GetLine(previous), commentStates[previous], null, out bool state);
                commentStates.Add(state);
            }
            Scan(text, commentStates[line], spans, out _);
            return spans;
        }

        private void Scan(string text, bool block, List<(int Start, int End, Brush Color)>? spans, out bool next)
        {
            bool xml = Language is "XML" or "XAML" or "HTML";
            bool cStyle = Language is "CSharp" or "Cpp" or "C" or "HLSL" or "JavaScript" or "CSS";
            string open = xml ? "<!--" : "/*";
            string close = xml ? "-->" : "*/";
            int i = 0;
            while (i < text.Length)
            {
                int start = i;
                Brush? color = null;
                if (block || ((xml || cStyle) && text.AsSpan(i).StartsWith(open, StringComparison.Ordinal)))
                {
                    int end = text.IndexOf(close, block ? i : i + open.Length, StringComparison.Ordinal);
                    block = end < 0;
                    i = block ? text.Length : end + close.Length;
                    color = Comment;
                }
                else if ((cStyle && text.AsSpan(i).StartsWith("//", StringComparison.Ordinal)) || (Language == "Python" && text[i] == '#') || (Language.StartsWith("Assembly", StringComparison.Ordinal) && text[i] == ';'))
                {
                    i = text.Length;
                    color = Comment;
                }
                else if (text[i] is '"' or '\'')
                {
                    char quote = text[i++];
                    while (i < text.Length)
                    {
                        char c = text[i++];
                        if (c == quote)
                        {
                            break;
                        }
                        if (c == '\\' && i < text.Length)
                        {
                            i++;
                        }
                    }
                    color = Literal;
                }
                else if (char.IsLetterOrDigit(text[i]) || text[i] == '_')
                {
                    i++;
                    while (i < text.Length && (char.IsLetterOrDigit(text[i]) || text[i] == '_'))
                    {
                        i++;
                    }
                    string word = text[start..i];
                    if (char.IsDigit(word[0]))
                    {
                        color = Literal;
                    }
                    else if (IsLanguageKeyword(word) || (Language == "Python" && " def import from as pass None True False elif lambda yield in is not and or with raise except ".Contains(" " + word + " ", StringComparison.Ordinal)))
                    {
                        color = Keyword;
                    }
                }
                else
                {
                    i++;
                }
                if (color != null)
                {
                    spans?.Add((start, i, color));
                }
            }
            next = block;
        }
    }
}
