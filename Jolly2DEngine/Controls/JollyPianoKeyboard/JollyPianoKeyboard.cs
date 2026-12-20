using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Linq;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Control = System.Windows.Controls.Control;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using Pen = System.Windows.Media.Pen;
using Point = System.Windows.Point;
using Size = System.Windows.Size;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using MouseEventArgs = System.Windows.Input.MouseEventArgs;
using MouseButtonEventArgs = System.Windows.Input.MouseButtonEventArgs;

namespace Jolly2DEngine.Controls
{
    public sealed class JollyPianoNoteEventArgs : EventArgs
    {
        public JollyPianoNoteEventArgs(int note, int velocity)
        {
            Note = note;
            Velocity = velocity;
        }

        public int Note { get; }
        public int Velocity { get; }
    }

    /// <summary>Vector piano keyboard. MIDI note numbers and input events are independent of audio playback.</summary>
    public sealed class JollyPianoKeyboard : Control
    {
        public static readonly DependencyProperty BaseNoteProperty = DependencyProperty.Register(
            nameof(BaseNote), typeof(int), typeof(JollyPianoKeyboard),
            new FrameworkPropertyMetadata(48, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnRangeChanged), v => v is int n && n >= 0 && n <= 127);

        public static readonly DependencyProperty NoteCountProperty = DependencyProperty.Register(
            nameof(NoteCount), typeof(int), typeof(JollyPianoKeyboard),
            new FrameworkPropertyMetadata(48, FrameworkPropertyMetadataOptions.AffectsRender, OnRangeChanged), v => v is int n && n >= 1 && n <= 128);

        public static readonly DependencyProperty VelocityProperty = DependencyProperty.Register(
            nameof(Velocity), typeof(int), typeof(JollyPianoKeyboard),
            new FrameworkPropertyMetadata(100, FrameworkPropertyMetadataOptions.AffectsRender), v => v is int n && n >= 1 && n <= 127);

        public static readonly DependencyProperty WhiteKeyBrushProperty = DependencyProperty.Register(
            nameof(WhiteKeyBrush), typeof(Brush), typeof(JollyPianoKeyboard),
            new FrameworkPropertyMetadata(Brushes.Gainsboro, FrameworkPropertyMetadataOptions.AffectsRender), v => v is Brush);

        public static readonly DependencyProperty BlackKeyBrushProperty = DependencyProperty.Register(
            nameof(BlackKeyBrush), typeof(Brush), typeof(JollyPianoKeyboard),
            new FrameworkPropertyMetadata(Brushes.Black, FrameworkPropertyMetadataOptions.AffectsRender), v => v is Brush);

        public static readonly DependencyProperty PressedKeyBrushProperty = DependencyProperty.Register(
            nameof(PressedKeyBrush), typeof(Brush), typeof(JollyPianoKeyboard),
            new FrameworkPropertyMetadata(Brushes.CornflowerBlue, FrameworkPropertyMetadataOptions.AffectsRender), v => v is Brush);

        public static readonly DependencyProperty KeyBorderBrushProperty = DependencyProperty.Register(
            nameof(KeyBorderBrush), typeof(Brush), typeof(JollyPianoKeyboard),
            new FrameworkPropertyMetadata(Brushes.DimGray, FrameworkPropertyMetadataOptions.AffectsRender), v => v is Brush);

        public static readonly DependencyProperty ShowNoteLabelsProperty = DependencyProperty.Register(
            nameof(ShowNoteLabels), typeof(bool), typeof(JollyPianoKeyboard),
            new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty IsComputerKeyboardEnabledProperty = DependencyProperty.Register(
            nameof(IsComputerKeyboardEnabled), typeof(bool), typeof(JollyPianoKeyboard),
            new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender, OnInputChanged));

