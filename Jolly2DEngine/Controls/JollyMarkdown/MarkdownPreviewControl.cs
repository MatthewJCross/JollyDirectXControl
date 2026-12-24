using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Wpf;

namespace Jolly2DEngine.Controls.JollyMarkdown
{
    public sealed class MarkdownPreviewControl : System.Windows.Controls.UserControl, IDisposable
    {
        private readonly WebView2 _browser;
        private readonly MarkdownRenderer _renderer;
        private bool _previewReady;
        private string? _mappedFolder;
        private bool _initialising;
        private bool _disposed;
        private bool _refreshPending = true;

        public static readonly DependencyProperty MarkdownTextProperty =
            DependencyProperty.Register(
                nameof(MarkdownText),
                typeof(string),
                typeof(MarkdownPreviewControl),
                new PropertyMetadata(string.Empty, OnPreviewPropertyChanged));

        public static readonly DependencyProperty DarkThemeProperty =
            DependencyProperty.Register(
                nameof(DarkTheme),
                typeof(bool),
                typeof(MarkdownPreviewControl),
                new PropertyMetadata(false, OnPreviewPropertyChanged));

        public string MarkdownText
        {
            get => (string)GetValue(MarkdownTextProperty);
            set => SetValue(MarkdownTextProperty, value ?? string.Empty);
        }

        public static readonly DependencyProperty BaseUriProperty =
            DependencyProperty.Register(nameof(BaseUri), typeof(Uri), typeof(MarkdownPreviewControl),
                new PropertyMetadata(null, OnPreviewPropertyChanged));

        public Uri? BaseUri
        {
            get => (Uri?)GetValue(BaseUriProperty);
            set => SetValue(BaseUriProperty, value);
        }

        public bool DarkTheme
        {
            get => (bool)GetValue(DarkThemeProperty);
            set => SetValue(DarkThemeProperty, value);
        }

        public MarkdownPreviewControl()
        {
            _renderer = new MarkdownRenderer();
            _browser = new WebView2
            {
                HorizontalAlignment = System.Windows.HorizontalAlignment.Stretch,
                VerticalAlignment = System.Windows.VerticalAlignment.Stretch
            };

            Content = _browser;
            Loaded += OnLoaded;
        }

        private async void OnLoaded(object sender, RoutedEventArgs e)
        {
            if (_disposed || _previewReady || _initialising)
            {
                return;
            }

            _initialising = true;

            try
            {
                // Same lifecycle as the working JollyMarkdownEditor: do not
                // navigate until EnsureCoreWebView2Async has completed.
                await _browser.EnsureCoreWebView2Async();

                if (_disposed)
                {
                    return;
                }

                if (_browser.CoreWebView2 == null)
                {
                    throw new InvalidOperationException("WebView2 did not initialise.");
                }

                _browser.CoreWebView2.Settings.IsWebMessageEnabled = false;
                _previewReady = true;
                Refresh();
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Markdown preview initialisation failed: {ex}");
                // Keep the WPF window alive if WebView2 cannot initialise.
            }
            finally
            {
                _initialising = false;
            }
        }

        private static void OnPreviewPropertyChanged(
            DependencyObject target,
            DependencyPropertyChangedEventArgs args)
        {
            ((MarkdownPreviewControl)target).Refresh();
        }

        public void SetMarkdown(string? markdown)
        {
            MarkdownText = markdown ?? string.Empty;
        }

        public void Refresh()
        {
            if (_disposed)
            {
                return;
            }

            if (!_previewReady || _browser.CoreWebView2 == null)
            {
                _refreshPending = true;
                return;
            }

            try
            {
                Uri? baseUri = BaseUri;
                string document = _renderer.ToHtmlDocument(
                    MarkdownText,
                    new MarkdownRenderOptions { DarkTheme = DarkTheme, BaseUri = baseUri });

                _browser.NavigateToString(document);
                _refreshPending = false;
            }
            catch (Exception ex)
            {
                _refreshPending = true;
                Debug.WriteLine($"Markdown preview render failed: {ex}");
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            Loaded -= OnLoaded;
            _browser.Dispose();
        }
    }
}
