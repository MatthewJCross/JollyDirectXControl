using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using Jolly2DEngine.Controls;
using NAudio.Wave;

namespace JollyControlsDemo
{
    public partial class MainWindow : Window
    {
        private readonly ToneProvider tone = new();
        private readonly HashSet<int> notes = new();
        private WaveOut? output;

        public MainWindow()
        {
            InitializeComponent();
            tone.Volume = VolumeKnob.Value;
            tone.Pan = PanKnob.Value;
            try
            {
                output = new WaveOut();
                output.Init(tone);
                output.Play();
                AudioStatus.Text = "Audio: original sine tone • 48 kHz stereo • cutoff is a control-only example";
            }
            catch (Exception ex)
            {
                output?.Dispose();
                output = null;
                AudioStatus.Text = $"Audio unavailable: {ex.Message}. Controls remain usable.";
            }

            Deactivated += (_, _) => Piano.ReleaseAllNotes();
        }

        private void VolumeChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            tone.Volume = e.NewValue;
        }

        private void PanChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            tone.Pan = e.NewValue;
        }

        private void PianoNoteOn(object? sender, JollyPianoNoteEventArgs e)
        {
            tone.NoteOn(e.Note, e.Velocity);
            notes.Add(e.Note);
            UpdateNotes();
        }

        private void PianoNoteOff(object? sender, JollyPianoNoteEventArgs e)
        {
            tone.NoteOff(e.Note);
            notes.Remove(e.Note);
            UpdateNotes();
        }

        private void UpdateNotes()
        {
            NoteStatus.Text = notes.Count == 0 ? "No active notes" : $"MIDI: {string.Join(", ", notes.Order())}";
        }

        private void OctaveDown(object sender, RoutedEventArgs e)
        {
            Piano.ShiftOctave(-1);
            Piano.Focus();
        }

        private void OctaveUp(object sender, RoutedEventArgs e)
        {
            Piano.ShiftOctave(1);
            Piano.Focus();
        }

        private void Panic(object sender, RoutedEventArgs e)
        {
            Piano.ReleaseAllNotes();
            tone.AllNotesOff();
        }

        protected override void OnClosed(EventArgs e)
        {
            Piano.ReleaseAllNotes();
            output?.Stop();
            output?.Dispose();
            base.OnClosed(e);
        }
    }
}
