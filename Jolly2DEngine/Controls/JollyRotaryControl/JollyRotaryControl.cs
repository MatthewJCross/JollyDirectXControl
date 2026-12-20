using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using Point = System.Windows.Point;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using MouseEventArgs = System.Windows.Input.MouseEventArgs;
using MouseButtonEventArgs = System.Windows.Input.MouseButtonEventArgs;
using MouseWheelEventArgs = System.Windows.Input.MouseWheelEventArgs;
using Cursors = System.Windows.Input.Cursors;
using Size = System.Windows.Size;
using Pen = System.Windows.Media.Pen;
using ContextMenu = System.Windows.Controls.ContextMenu;
using MenuItem = System.Windows.Controls.MenuItem;
using TextBox = System.Windows.Controls.TextBox;
using Button = System.Windows.Controls.Button;
using StackPanel = System.Windows.Controls.StackPanel;

namespace Jolly2DEngine.Controls
{
    /// <summary>A scalable, bindable rotary parameter control. Value uses RangeBase's two-way binding.</summary>
    public sealed class JollyRotaryControl : RangeBase
    {
        public static readonly DependencyProperty LabelProperty = DependencyProperty.Register(
            nameof(Label), typeof(string), typeof(JollyRotaryControl),
            new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty UnitProperty = DependencyProperty.Register(
            nameof(Unit), typeof(string), typeof(JollyRotaryControl),
            new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty DefaultValueProperty = DependencyProperty.Register(
            nameof(DefaultValue), typeof(double), typeof(JollyRotaryControl),
            new FrameworkPropertyMetadata(double.NaN, FrameworkPropertyMetadataOptions.AffectsRender), v => v is double n && (double.IsFinite(n) || double.IsNaN(n)));

        public static readonly DependencyProperty StepProperty = DependencyProperty.Register(
            nameof(Step), typeof(double), typeof(JollyRotaryControl),
            new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender), v => v is double n && double.IsFinite(n) && n >= 0);

        public static readonly DependencyProperty DecimalPlacesProperty = DependencyProperty.Register(
            nameof(DecimalPlaces), typeof(int), typeof(JollyRotaryControl),
            new FrameworkPropertyMetadata(2, FrameworkPropertyMetadataOptions.AffectsRender), v => v is int n && n >= 0 && n <= 8);

        public static readonly DependencyProperty StartAngleProperty = DependencyProperty.Register(
            nameof(StartAngle), typeof(double), typeof(JollyRotaryControl),
            new FrameworkPropertyMetadata(-135.0, FrameworkPropertyMetadataOptions.AffectsRender), v => v is double n && double.IsFinite(n) && n >= -360 && n <= 360);

        public static readonly DependencyProperty SweepAngleProperty = DependencyProperty.Register(
            nameof(SweepAngle), typeof(double), typeof(JollyRotaryControl),
            new FrameworkPropertyMetadata(270.0, FrameworkPropertyMetadataOptions.AffectsRender), v => v is double n && double.IsFinite(n) && n > 0 && n < 360);

        public static readonly DependencyProperty ArcBrushProperty = DependencyProperty.Register(
            nameof(ArcBrush), typeof(Brush), typeof(JollyRotaryControl),
            new FrameworkPropertyMetadata(Brushes.SkyBlue, FrameworkPropertyMetadataOptions.AffectsRender), v => v is Brush);

        public static readonly DependencyProperty TrackBrushProperty = DependencyProperty.Register(
            nameof(TrackBrush), typeof(Brush), typeof(JollyRotaryControl),
            new FrameworkPropertyMetadata(Brushes.DimGray, FrameworkPropertyMetadataOptions.AffectsRender), v => v is Brush);

        public static readonly DependencyProperty KnobBrushProperty = DependencyProperty.Register(
            nameof(KnobBrush), typeof(Brush), typeof(JollyRotaryControl),
            new FrameworkPropertyMetadata(Brushes.DarkSlateGray, FrameworkPropertyMetadataOptions.AffectsRender), v => v is Brush);

        public static readonly DependencyProperty IndicatorBrushProperty = DependencyProperty.Register(
            nameof(IndicatorBrush), typeof(Brush), typeof(JollyRotaryControl),
            new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender), v => v is Brush);

