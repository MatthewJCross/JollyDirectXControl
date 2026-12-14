using Jolly2DEngine.Audio.SoundEffects;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Microsoft.Win32;

namespace JollySoundEffectsDemo
{
    public partial class MainWindow : Window
    {
        private readonly ViewModel vm = new();
        private readonly Jolly2DSoundEffects effects = new();
        private double[] samples = [];

        public MainWindow()
        {
            InitializeComponent();
            DataContext = vm;
        }

        private void Preview()
        {
            StopAudio();
            samples = vm.Synth.Render();
            effects.Cache("Preview", samples);
            effects.Play("Preview");
            DrawScope();
            Status.Text = $"{samples.Length / 44100.0:F3} seconds | {samples.Length:N0} samples";
        }

        private void StopAudio()
        {
            effects.StopAll();
        }

        private void DrawScope()
        {
            Scope.Children.Clear();
            if (samples.Length == 0 || Scope.ActualWidth < 1)
                return;

            var line = new Polyline
            {
                Stroke = Brushes.MediumAquamarine,
                StrokeThickness = 1
            };

            int width = (int)Scope.ActualWidth;
            for (int x = 0; x < width; x++)
            {
                int start = x * samples.Length / width;
                int end = Math.Min(samples.Length, Math.Max(start + 1, (x + 1) * samples.Length / width));
                double low = 1, high = -1;
                for (int i = start; i < end; i++)
                {
                    low = Math.Min(low, samples[i]);
                    high = Math.Max(high, samples[i]);
                }

                line.Points.Add(new Point(x, (1 - high) * Scope.ActualHeight / 2));
                line.Points.Add(new Point(x, (1 - low) * Scope.ActualHeight / 2));
            }

            Scope.Children.Add(line);
        }

        private void Refresh()
        {
            Wave.SelectedIndex = vm.Synth.wave_type;
            vm.Refresh();
        }

        private void Preset(object sender, RoutedEventArgs e)
        {
            vm.Synth.Preset(int.Parse((string)((Button)sender).Tag));
            Refresh();
            Preview();
        }

        private void Randomize(object sender, RoutedEventArgs e)
        {
            vm.Synth.Randomize();
            Refresh();
            Preview();
        }

        private void Mutate(object sender, RoutedEventArgs e)
        {
            vm.Synth.Mutate();
            Refresh();
            Preview();
        }

        private void Reset(object sender, RoutedEventArgs e)
        {
            vm.Synth.ResetParams();
            Refresh();
            Preview();
        }

        private void Play(object sender, RoutedEventArgs e) => Preview();

        private void Stop(object sender, RoutedEventArgs e) => StopAudio();

        private void ScopeChanged(object sender, SizeChangedEventArgs e) => DrawScope();

        private void WaveChanged(object sender, SelectionChangedEventArgs e)
        {
            if (Wave.SelectedIndex >= 0)
                vm.Synth.wave_type = Wave.SelectedIndex;
        }

        private void ResetSlider(object sender, MouseButtonEventArgs e)
        {
            ((Slider)sender).SetCurrentValue(Slider.ValueProperty, 0.0);
            e.Handled = true;
        }

        private void Load(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog
            {
                Filter = "SFXR sound (*.sfs)|*.sfs|All files|*.*"
            };

            if (dialog.ShowDialog() != true)
                return;

            try
            {
                vm.Synth.Load(dialog.FileName);
                Refresh();
                Preview();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }
        }

        private void Save(object sender, RoutedEventArgs e)
        {
            var dialog = new SaveFileDialog
            {
                Filter = "SFXR sound (*.sfs)|*.sfs",
                DefaultExt = ".sfs"
            };

            if (dialog.ShowDialog() != true)
                return;

            try
            {
                vm.Synth.Save(dialog.FileName);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }
        }

        private void Export(object sender, RoutedEventArgs e)
        {
            var dialog = new SaveFileDialog
            {
                Filter = "Wave audio (*.wav)|*.wav",
                DefaultExt = ".wav"
            };

            if (dialog.ShowDialog() != true)
                return;

            try
            {
                File.WriteAllBytes(dialog.FileName, JollySoundEffectWaveEncoder.Encode(vm.Synth.Render(), Rate.SelectedIndex == 0 ? 44100 : 22050, Bits.SelectedIndex == 0 ? 16 : 8));
                Status.Text = "Exported " + dialog.FileName;
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }
        }

        private void KeyPressed(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Space || e.Key == Key.Enter)
            {
                Preview();
                e.Handled = true;
            }
        }

        private void Minimize(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

        private void Maximize(object sender, RoutedEventArgs e) => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

        private void CloseWindow(object sender, RoutedEventArgs e) => Close();

        protected override void OnClosed(EventArgs e)
        {
            effects.Dispose();
            base.OnClosed(e);
        }
    }
}
