using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Orientation = System.Windows.Controls.Orientation;
using ScrollBar = System.Windows.Controls.Primitives.ScrollBar;

namespace Jolly2DEngine.Controls.JollyCodeEditor
{
    public sealed class JollyCodeEditorView : Grid
    {
        public JollyCodeEditor Editor { get; } = new();
        private readonly ScrollBar vertical = new() { Orientation = Orientation.Vertical, Visibility = Visibility.Collapsed };
        private readonly ScrollBar horizontal = new() { Orientation = Orientation.Horizontal, Visibility = Visibility.Collapsed };
        private bool updating;
        public event System.EventHandler? ViewportChanged;

        public JollyCodeEditorView()
        {
            ColumnDefinitions.Add(new ColumnDefinition());
            ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition());
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Children.Add(Editor);
            SetColumn(vertical, 1);
            Children.Add(vertical);
            SetRow(horizontal, 1);
            Children.Add(horizontal);
            vertical.ValueChanged += (_, e) => { if (!updating) Editor.ScrollToDisplayLine((int)e.NewValue); };
            horizontal.ValueChanged += (_, e) => { if (!updating) Editor.ScrollToColumn((int)e.NewValue); };
            Editor.PositionChanged += (_, _) => RefreshScrollbars();
            Editor.SizeChanged += (_, _) => RefreshScrollbars();
            Loaded += (_, _) => RefreshScrollbars();
        }

        private void RefreshScrollbars()
        {
            if (updating)
            {
                return;
            }
            updating = true;
            try
            {
                vertical.Maximum = System.Math.Max(0, Editor.DisplayLineCount - Editor.VisibleLines);
                vertical.ViewportSize = Editor.VisibleLines;
                vertical.LargeChange = Editor.VisibleLines;
                vertical.Value = Editor.FirstDisplayLine;
                horizontal.Maximum = Editor.MaximumHorizontalOffset;
                horizontal.ViewportSize = Editor.VisibleColumns;
                horizontal.LargeChange = Editor.VisibleColumns;
                horizontal.Value = Editor.HorizontalOffset;
                vertical.Visibility = vertical.Maximum > 0 ? Visibility.Visible : Visibility.Collapsed;
                horizontal.Visibility = horizontal.Maximum > 0 ? Visibility.Visible : Visibility.Collapsed;
            }
            finally
            {
                updating = false;
            }
            ViewportChanged?.Invoke(this, System.EventArgs.Empty);
        }
    }
}