        public static readonly DependencyProperty ShowValueProperty = DependencyProperty.Register(
            nameof(ShowValue), typeof(bool), typeof(JollyRotaryControl),
            new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty ShowLabelProperty = DependencyProperty.Register(
            nameof(ShowLabel), typeof(bool), typeof(JollyRotaryControl),
            new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty IsLogarithmicProperty = DependencyProperty.Register(
            nameof(IsLogarithmic), typeof(bool), typeof(JollyRotaryControl),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty IsBipolarProperty = DependencyProperty.Register(
            nameof(IsBipolar), typeof(bool), typeof(JollyRotaryControl),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty SensitivityProperty = DependencyProperty.Register(
            nameof(Sensitivity), typeof(double), typeof(JollyRotaryControl),
            new FrameworkPropertyMetadata(150.0, FrameworkPropertyMetadataOptions.AffectsRender), v => v is double n && double.IsFinite(n) && n >= 1);

        public string Label
        {
            get => (string)GetValue(LabelProperty);
            set => SetValue(LabelProperty, value);
        }

        public string Unit
        {
            get => (string)GetValue(UnitProperty);
            set => SetValue(UnitProperty, value);
        }

        public double DefaultValue
        {
            get => (double)GetValue(DefaultValueProperty);
            set => SetValue(DefaultValueProperty, value);
        }

        public double Step
        {
            get => (double)GetValue(StepProperty);
            set => SetValue(StepProperty, value);
        }

        public int DecimalPlaces
        {
            get => (int)GetValue(DecimalPlacesProperty);
            set => SetValue(DecimalPlacesProperty, value);
        }

        public double StartAngle
        {
            get => (double)GetValue(StartAngleProperty);
            set => SetValue(StartAngleProperty, value);
        }

        public double SweepAngle
        {
            get => (double)GetValue(SweepAngleProperty);
            set => SetValue(SweepAngleProperty, value);
        }

        public Brush ArcBrush
        {
            get => (Brush)GetValue(ArcBrushProperty);
            set => SetValue(ArcBrushProperty, value);
        }

        public Brush TrackBrush
        {
            get => (Brush)GetValue(TrackBrushProperty);
            set => SetValue(TrackBrushProperty, value);
        }

        public Brush KnobBrush
        {
            get => (Brush)GetValue(KnobBrushProperty);
            set => SetValue(KnobBrushProperty, value);
        }

        public Brush IndicatorBrush
        {
            get => (Brush)GetValue(IndicatorBrushProperty);
            set => SetValue(IndicatorBrushProperty, value);
        }

        public bool ShowValue
        {
            get => (bool)GetValue(ShowValueProperty);
            set => SetValue(ShowValueProperty, value);
        }

        public bool ShowLabel
        {
            get => (bool)GetValue(ShowLabelProperty);
            set => SetValue(ShowLabelProperty, value);
        }

        public bool IsLogarithmic
        {
            get => (bool)GetValue(IsLogarithmicProperty);
            set => SetValue(IsLogarithmicProperty, value);
        }

        public bool IsBipolar
        {
            get => (bool)GetValue(IsBipolarProperty);
            set => SetValue(IsBipolarProperty, value);
        }

        public double Sensitivity
        {
            get => (double)GetValue(SensitivityProperty);
            set => SetValue(SensitivityProperty, value);
        }

        // Compatibility with the original D-50 rotary control.
        public static readonly DependencyProperty AccentProperty = DependencyProperty.Register(
            nameof(Accent), typeof(Brush), typeof(JollyRotaryControl),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        private Brush ActiveArcBrush => Accent ?? ArcBrush;

        public Brush? Accent
        {
            get => (Brush?)GetValue(AccentProperty);
            set => SetValue(AccentProperty, value);
        }

        private double dragFraction;
        private double previousY;

        public JollyRotaryControl()
        {
            Focusable = true;
            ClipToBounds = true;
            Cursor = Cursors.SizeNS;
            var menu = new ContextMenu();
            var edit = new MenuItem { Header = "Enter value…" };
            edit.Click += (_, _) => EditValue();
            var reset = new MenuItem { Header = "Reset to default" };
            reset.Click += (_, _) => Reset();
            menu.Items.Add(edit);
            menu.Items.Add(reset);
            ContextMenu = menu;
        }

        protected override Size MeasureOverride(Size constraint)
        {
            return new Size(System.Math.Min(108, constraint.Width), System.Math.Min(108, constraint.Height));
        }

        protected override void OnValueChanged(double oldValue, double newValue)
        {
            base.OnValueChanged(oldValue, newValue);
            InvalidateVisual();
        }

        protected override void OnMinimumChanged(double oldMinimum, double newMinimum)
        {
            base.OnMinimumChanged(oldMinimum, newMinimum);
            InvalidateVisual();
        }

        protected override void OnMaximumChanged(double oldMaximum, double newMaximum)
        {
            base.OnMaximumChanged(oldMaximum, newMaximum);
            InvalidateVisual();
        }

        private bool UseLog => IsLogarithmic && Minimum > 0 && Maximum > Minimum;

        private double Fraction(double value)
        {
            if (Maximum <= Minimum)
            {
                return 0;
            }

            value = System.Math.Clamp(value, Minimum, Maximum);
            return UseLog
                ? (System.Math.Log(value) - System.Math.Log(Minimum)) / (System.Math.Log(Maximum) - System.Math.Log(Minimum))
                : (value - Minimum) / (Maximum - Minimum);
        }

        private double FromFraction(double fraction)
        {
            fraction = System.Math.Clamp(fraction, 0, 1);
            if (fraction == 0)
            {
                return Minimum;
            }

            if (fraction == 1)
            {
                return Maximum;
            }

            return UseLog
                ? System.Math.Exp(System.Math.Log(Minimum) + fraction * (System.Math.Log(Maximum) - System.Math.Log(Minimum)))
                : Minimum + fraction * (Maximum - Minimum);
        }

        private void Adjust(double value)
        {
            if (!double.IsFinite(value))
            {
                return;
            }

            value = System.Math.Clamp(value, Minimum, Maximum);
            if (Step > 0 && value > Minimum && value < Maximum)
            {
                value = System.Math.Clamp(Minimum + System.Math.Round((value - Minimum) / Step, MidpointRounding.AwayFromZero) * Step, Minimum, Maximum);
            }

            SetCurrentValue(ValueProperty, value);
        }

        public void Reset()
        {
            Adjust(double.IsNaN(DefaultValue) ? FromFraction(0.5) : DefaultValue);
        }

        private void EditValue()
        {
            var input = new TextBox { Text = Value.ToString("G", CultureInfo.CurrentCulture), Margin = new Thickness(8) };
            var ok = new Button { Content = "Apply", IsDefault = true, Margin = new Thickness(8) };
            var panel = new StackPanel();
            panel.Children.Add(input);
            panel.Children.Add(ok);
            var dialog = new Window
            {
                Title = string.IsNullOrWhiteSpace(Label) ? "Enter value" : Label,
                Content = panel,
                SizeToContent = SizeToContent.Height,
                Width = 250,
                ResizeMode = ResizeMode.NoResize,
                WindowStartupLocation = WindowStartupLocation.CenterScreen
            };
            if (Window.GetWindow(this) is Window owner)
            {
                dialog.Owner = owner;
                dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            }

            ok.Click += (_, _) =>
            {
                if (double.TryParse(input.Text, NumberStyles.Float, CultureInfo.CurrentCulture, out double number) && double.IsFinite(number))
                {
                    Adjust(number);
                    dialog.DialogResult = true;
                }
                else
                {
                    input.SelectAll();
                    input.Focus();
                }
            };
            dialog.Loaded += (_, _) =>
            {
                input.Focus();
                input.SelectAll();
            };
            dialog.ShowDialog();
        }

        private static Point At(Point center, double angle, double radius)
        {
            double radians = angle * System.Math.PI / 180;
            return new Point(center.X + System.Math.Sin(radians) * radius, center.Y - System.Math.Cos(radians) * radius);
        }

        private static void Arc(DrawingContext dc, Brush brush, Point center, double radius, double start, double sweep)
        {
            if (sweep <= 0 || radius <= 0)
            {
                return;
            }

            var geometry = new StreamGeometry();
            using (var context = geometry.Open())
            {
                context.BeginFigure(At(center, start, radius), false, false);
                context.ArcTo(At(center, start + sweep, radius), new Size(radius, radius), 0, sweep > 180, SweepDirection.Clockwise, true, false);
            }

            var pen = new Pen(brush, System.Math.Max(1, radius * 0.11))
            {
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round
            };
            dc.DrawGeometry(null, pen, geometry);
        }

        private void DrawText(DrawingContext dc, string text, double y, Brush brush, double size)
        {
            if (string.IsNullOrEmpty(text) || ActualWidth <= 4 || size <= 0)
            {
                return;
            }

            var formatted = new FormattedText(text, CultureInfo.CurrentCulture, System.Windows.FlowDirection.LeftToRight,
                new Typeface(FontFamily, FontStyle, FontWeight, FontStretch), size, brush, VisualTreeHelper.GetDpi(this).PixelsPerDip)
            {
                MaxTextWidth = System.Math.Max(1, ActualWidth - 4),
                MaxLineCount = 1,
                Trimming = TextTrimming.CharacterEllipsis,
                TextAlignment = TextAlignment.Center
            };
            dc.DrawText(formatted, new Point(2, y));
        }

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            dc.DrawRectangle(Background ?? Brushes.Transparent, null, new Rect(RenderSize));
            if (ActualWidth < 8 || ActualHeight < 8)
            {
                return;
            }

            double textSize = System.Math.Clamp(FontSize, 8, 16);
            double line = textSize * 1.4;
            double textHeight = (ShowLabel ? line : 0) + (ShowValue ? line : 0);
            double dialHeight = System.Math.Max(0, ActualHeight - textHeight);
            double radius = System.Math.Min(ActualWidth, dialHeight) * 0.40;
            var center = new Point(ActualWidth / 2, dialHeight / 2);
            if (radius > 1)
            {
                double fraction = Fraction(Value);
                double origin = IsBipolar && Minimum < 0 && Maximum > 0 ? Fraction(0) : 0;
                Arc(dc, TrackBrush, center, radius, StartAngle, SweepAngle);
                Arc(dc, ActiveArcBrush, center, radius, StartAngle + System.Math.Min(origin, fraction) * SweepAngle, System.Math.Abs(fraction - origin) * SweepAngle);
                dc.DrawEllipse(KnobBrush, new Pen(TrackBrush, 1), center, radius * 0.76, radius * 0.76);
                double angle = StartAngle + fraction * SweepAngle;
                dc.DrawLine(new Pen(IndicatorBrush, System.Math.Max(1, radius * 0.1)), At(center, angle, radius * 0.43), At(center, angle, radius * 0.66));
            }

            double y = dialHeight;
            if (ShowLabel)
            {
                DrawText(dc, Label, y, Foreground ?? Brushes.White, textSize);
                y += line;
            }

            if (ShowValue)
            {
                string text = Value.ToString("F" + DecimalPlaces, CultureInfo.CurrentCulture);
                DrawText(dc, string.IsNullOrEmpty(Unit) ? text : $"{text} {Unit}", y, ActiveArcBrush, textSize);
            }

            if (IsKeyboardFocused)
            {
                dc.DrawRectangle(null, new Pen(ActiveArcBrush, 1) { DashStyle = DashStyles.Dot }, new Rect(1, 1, ActualWidth - 2, ActualHeight - 2));
            }
        }

        protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e)
        {
            base.OnGotKeyboardFocus(e);
            InvalidateVisual();
        }

        protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e)
        {
            base.OnLostKeyboardFocus(e);
            ReleaseMouseCapture();
            InvalidateVisual();
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            Focus();
            if (e.ClickCount == 2)
            {
                ReleaseMouseCapture();
                Reset();
            }
            else
            {
                previousY = e.GetPosition(this).Y;
                dragFraction = Fraction(Value);
                CaptureMouse();
            }

            e.Handled = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (!IsMouseCaptured)
            {
                return;
            }

            if (e.LeftButton != MouseButtonState.Pressed)
            {
                ReleaseMouseCapture();
                return;
            }

            double y = e.GetPosition(this).Y;
            double fine = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? 0.1 : 1;
            dragFraction = System.Math.Clamp(dragFraction + (previousY - y) * fine / Sensitivity, 0, 1);
            previousY = y;
            Adjust(FromFraction(dragFraction));
            e.Handled = true;
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            ReleaseMouseCapture();
            e.Handled = true;
        }

        private void Nudge(double direction, bool large = false)
        {
            double change = large ? LargeChange : Step > 0 ? Step : SmallChange;
            if (Step <= 0 && Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
            {
                change *= 0.1;
            }

            Adjust(Value + change * direction);
        }

        protected override void OnMouseWheel(MouseWheelEventArgs e)
        {
            Nudge(e.Delta / 120.0);
            e.Handled = true;
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            switch (e.Key)
            {
                case Key.Up:
                case Key.Right:
                    Nudge(1);
                    break;
                case Key.Down:
                case Key.Left:
                    Nudge(-1);
                    break;
                case Key.PageUp:
                    Nudge(1, true);
                    break;
                case Key.PageDown:
                    Nudge(-1, true);
                    break;
                case Key.Home:
                    Adjust(Minimum);
                    break;
                case Key.End:
                    Adjust(Maximum);
                    break;
                default:
                    base.OnKeyDown(e);
                    return;
            }

            e.Handled = true;
        }
    }
}
