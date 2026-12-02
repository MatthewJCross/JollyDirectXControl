using System;
using System.Linq;
using System.Windows;
using System.Windows.Threading;

namespace Jolly2DEngine.Diagnostics
{
    public sealed class JollyLogViewer : System.Windows.Controls.UserControl
    {
        private readonly DispatcherTimer _timer;
        private readonly System.Windows.Controls.TextBox _text = new();
        private readonly System.Windows.Controls.TextBlock _status = new();
        public JollyLogger? Logger { get; set; }
        public JollyLogLevel MinimumLevel { get; set; } = JollyLogLevel.Trace;
        public JollyLogViewer()
        {
            var panel = new System.Windows.Controls.DockPanel();
            System.Windows.Controls.DockPanel.SetDock(_status, System.Windows.Controls.Dock.Top);
            panel.Children.Add(_status);
            _text.IsReadOnly = true;
            _text.VerticalScrollBarVisibility = System.Windows.Controls.ScrollBarVisibility.Auto;
            _text.HorizontalScrollBarVisibility = System.Windows.Controls.ScrollBarVisibility.Auto;
            panel.Children.Add(_text);
            Content = panel;
            _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(500) };
            _timer.Tick += (_, _) => Refresh();
            Loaded += (_, _) => _timer.Start();
            Unloaded += (_, _) => _timer.Stop();
        }
        private void Refresh()
        {
            var logger = Logger ?? JollyLogger.Current;
            if (logger == null)
            {
                _status.Text = "No active logger";
                _text.Clear();
                return;
            }
            var stats = logger.GetSnapshot();
            _status.Text = $"Accepted {stats.Accepted:N0} | Written {stats.Written:N0} | Dropped {stats.Dropped:N0} | {stats.LastError}";
            string text = string.Join(Environment.NewLine, logger.GetRecent().Where(entry => (int)entry.Level >= (int)MinimumLevel).Select(entry => $"{entry.Timestamp:HH:mm:ss.fff} [{entry.Level}] [{entry.Category}] {entry.Message}"));
            if (_text.Text != text)
            {
                _text.Text = text;
                _text.ScrollToEnd();
            }
        }
    }
}