        public static readonly DependencyProperty NoteOnCommandProperty = DependencyProperty.Register(
            nameof(NoteOnCommand), typeof(ICommand), typeof(JollyPianoKeyboard),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty NoteOffCommandProperty = DependencyProperty.Register(
            nameof(NoteOffCommand), typeof(ICommand), typeof(JollyPianoKeyboard),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty MidiNotesProperty = DependencyProperty.Register(
            nameof(MidiNotes), typeof(ObservableCollection<int>), typeof(JollyPianoKeyboard),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnMidiNotesChanged));

        public int BaseNote
        {
            get => (int)GetValue(BaseNoteProperty);
            set => SetValue(BaseNoteProperty, value);
        }

        public int NoteCount
        {
            get => (int)GetValue(NoteCountProperty);
            set => SetValue(NoteCountProperty, value);
        }

        public int Velocity
        {
            get => (int)GetValue(VelocityProperty);
            set => SetValue(VelocityProperty, value);
        }

        public Brush WhiteKeyBrush
        {
            get => (Brush)GetValue(WhiteKeyBrushProperty);
            set => SetValue(WhiteKeyBrushProperty, value);
        }

        public Brush BlackKeyBrush
        {
            get => (Brush)GetValue(BlackKeyBrushProperty);
            set => SetValue(BlackKeyBrushProperty, value);
        }

        public Brush PressedKeyBrush
        {
            get => (Brush)GetValue(PressedKeyBrushProperty);
            set => SetValue(PressedKeyBrushProperty, value);
        }

        public Brush KeyBorderBrush
        {
            get => (Brush)GetValue(KeyBorderBrushProperty);
            set => SetValue(KeyBorderBrushProperty, value);
        }

        public bool ShowNoteLabels
        {
            get => (bool)GetValue(ShowNoteLabelsProperty);
            set => SetValue(ShowNoteLabelsProperty, value);
        }

        public bool IsComputerKeyboardEnabled
        {
            get => (bool)GetValue(IsComputerKeyboardEnabledProperty);
            set => SetValue(IsComputerKeyboardEnabledProperty, value);
        }

        public ICommand? NoteOnCommand
        {
            get => (ICommand?)GetValue(NoteOnCommandProperty);
            set => SetValue(NoteOnCommandProperty, value);
        }

        public ICommand? NoteOffCommand
        {
            get => (ICommand?)GetValue(NoteOffCommandProperty);
            set => SetValue(NoteOffCommandProperty, value);
        }

        public ObservableCollection<int>? MidiNotes
        {
            get => (ObservableCollection<int>?)GetValue(MidiNotesProperty);
            set => SetValue(MidiNotesProperty, value);
        }

        public event EventHandler<JollyPianoNoteEventArgs>? NoteOn;
        public event EventHandler<JollyPianoNoteEventArgs>? NoteOff;

        private readonly record struct PianoKey(int Note, Rect Bounds, bool Black);

        private readonly List<PianoKey> layout = new();
        private readonly Dictionary<Key, int> computerNotes = new();
        private readonly Dictionary<int, int> heldNotes = new();
        private int? mouseNote;
        private Window? ownerWindow;

        private static readonly Key[] ComputerKeys =
        {
            Key.Z, Key.S, Key.X, Key.D, Key.C, Key.V, Key.G, Key.B, Key.H, Key.N, Key.J, Key.M,
            Key.Q, Key.D2, Key.W, Key.D3, Key.E, Key.R, Key.D5, Key.T, Key.D6, Key.Y, Key.D7, Key.U
        };

        public JollyPianoKeyboard()
        {
            Focusable = true;
            ClipToBounds = true;
            Loaded += OnLoaded;
            Unloaded += OnUnloaded;
            IsEnabledChanged += (_, _) =>
            {
                if (!IsEnabled)
                {
                    ReleaseAllNotes();
                }
            };
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            DetachWindow();
            ownerWindow = Window.GetWindow(this);
            if (ownerWindow != null)
            {
                ownerWindow.Deactivated += OnWindowDeactivated;
            }
        }

        private void OnUnloaded(object sender, RoutedEventArgs e)
        {
            ReleaseAllNotes();
            DetachWindow();
        }

        private void DetachWindow()
        {
            if (ownerWindow != null)
            {
                ownerWindow.Deactivated -= OnWindowDeactivated;
                ownerWindow = null;
            }
        }

        private void OnWindowDeactivated(object? sender, EventArgs e)
        {
            ReleaseAllNotes();
        }

        private static void OnRangeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var keyboard = (JollyPianoKeyboard)d;
            keyboard.ReleaseAllNotes();
            keyboard.layout.Clear();
        }

