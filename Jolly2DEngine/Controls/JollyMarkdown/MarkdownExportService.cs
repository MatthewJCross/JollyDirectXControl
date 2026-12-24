using System.Text;
using Microsoft.Web.WebView2.Wpf;
using Microsoft.Web.WebView2.Core;

namespace Jolly2DEngine.Controls.JollyMarkdown
{
    public sealed class MarkdownExportService
    {
        private readonly MarkdownRenderer _renderer = new();

        public void ExportHtml(string destination, string markdown, MarkdownRenderOptions? options = null)
        {
            System.IO.File.WriteAllText(destination, _renderer.ToHtmlDocument(markdown, options), new UTF8Encoding(false));
        }

        public async Task<bool> ExportPdfAsync(WebView2 browser, string destination,
            string markdown, MarkdownRenderOptions? options = null,
            CoreWebView2PrintSettings? settings = null)
        {
            await browser.EnsureCoreWebView2Async();
            var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            void OnNavigation(object? sender, CoreWebView2NavigationCompletedEventArgs e)
            {
                browser.NavigationCompleted -= OnNavigation;
                completion.TrySetResult(e.IsSuccess);
            }
            browser.NavigationCompleted += OnNavigation;
            browser.NavigateToString(_renderer.ToHtmlDocument(markdown, options));
            if (!await completion.Task.WaitAsync(TimeSpan.FromSeconds(30))) return false;
            // Wait for local images and other resources before printing.
            await browser.CoreWebView2.ExecuteScriptAsync(
                "Promise.all(Array.from(document.images).map(i => i.complete ? Promise.resolve() : new Promise(r => { i.onload = r; i.onerror = r; }))).then(() => true)");
            return await browser.CoreWebView2.PrintToPdfAsync(destination, settings);
        }
    }
}
