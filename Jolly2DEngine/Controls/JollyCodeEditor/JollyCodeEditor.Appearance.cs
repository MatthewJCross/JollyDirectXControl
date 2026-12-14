using System;
using System.Windows.Media;

namespace Jolly2DEngine.Controls.JollyCodeEditor
{
    public sealed record EditorAppearance(string FontFamily = "Consolas", double FontSize = 14, string Background = "#151B25", string Foreground = "#D8E1EE", string Keyword = "#83B4FF", string Comment = "#83B879", string Literal = "#E3B08A", string Muted = "#718096", string Selection = "#365579", string Current = "#263348", bool ShowIndentationGuides = true, bool HighlightActiveBlock = true, bool AlternateLineBackgrounds = true, bool HighlightCurrentLine = true, string AlternateBackground = "#1B2330", string IndentationGuide = "#465365", string ActiveBlockGuide = "#73A7FF", string GuideStyle = "Dotted");

    public sealed partial class JollyCodeEditor
    {
        public EditorAppearance Appearance { get; private set; } = new();

        public void ApplyAppearance(EditorAppearance appearance)
        {
            ArgumentNullException.ThrowIfNull(appearance);
            if (!double.IsFinite(appearance.FontSize) || appearance.FontSize < 8 || appearance.FontSize > 36)
            {
                throw new ArgumentOutOfRangeException(nameof(appearance));
            }
            var background = BrushOf(appearance.Background);
            var foreground = BrushOf(appearance.Foreground);
            var keyword = BrushOf(appearance.Keyword);
            var comment = BrushOf(appearance.Comment);
            var literal = BrushOf(appearance.Literal);
            var muted = BrushOf(appearance.Muted);
            var selection = BrushOf(appearance.Selection);
            var current = BrushOf(appearance.Current);
            var alternate = BrushOf(appearance.AlternateBackground);
            var guide = CreateGuidePen(appearance.IndentationGuide, appearance.GuideStyle);
            var activeGuide = CreateGuidePen(appearance.ActiveBlockGuide, appearance.GuideStyle);
            var typeface = new Typeface(appearance.FontFamily);
            Appearance = appearance;
            alternateBackground = alternate;
            indentationPen = guide;
            activeIndentationPen = activeGuide;
            Background = background;
            Foreground = foreground;
            Keyword = keyword;
            Comment = comment;
            Literal = literal;
            Muted = muted;
            Selection = selection;
            Current = current;
            face = typeface;
            fontSize = appearance.FontSize;
            cachedCell = 0;
            glyphCache.Clear();
            Draw();
            PositionChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
