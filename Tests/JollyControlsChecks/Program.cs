using System;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using Jolly2DEngine.Controls;

namespace JollyControlsChecks
{
    internal static class Program
    {
        private static int passed;

        [STAThread]
        private static void Main()
        {
            var rotary = new JollyRotaryControl
            {
                Minimum = 0,
                Maximum = 100,
                Step = 5,
                DefaultValue = 42
            };

            rotary.Reset();
            Check(rotary.Value == 40, "Reset snaps to nearest step");
            rotary.DefaultValue = 200;
            rotary.Reset();
            Check(rotary.Value == 100, "Reset clamps to maximum");
            rotary.Minimum = 1;
            rotary.Maximum = 10000;
            rotary.Step = 0;
            rotary.DefaultValue = double.NaN;
            rotary.IsLogarithmic = true;
            rotary.Reset();
            Check(Math.Abs(rotary.Value - 100) < 0.0001, "Logarithmic midpoint");
            rotary.Minimum = 0;
            rotary.Maximum = 10;
            rotary.Reset();
            Check(rotary.Value == 5, "Nonpositive log range falls back to linear");
            rotary.Maximum = 0;
            rotary.Reset();
            Check(rotary.Value == 0, "Zero-width range");

            var source = new Model { Value = 3 };
            rotary.Maximum = 10;
            rotary.DefaultValue = 7;
            BindingOperations.SetBinding(rotary, RangeBase.ValueProperty,
                new Binding(nameof(Model.Value)) { Source = source, Mode = BindingMode.TwoWay });
            rotary.Reset();
            Check(BindingOperations.IsDataBound(rotary, RangeBase.ValueProperty), "Reset preserves binding");
            Check(source.Value == 7, "Reset writes back through binding");
            rotary.Measure(new Size(100, 110));
            rotary.Arrange(new Rect(0, 0, 100, 110));
            Check(rotary.ActualWidth == 100, "Rotary arranges");

            var keyboard = new JollyPianoKeyboard();
            Check(keyboard.BaseNote == 48 && keyboard.NoteCount == 48, "Default four-octave range");
            keyboard.ShiftOctave(1);
            Check(keyboard.BaseNote == 60, "Octave up");
            keyboard.ShiftOctave(-1);
            Check(keyboard.BaseNote == 48, "Octave down");
            keyboard.BaseNote = 0;
            keyboard.ShiftOctave(-1);
            Check(keyboard.BaseNote == 0, "Lower bound");
            keyboard.NoteCount = 61;
            keyboard.BaseNote = 60;
            keyboard.ShiftOctave(1);
            Check(keyboard.BaseNote == 60, "Upper bound preserves pitch class");
            keyboard.MidiNotes = new ObservableCollection<int> { 60 };
            keyboard.MidiNotes.Add(64);
            keyboard.MidiNotes = null;
            keyboard.ReleaseAllNotes();
            keyboard.ReleaseAllNotes();
            Check(keyboard.MidiNotes == null, "MIDI collection replace and idempotent release");
            keyboard.BaseNote = 61;
            keyboard.NoteCount = 1;
            keyboard.Measure(new Size(320, 110));
            keyboard.Arrange(new Rect(0, 0, 320, 110));
            Check(keyboard.ActualWidth == 320, "Single black key range arranges");

            Console.WriteLine($"Passed {passed} checks.");
        }

        private static void Check(bool result, string name)
        {
            if (!result)
            {
                throw new InvalidOperationException($"FAIL: {name}");
            }

            passed++;
            Console.WriteLine($"PASS: {name}");
        }

        private sealed class Model
        {
            public double Value { get; set; }
        }
    }
}
