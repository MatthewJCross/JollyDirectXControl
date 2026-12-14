using System;
using System.Collections.Generic;
using System.Text;

namespace Jolly2DEngine.Controls.JollyCodeEditor
{
    public sealed class CodeDocument
    {
        private sealed class Node
        {
            public string Text;
            public Node? Left;
            public Node? Right;
            public int Priority;
            public int Length;
            public int Lines;

            public Node(string text, int priority)
            {
                Text = text;
                Priority = priority;

                Update(this);
            }
        }

        private Node? root;

        private readonly Random random = new(42);
        private readonly Stack<(int Offset, string Old, string New)> undo = new();
        private readonly Stack<(int Offset, string Old, string New)> redo = new();

        public event EventHandler? Changed;

        public int ChangedFromLine { get; private set; }

        public int Length => Size(root);
        public int LineCount => Breaks(root) + 1;

        private static int Size(Node? n)
        {
            return n?.Length ?? 0;
        }

        private static int Breaks(Node? n)
        {
            return n?.Lines ?? 0;
        }

        private static void Update(Node n)
        {
            n.Length = Size(n.Left) + n.Text.Length + Size(n.Right);

            int count = 0;

            foreach (char c in n.Text)
            {
                if (c == '\n')
                {
                    count++;
                }
            }

            n.Lines = Breaks(n.Left) + count + Breaks(n.Right);
        }

        private static Node? Merge(Node? a, Node? b)
        {
            if (a == null)
            {
                return b;
            }

            if (b == null)
            {
                return a;
            }

            if (a.Priority <= b.Priority)
            {
                a.Right = Merge(a.Right, b);

                Update(a);

                return a;
            }

            b.Left = Merge(a, b.Left);

            Update(b);

            return b;
        }

        private static (Node?, Node?) Split(Node? n, int offset)
        {
            if (n == null)
            {
                return (null, null);
            }

            int left = Size(n.Left);

            if (offset < left)
            {
                var (a, b) = Split(n.Left, offset);

                n.Left = b;

                Update(n);

                return (a, n);
            }

            if (offset > left + n.Text.Length)
            {
                var (a, b) = Split(n.Right, offset - left - n.Text.Length);

                n.Right = a;

                Update(n);

                return (n, b);
            }

            int k = offset - left;

            Node? first = n.Left;
            Node? second = n.Right;

            if (k > 0)
            {
                first = Merge(first, new Node(n.Text[..k], n.Priority));
            }

            if (k < n.Text.Length)
            {
                second = Merge(new Node(n.Text[k..], n.Priority), second);
            }

            return (first, second);
        }

        private Node? Build(string text)
        {
            Node? result = null;

            for (int i = 0; i < text.Length; i += 1024)
            {
                int length = System.Math.Min(1024, text.Length - i);

                result = Merge(result, new Node(text.Substring(i, length), random.Next()));
            }

            return result;
        }

        public static string Normalize(string text)
        {
            return text.Replace("\r\n", "\n").Replace('\r', '\n');
        }

        public void Load(string text)
        {
            ChangedFromLine = 0;
            root = Build(Normalize(text));

            undo.Clear();
            redo.Clear();

            Changed?.Invoke(this, EventArgs.Empty);
        }

        private static void Read(Node? n, int start, int count, StringBuilder output)
        {
            if (n == null || count <= 0)
            {
                return;
            }

            int left = Size(n.Left);

            if (start < left)
            {
                Read(n.Left, start, System.Math.Min(count, left - start), output);
            }

            int a = System.Math.Max(start, left);
            int b = System.Math.Min(start + count, left + n.Text.Length);

            if (b > a)
            {
                output.Append(n.Text, a - left, b - a);
            }

            if (start + count > left + n.Text.Length)
            {
                int rightStart = System.Math.Max(0, start - left - n.Text.Length);
                int rightCount = start + count - System.Math.Max(start, left + n.Text.Length);

                Read(n.Right, rightStart, rightCount, output);
            }
        }

        public string GetText(int offset, int count)
        {
            if (offset < 0 || offset > Length)
            {
                throw new ArgumentOutOfRangeException(nameof(offset), offset, "Offset must be within the document.");
            }

            if (count < 0 || count > Length - offset)
            {
                throw new ArgumentOutOfRangeException(nameof(count), count, "Count exceeds the available document length.");
            }

            StringBuilder result = new(count);

            Read(root, offset, count, result);

            return result.ToString();
        }

        public override string ToString()
        {
            return GetText(0, Length);
        }

        private void Apply(int offset, int count, string text)
        {
            ChangedFromLine = LineOf(offset);
            var (a, tail) = Split(root, offset);
            var (_, b) = Split(tail, count);

            root = Merge(Merge(a, Build(text)), b);

            Changed?.Invoke(this, EventArgs.Empty);
        }

        public void Replace(int offset, int count, string text)
        {
            text = Normalize(text);

            string old = GetText(offset, count);

            if (old == text)
            {
                return;
            }

            undo.Push((offset, old, text));

            redo.Clear();

            Apply(offset, count, text);
        }

        public int Undo()
        {
            if (!undo.TryPop(out var e))
            {
                return -1;
            }

            redo.Push(e);

            Apply(e.Offset, e.New.Length, e.Old);

            return e.Offset + e.Old.Length;
        }

        public int Redo()
        {
            if (!redo.TryPop(out var e))
            {
                return -1;
            }

            undo.Push(e);

            Apply(e.Offset, e.Old.Length, e.New);

            return e.Offset + e.New.Length;
        }

        public int LineStart(int line)
        {
            if (line < 0 || line >= LineCount)
            {
                throw new ArgumentOutOfRangeException(nameof(line), line, "Line must be within the document.");
            }

            if (line == 0)
            {
                return 0;
            }

            Node? n = root;

            int offset = 0;

            while (n != null)
            {
                if (line <= Breaks(n.Left))
                {
                    n = n.Left;

                    continue;
                }

                line -= Breaks(n.Left);
                offset += Size(n.Left);

                foreach (char c in n.Text)
                {
                    offset++;

                    if (c == '\n')
                    {
                        line--;

                        if (line == 0)
                        {
                            return offset;
                        }
                    }
                }

                n = n.Right;
            }

            return Length;
        }

        public int LineOf(int offset)
        {
            offset = System.Math.Clamp(offset, 0, Length);

            int line = 0;

            Node? n = root;

            while (n != null)
            {
                int left = Size(n.Left);

                if (offset < left)
                {
                    n = n.Left;

                    continue;
                }

                line += Breaks(n.Left);
                offset -= left;

                int take = System.Math.Min(offset, n.Text.Length);

                for (int i = 0; i < take; i++)
                {
                    if (n.Text[i] == '\n')
                    {
                        line++;
                    }
                }

                if (offset <= n.Text.Length)
                {
                    break;
                }

                offset -= n.Text.Length;

                n = n.Right;
            }

            return line;
        }

        public int LineEnd(int line)
        {
            return line + 1 < LineCount ? LineStart(line + 1) - 1 : Length;
        }

        public string GetLine(int line)
        {
            int start = LineStart(line);
            int end = LineEnd(line);

            return GetText(start, end - start);
        }
    }
}