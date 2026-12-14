using System;
using System.Windows;
using System.Windows.Media;
using Point = System.Windows.Point;
using Pen = System.Windows.Media.Pen;

namespace Jolly2DEngine.Controls.JollyCodeEditor
{
    public sealed partial class JollyCodeEditor
    {
        private bool showMinimap = true;
        private bool minimapDragging;
        private int[]? minimapLengths;
        private const double MinimapWidth = 96;

        public bool ShowMinimap
        {
            get => showMinimap;
            set
            {
                if (showMinimap == value)
                {
                    return;
                }

                showMinimap = value;
                Draw();
                PositionChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        private bool MinimapVisible => ShowMinimap && ActualWidth >= 360;
        private double TextWidth => MinimapVisible ? ActualWidth - MinimapWidth : ActualWidth;

        private void DrawMinimap(DrawingContext dc)
        {
            if (!MinimapVisible)
            {
                return;
            }

            int rows = System.Math.Clamp((int)ActualHeight, 1, 2048);
            int lines = Document.LineCount;
            int samples = System.Math.Min(rows, lines);
            if (minimapLengths == null || minimapLengths.Length != samples)
            {
                minimapLengths = new int[samples];
                for (int i = 0; i < samples; i++)
                {
                    int line = (int)((long)i * lines / samples);
                    string text = Document.GetLine(line);
                    minimapLengths[i] = Column(text, text.Length);
                }
            }

            double step = ActualHeight / samples;
            dc.DrawRectangle(Background, null, new Rect(TextWidth, 0, MinimapWidth, ActualHeight));
            dc.DrawRectangle(Current, null, new Rect(TextWidth, 0, 1, ActualHeight));
            for (int i = 0; i < samples; i++)
            {
                double width = System.Math.Min(MinimapWidth - 12, minimapLengths[i] * 0.7);
                if (width > 0)
                {
                    dc.DrawRectangle(Muted, null, new Rect(TextWidth + 6, i * step, width, System.Math.Min(2, step)));
                }
            }

            double top = first * ActualHeight / lines;
            double height = System.Math.Min(ActualHeight - top, System.Math.Max(3, VisibleLines * ActualHeight / lines));
            dc.DrawRectangle(null, new Pen(Keyword, 1), new Rect(TextWidth + 1, top, MinimapWidth - 2, height));
        }

        private bool TryMinimapScroll(Point point)
        {
            if (!MinimapVisible || point.X < TextWidth)
            {
                return false;
            }

            ScrollMinimap(point.Y);
            return true;
        }

        private void ScrollMinimap(double y)
        {
            double fraction = System.Math.Clamp(y / System.Math.Max(1, ActualHeight), 0, 1);
            int line = (int)(fraction * (Document.LineCount - 1));
            ScrollToLine(line - VisibleLines / 2);
        }
    }
}
