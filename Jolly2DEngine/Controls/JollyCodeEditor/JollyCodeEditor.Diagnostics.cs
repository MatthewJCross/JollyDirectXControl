using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using Point = System.Windows.Point;
using Pen = System.Windows.Media.Pen;

namespace Jolly2DEngine.Controls.JollyCodeEditor
{
    public enum EditorDiagnosticSeverity { Information, Warning, Error }

    public sealed record EditorDiagnostic(int Offset, int Length, string Message, EditorDiagnosticSeverity Severity);

    public sealed partial class JollyCodeEditor
    {
        private readonly List<EditorDiagnostic> diagnostics = new();
        private static readonly Pen ErrorPen = new(BrushOf("#FF7777"), 1);
        private static readonly Pen WarningPen = new(BrushOf("#FFD166"), 1);
        private static readonly Pen InfoPen = new(BrushOf("#73A7FF"), 1);

        public void SetDiagnostics(IEnumerable<EditorDiagnostic> items)
        {
            ArgumentNullException.ThrowIfNull(items);
            var valid = items.Where(x => x.Offset >= 0 && x.Offset < Document.Length && x.Length > 0 && x.Length <= Document.Length - x.Offset).ToArray();
            diagnostics.Clear();
            diagnostics.AddRange(valid);
            ToolTip = null;
            Draw();
        }

        private void DrawDiagnostics(DrawingContext dc, string raw, int start, double y)
        {
            foreach (var item in diagnostics)
            {
                int a = System.Math.Max(start, item.Offset);
                int b = System.Math.Min(start + raw.Length, item.Offset + item.Length);
                if (b <= a)
                {
                    continue;
                }
                double left = System.Math.Max(Gutter, Gutter + (Column(raw, a - start) - horizontal) * Cell);
                double right = System.Math.Min(TextWidth, Gutter + (Column(raw, b - start) - horizontal) * Cell);
                Pen pen = item.Severity == EditorDiagnosticSeverity.Error ? ErrorPen : item.Severity == EditorDiagnosticSeverity.Warning ? WarningPen : InfoPen;
                for (double x = left; x < right; x += 4)
                {
                    dc.DrawLine(pen, new Point(x, y + RowHeight - 2), new Point(System.Math.Min(x + 2, right), y + RowHeight - 4));
                    if (x + 2 < right)
                    {
                        dc.DrawLine(pen, new Point(x + 2, y + RowHeight - 4), new Point(System.Math.Min(x + 4, right), y + RowHeight - 2));
                    }
                }
            }
        }

        private void UpdateDiagnosticTooltip(Point point)
        {
            string? message = null;
            if (diagnostics.Count > 0 && point.X >= Gutter && point.X < TextWidth && point.Y >= 0 && point.Y < Document.LineCount * RowHeight)
            {
                int offset = Hit(point);
                message = diagnostics.FirstOrDefault(x => offset >= x.Offset && offset - x.Offset < x.Length)?.Message;
            }
            if (message == null && Language.StartsWith("Assembly", StringComparison.Ordinal) && point.X >= Gutter && point.X < TextWidth)
            {
                int line = SourceLine(DisplayRow(first) + (int)(point.Y / RowHeight));
                string text = Document.GetLine(line);
                int index = System.Math.Clamp(Hit(point) - Document.LineStart(line), 0, text.Length);
                foreach (System.Text.RegularExpressions.Match match in System.Text.RegularExpressions.Regex.Matches(text, @"[A-Za-z][A-Za-z0-9]*"))
                {
                    if (index >= match.Index && index < match.Index + match.Length)
                    {
                        message = match.Value.ToUpperInvariant() switch
                        {
                            "MOV" or "MOVE" => "Move or copy an operand.",
                            "ADD" => "Add operands.",
                            "SUB" => "Subtract operands.",
                            "JMP" => "Unconditional jump.",
                            "CALL" or "JSR" => "Call a subroutine.",
                            "RET" or "RTS" => "Return from a subroutine.",
                            "LDA" => "Load accumulator.",
                            "STA" => "Store accumulator.",
                            "RAX" => "64-bit x86 accumulator register.",
                            "EAX" => "32-bit x86 accumulator register.",
                            "RSP" => "64-bit x86 stack pointer.",
                            "ESP" => "32-bit x86 stack pointer.",
                            _ => null
                        };
                        break;
                    }
                }
            }
            if (!Equals(ToolTip, message))
            {
                ToolTip = message;
            }
        }
    }
}
