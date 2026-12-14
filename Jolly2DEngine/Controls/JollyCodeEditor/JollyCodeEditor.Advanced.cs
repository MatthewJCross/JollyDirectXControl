using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media;
using Point = System.Windows.Point;

namespace Jolly2DEngine.Controls.JollyCodeEditor
{
    public sealed partial class JollyCodeEditor
    {
        private readonly List<(int Start, int End)> extraSelections = new();
        private int rectangleOrigin = -1;
        private CancellationTokenSource? analysisCancellation;
        public IEditorLanguageService? LanguageService { get; set; }
        public string? LanguageServiceFilePath { get; set; }

        private void ClearExtraSelections()
        {
            extraSelections.Clear();
            rectangleOrigin = -1;
        }

        private void SetRectangle(int origin, int target)
        {
            int a = Document.LineOf(origin);
            int b = Document.LineOf(target);
            int left = Column(Document.GetLine(a), origin - Document.LineStart(a));
            int right = Column(Document.GetLine(b), target - Document.LineStart(b));
            extraSelections.Clear();
            for (int line = System.Math.Min(a, b); line <= System.Math.Max(a, b); line++)
            {
                int start = Document.LineStart(line);
                string raw = Document.GetLine(line);
                int AtColumn(int column)
                {
                    int index = 0;
                    while (index < raw.Length && Column(raw, index) < column)
                    {
                        index++;
                    }
                    return index;
                }
                extraSelections.Add((start + AtColumn(System.Math.Min(left, right)), start + AtColumn(System.Math.Max(left, right))));
            }
            caret = anchor = target;
            Draw();
        }

        private (int Start, int End)[] EditRanges()
        {
            var ranges = extraSelections.Append((System.Math.Min(caret, anchor), System.Math.Max(caret, anchor)));
            if (rectangleOrigin >= 0)
            {
                ranges = extraSelections;
            }
            return ranges.Distinct().OrderBy(x => x.Item1).ThenBy(x => x.Item2).ToArray();
        }

        private bool InsertMultiple(string text, int deletion = 0, bool distribute = false)
        {
            if (extraSelections.Count == 0)
            {
                return false;
            }
            var ranges = EditRanges();
            if (deletion != 0)
            {
                ranges = ranges.Select(x => x.Start != x.End ? x : deletion < 0 ? (System.Math.Max(0, x.Start - 1), x.End) : (x.Start, System.Math.Min(Document.Length, x.End + 1))).ToArray();
            }
            var merged = new List<(int Start, int End)>();
            foreach (var range in ranges)
            {
                if (merged.Count > 0 && range.Start <= merged[^1].End)
                {
                    var last = merged[^1];
                    merged[^1] = (last.Start, System.Math.Max(last.End, range.End));
                }
                else
                {
                    merged.Add(range);
                }
            }
            int start = merged[0].Start;
            int end = merged[^1].End;
            string replacement = Document.GetText(start, end - start);
            text = CodeDocument.Normalize(text);
            string[] pieces = text.Split('\n');
            bool split = distribute && pieces.Length == merged.Count;
            var positions = new List<int>();
            int shift = 0;
            foreach (var range in merged)
            {
                int length = split ? pieces[positions.Count].Length : text.Length;
                positions.Add(range.Start + shift + length);
                shift += length - (range.End - range.Start);
            }
            for (int i = merged.Count - 1; i >= 0; i--)
            {
                var range = merged[i];
                replacement = replacement.Remove(range.Start - start, range.End - range.Start).Insert(range.Start - start, split ? pieces[i] : text);
            }
            ClearExtraSelections();
            Document.Replace(start, end - start, replacement);
            Move(positions[^1], false);
            foreach (int position in positions.Take(positions.Count - 1))
            {
                extraSelections.Add((position, position));
            }
            Draw();
            return true;
        }

        private void DrawExtraSelections(DrawingContext dc, string raw, int start, double y)
        {
            foreach (var range in extraSelections)
            {
                if (range.End < start || range.Start > start + raw.Length)
                {
                    continue;
                }
                int a = Column(raw, System.Math.Clamp(range.Start - start, 0, raw.Length));
                int b = Column(raw, System.Math.Clamp(range.End - start, 0, raw.Length));
                dc.DrawRectangle(Selection, null, new System.Windows.Rect(Gutter + (a - horizontal) * Cell, y, System.Math.Max(2, (b - a) * Cell), RowHeight));
            }
        }

        private void MoveWord(int direction, bool extend)
        {
            int offset = caret;
            bool Word(int index) => char.IsLetterOrDigit(Document.GetText(index, 1)[0]) || Document.GetText(index, 1)[0] == '_';
            if (direction < 0)
            {
                while (offset > 0 && !Word(offset - 1)) { offset--; }
                while (offset > 0 && Word(offset - 1)) { offset--; }
            }
            else
            {
                while (offset < Document.Length && Word(offset)) { offset++; }
                while (offset < Document.Length && !Word(offset)) { offset++; }
            }
            Move(offset, extend);
        }

        private void IndentSelection(bool remove)
        {
            int a = Document.LineOf(System.Math.Min(caret, anchor));
            int b = Document.LineOf(System.Math.Max(caret, anchor));
            int start = Document.LineStart(a);
            int end = Document.LineEnd(b);
            string[] lines = Document.GetText(start, end - start).Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                if (!remove)
                {
                    lines[i] = new string(' ', System.Math.Max(1, TabSize)) + lines[i];
                }
                else if (lines[i].StartsWith('\t'))
                {
                    lines[i] = lines[i][1..];
                }
                else
                {
                    int count = 0;
                    while (count < lines[i].Length && count < TabSize && lines[i][count] == ' ') { count++; }
                    lines[i] = lines[i][count..];
                }
            }
            string text = string.Join("\n", lines);
            Document.Replace(start, end - start, text);
            Select(start, text.Length);
        }

        public async Task RefreshLanguageDiagnosticsAsync()
        {
            analysisCancellation?.Cancel();
            var service = LanguageService;
            if (service == null) { return; }
            using var cancellation = new CancellationTokenSource();
            analysisCancellation = cancellation;
            var document = Document;
            string text = document.ToString();
            string language = Language;
            try
            {
                var result = await service.AnalyzeAsync(new EditorLanguageRequest(language, text, caret, LanguageServiceFilePath), cancellation.Token);
                if (!cancellation.IsCancellationRequested && ReferenceEquals(document, Document) && Language == language && Document.ToString() == text)
                {
                    SetDiagnostics(result);
                }
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
            finally
            {
                if (ReferenceEquals(analysisCancellation, cancellation)) { analysisCancellation = null; }
            }
        }
    }
}
