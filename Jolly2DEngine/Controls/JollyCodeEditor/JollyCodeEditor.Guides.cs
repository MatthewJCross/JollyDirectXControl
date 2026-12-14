using System.Windows.Media;
using Point = System.Windows.Point;
using Brush = System.Windows.Media.Brush;
using Pen = System.Windows.Media.Pen;

namespace Jolly2DEngine.Controls.JollyCodeEditor
{
    public sealed partial class JollyCodeEditor
    {
        private Brush alternateBackground = BrushOf("#1B2330");
        private Pen indentationPen = CreateGuidePen("#465365", "Dotted");
        private Pen activeIndentationPen = CreateGuidePen("#73A7FF", "Dotted");

        public bool ShowIndentationGuides { get => Appearance.ShowIndentationGuides; set => ApplyAppearance(Appearance with { ShowIndentationGuides = value }); }
        public bool HighlightActiveBlock { get => Appearance.HighlightActiveBlock; set => ApplyAppearance(Appearance with { HighlightActiveBlock = value }); }
        public bool AlternateLineBackgrounds { get => Appearance.AlternateLineBackgrounds; set => ApplyAppearance(Appearance with { AlternateLineBackgrounds = value }); }
        public bool HighlightCurrentLine { get => Appearance.HighlightCurrentLine; set => ApplyAppearance(Appearance with { HighlightCurrentLine = value }); }

        private static Pen CreateGuidePen(string colour, string style)
        {
            Pen pen = new Pen(BrushOf(colour), 1);
            pen.DashStyle = style == "Solid" ? DashStyles.Solid : style == "Dashed" ? DashStyles.Dash : DashStyles.Dot;
            pen.Freeze();
            return pen;
        }

        private int LeadingIndent(string raw)
        {
            int count = 0;
            while (count < raw.Length && (raw[count] == ' ' || raw[count] == '\t'))
            {
                count++;
            }
            return Column(raw, count);
        }

        private int GuideIndent(int line)
        {
            string raw = Document.GetLine(line);
            if (!string.IsNullOrWhiteSpace(raw))
            {
                return LeadingIndent(raw);
            }
            int before = line - 1;
            int after = line + 1;
            // Bound lookaround so large blank regions cannot stall rendering.
            while (before >= 0 && line - before <= 128 && string.IsNullOrWhiteSpace(Document.GetLine(before)))
            {
                before--;
            }
            while (after < Document.LineCount && after - line <= 128 && string.IsNullOrWhiteSpace(Document.GetLine(after)))
            {
                after++;
            }
            if (before < 0 || after >= Document.LineCount || line - before > 128 || after - line > 128)
            {
                return LeadingIndent(raw);
            }
            return System.Math.Max(LeadingIndent(raw), System.Math.Min(LeadingIndent(Document.GetLine(before)), LeadingIndent(Document.GetLine(after))));
        }

        private void DrawIndentationGuides(DrawingContext dc, int line, string raw, double y, int activeIndent)
        {
            if (!ShowIndentationGuides)
            {
                return;
            }
            int step = System.Math.Max(1, TabSize);
            int indent = string.IsNullOrWhiteSpace(raw) ? GuideIndent(line) : LeadingIndent(raw);
            int activeColumn = activeIndent > 0 ? (activeIndent - 1) / step * step : -1;
            int firstColumn = horizontal / step * step;
            bool inActiveBlock = false;
            if (HighlightActiveBlock && activeColumn >= 0 && indent > activeColumn)
            {
                int activeLine = Document.LineOf(caret);
                int distance = System.Math.Abs(line - activeLine);
                inActiveBlock = distance <= 256;
                for (int i = System.Math.Min(line, activeLine); inActiveBlock && i <= System.Math.Max(line, activeLine); i++)
                {
                    inActiveBlock = GuideIndent(i) > activeColumn;
                }
            }
            for (int column = firstColumn; column < indent; column += step)
            {
                double x = Gutter + (column - horizontal) * Cell + 0.5;
                if (x >= TextWidth)
                {
                    break;
                }
                if (x < Gutter)
                {
                    continue;
                }
                Pen pen = inActiveBlock && column == activeColumn ? activeIndentationPen : indentationPen;
                dc.DrawLine(pen, new Point(x, y), new Point(x, y + RowHeight));
            }
        }
    }
}
