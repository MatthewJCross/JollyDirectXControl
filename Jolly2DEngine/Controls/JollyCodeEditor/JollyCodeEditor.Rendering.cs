using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using Brush = System.Windows.Media.Brush;
using Point = System.Windows.Point;

namespace Jolly2DEngine.Controls.JollyCodeEditor
{
    public sealed partial class JollyCodeEditor
    {
        protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
        {
            base.OnDpiChanged(oldDpi, newDpi);
            cachedCell = 0;
            glyphCache.Clear();
            Draw();
        }

        private void DrawCaret()
        {
            using DrawingContext dc = caretVisual.RenderOpen();
            if (!IsKeyboardFocused || !caretVisible || TextWidth <= Gutter)
            {
                return;
            }
            int line = Document.LineOf(caret);
            double y = (DisplayRow(line) - DisplayRow(first)) * RowHeight;
            double x = Gutter + (Column(Document.GetLine(line), caret - Document.LineStart(line)) - horizontal) * Cell;
            if (x >= Gutter && x < TextWidth && y >= 0 && y < ActualHeight)
            {
                dc.DrawRectangle(Foreground, null, new Rect(x, y + 1, 1.5, RowHeight - 2));
            }
        }

        private void DrawCode(DrawingContext dc, string text, int from, int count, double y, int line)
        {
            var spans = SyntaxSpans(text, line);
            int end = from + count;
            int pos = from;
            foreach (var span in spans)
            {
                int a = System.Math.Max(from, span.Start);
                int b = System.Math.Min(end, span.End);
                if (b <= a)
                {
                    continue;
                }
                if (a > pos)
                {
                    DrawGlyphs(dc, text[pos..a], Foreground, Gutter + (pos - from) * Cell, y);
                }
                DrawGlyphs(dc, text[a..b], span.Color, Gutter + (a - from) * Cell, y);
                pos = b;
            }
            if (pos < end)
            {
                DrawGlyphs(dc, text[pos..end], Foreground, Gutter + (pos - from) * Cell, y);
            }
        }

        private void DrawGlyphs(DrawingContext dc, string text, Brush color, double x, double y)
        {
            if (ShowWhitespace)
            {
                text = text.Replace(' ', '·');
            }
            if (!face.TryGetGlyphTypeface(out GlyphTypeface glyphFace))
            {
                dc.DrawText(Format(text, color), new Point(x, y));
                return;
            }
            if (!glyphCache.TryGetValue(text, out GlyphRun? run))
            {
                ushort[] glyphs = new ushort[text.Length];
                double[] advances = new double[text.Length];
                for (int i = 0; i < text.Length; i++)
                {
                    if (char.IsSurrogate(text[i]) || !glyphFace.CharacterToGlyphMap.TryGetValue(text[i], out glyphs[i]))
                    {
                        dc.DrawText(Format(text, color), new Point(x, y));
                        return;
                    }
                    advances[i] = Cell;
                }
                run = new GlyphRun(glyphFace, 0, false, fontSize, (float)VisualTreeHelper.GetDpi(this).PixelsPerDip, glyphs, new Point(0, glyphFace.Baseline * fontSize), advances, null, null, null, null, null, null);
                if (glyphCache.Count >= 4096)
                {
                    glyphCache.Clear();
                }
                glyphCache[text] = run;
            }
            dc.PushTransform(new TranslateTransform(x, y));
            dc.DrawGlyphRun(color, run);
            dc.Pop();
        }
    }
}