        private static void OnInputChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((JollyPianoKeyboard)d).ReleaseAllNotes();
        }

        private static void OnMidiNotesChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var keyboard = (JollyPianoKeyboard)d;
            if (e.OldValue is ObservableCollection<int> oldNotes)
            {
                CollectionChangedEventManager.RemoveHandler(oldNotes, keyboard.RefreshMidiNotes);
            }

            if (e.NewValue is ObservableCollection<int> newNotes)
            {
                CollectionChangedEventManager.AddHandler(newNotes, keyboard.RefreshMidiNotes);
            }

            keyboard.InvalidateVisual();
        }

        private void RefreshMidiNotes(object? sender, NotifyCollectionChangedEventArgs e)
        {
            InvalidateVisual();
        }

        public void ShiftOctave(int direction)
        {
            int maxBase = System.Math.Max(0, 128 - NoteCount);
            // Octave changes keep the existing pitch class whenever possible.
            long target = BaseNote + (long)direction * 12;
            if (target >= 0 && target <= maxBase)
            {
                SetCurrentValue(BaseNoteProperty, (int)target);
            }
        }

        protected override Size MeasureOverride(Size constraint)
        {
            return new Size(System.Math.Min(640, constraint.Width), System.Math.Min(120, constraint.Height));
        }

        private static bool IsBlack(int note)
        {
            return note % 12 is 1 or 3 or 6 or 8 or 10;
        }

        private void BuildLayout()
        {
            layout.Clear();
            if (ActualWidth <= 0 || ActualHeight <= 0)
            {
                return;
            }

            int end = System.Math.Min(128, BaseNote + NoteCount);
            int whiteCount = 0;
            for (int note = BaseNote; note < end; note++)
            {
                if (!IsBlack(note))
                {
                    whiteCount++;
                }
            }

            bool leadingBlack = IsBlack(BaseNote);
            bool trailingBlack = IsBlack(end - 1);
            const double blackHalf = 0.32;
            double left = leadingBlack ? blackHalf : 0;
            double right = trailingBlack ? blackHalf : 0;
            double width = ActualWidth / (whiteCount + left + right);
            int white = 0;
            for (int note = BaseNote; note < end; note++)
            {
                if (!IsBlack(note))
                {
                    layout.Add(new PianoKey(note, new Rect((left + white) * width, 0, width, ActualHeight), false));
                    white++;
                }
            }

            white = 0;
            for (int note = BaseNote; note < end; note++)
            {
                if (IsBlack(note))
                {
                    double x = (left + white - blackHalf) * width;
                    layout.Add(new PianoKey(note, new Rect(x, 0, 2 * blackHalf * width, whiteCount == 0 ? ActualHeight : ActualHeight * 0.63), true));
                }
                else
                {
                    white++;
                }
            }
        }

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            dc.DrawRectangle(Background ?? Brushes.Transparent, null, new Rect(RenderSize));
            BuildLayout();
            var pen = new Pen(KeyBorderBrush, 0.75);
            foreach (PianoKey key in layout)
            {
                bool active = heldNotes.ContainsKey(key.Note) || MidiNotes?.Contains(key.Note) == true;
                Brush brush = active ? PressedKeyBrush : key.Black ? BlackKeyBrush : WhiteKeyBrush;
                dc.DrawRectangle(brush, pen, key.Bounds);
                if (ShowNoteLabels && !key.Black && key.Note % 12 == 0 && key.Bounds.Width >= 18 && ActualHeight >= 30)
                {
                    string name = $"C{key.Note / 12 - 1}";
                    var label = new FormattedText(name, CultureInfo.CurrentCulture, System.Windows.FlowDirection.LeftToRight,
                        new Typeface(FontFamily, FontStyle, FontWeight, FontStretch), 10, Brushes.Black, VisualTreeHelper.GetDpi(this).PixelsPerDip);
                    dc.DrawText(label, new Point(key.Bounds.X + (key.Bounds.Width - label.Width) / 2, ActualHeight - label.Height - 5));
                }
            }
        }

        private int? HitNote(Point point)
        {
            // Reverse order tests the black keys first.
            for (int i = layout.Count - 1; i >= 0; i--)
            {
                if (layout[i].Bounds.Contains(point))
                {
                    return layout[i].Note;
                }
            }

            return null;
        }

        private void StartNote(int note)
        {
            if (heldNotes.TryGetValue(note, out int count))
            {
                heldNotes[note] = count + 1;
                return;
            }

            heldNotes.Add(note, 1);
            if (NoteOnCommand?.CanExecute(note) == true)
            {
                NoteOnCommand.Execute(note);
            }
            NoteOn?.Invoke(this, new JollyPianoNoteEventArgs(note, Velocity));
            InvalidateVisual();
        }

        private void StopNote(int note)
        {
            if (!heldNotes.TryGetValue(note, out int count))
            {
                return;
            }

            if (count > 1)
            {
                heldNotes[note] = count - 1;
                return;
            }

            heldNotes.Remove(note);
            if (NoteOffCommand?.CanExecute(note) == true)
            {
                NoteOffCommand.Execute(note);
            }
            NoteOff?.Invoke(this, new JollyPianoNoteEventArgs(note, 0));
            InvalidateVisual();
        }

        private void SetMouseNote(int? note)
        {
            if (mouseNote == note)
            {
                return;
            }

            int? previous = mouseNote;
            mouseNote = null;
            if (previous is int oldNote)
            {
                StopNote(oldNote);
            }

            if (note is int newNote)
            {
                mouseNote = newNote;
                StartNote(newNote);
            }
        }

        /// <summary>Release all notes generated by the control, not externally highlighted MIDI notes.</summary>
        public void ReleaseAllNotes()
        {
            int[] notes = heldNotes.Keys.ToArray();
            heldNotes.Clear();
            computerNotes.Clear();
            mouseNote = null;
            if (IsMouseCaptured)
            {
                ReleaseMouseCapture();
            }

            foreach (int note in notes)
            {
                if (NoteOffCommand?.CanExecute(note) == true)
                {
                    NoteOffCommand.Execute(note);
                }
                NoteOff?.Invoke(this, new JollyPianoNoteEventArgs(note, 0));
            }

            InvalidateVisual();
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            Focus();
            if (CaptureMouse())
            {
                BuildLayout();
                SetMouseNote(HitNote(e.GetPosition(this)));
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
                SetMouseNote(null);
                ReleaseMouseCapture();
                return;
            }

            SetMouseNote(HitNote(e.GetPosition(this)));
            e.Handled = true;
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            SetMouseNote(null);
            ReleaseMouseCapture();
            e.Handled = true;
        }

        protected override void OnLostMouseCapture(MouseEventArgs e)
        {
            base.OnLostMouseCapture(e);
            SetMouseNote(null);
        }

        protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e)
        {
            base.OnLostKeyboardFocus(e);
            ReleaseAllNotes();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.Key is Key.PageUp or Key.PageDown)
            {
                if (!e.IsRepeat)
                {
                    ShiftOctave(e.Key == Key.PageUp ? 1 : -1);
                }

                e.Handled = true;
                return;
            }

            int index = Array.IndexOf(ComputerKeys, e.Key);
            int note = BaseNote + index;
            if (IsComputerKeyboardEnabled && index >= 0 && note < System.Math.Min(128, BaseNote + NoteCount))
            {
                if (!e.IsRepeat && !computerNotes.ContainsKey(e.Key))
                {
                    computerNotes.Add(e.Key, note);
                    StartNote(note);
                }

                e.Handled = true;
                return;
            }

            base.OnKeyDown(e);
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            if (computerNotes.Remove(e.Key, out int note))
            {
                StopNote(note);
                e.Handled = true;
                return;
            }

            base.OnKeyUp(e);
        }
    }
}
