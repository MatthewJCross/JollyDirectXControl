using System.Net;
using System.Text.RegularExpressions;
using System.IO;
using Markdig;

namespace Jolly2DEngine.Controls.JollyMarkdown
{
    public sealed class MarkdownRenderer
    {
        private readonly MarkdownPipeline _pipeline = new MarkdownPipelineBuilder()
            .UseAdvancedExtensions()
            .UseEmojiAndSmiley()
            .Build();

        public string ToHtmlFragment(string markdown)
        {
            return Markdown.ToHtml(markdown ?? string.Empty, _pipeline);
        }

        public string ToHtmlDocument(string markdown, MarkdownRenderOptions? options = null)
        {
            options ??= new MarkdownRenderOptions();
            string title = WebUtility.HtmlEncode(options.Title);
            string baseTag = options.BaseUri == null ? string.Empty :
                $"<base href=\"{WebUtility.HtmlEncode(options.BaseUri.AbsoluteUri)}\">";
            string css = options.DarkTheme ? DarkCss : LightCss;
            string fragment = ToHtmlFragment(markdown);
            if (options.BaseUri?.IsFile == true)
            {
                fragment = EmbedLocalImages(fragment, options.BaseUri);
            }
            return $"<!doctype html><html lang=\"en\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"><title>{title}</title>{baseTag}<style>{css}</style></head><body>{fragment}</body></html>";
        }

        // Embed local images so NavigateToString and PDF printing do not depend on
        // the WebView2 document origin or virtual-host resource permissions.
        private static string EmbedLocalImages(string html, Uri baseUri)
        {
            return Regex.Replace(html, "<img\\b[^>]*>", match =>
            {
                return Regex.Replace(match.Value, @"(?<prefix>\bsrc\s*=\s*)(?<quote>[""'])(?<url>.*?)\k<quote>", attribute =>
                {
                    try
                    {
                        string source = WebUtility.HtmlDecode(attribute.Groups["url"].Value);
                        if (source.StartsWith("data:", StringComparison.OrdinalIgnoreCase) ||
                            source.StartsWith("https:", StringComparison.OrdinalIgnoreCase) ||
                            source.StartsWith("http:", StringComparison.OrdinalIgnoreCase))
                        {
                            return attribute.Value;
                        }

                        Uri resolved = new Uri(baseUri, source);
                        if (!resolved.IsFile || !File.Exists(resolved.LocalPath))
                        {
                            return attribute.Value;
                        }

                        string extension = Path.GetExtension(resolved.LocalPath).ToLowerInvariant();
                        string mime = extension switch
                        {
                            ".png" => "image/png",
                            ".jpg" or ".jpeg" => "image/jpeg",
                            ".gif" => "image/gif",
                            ".webp" => "image/webp",
                            ".bmp" => "image/bmp",
                            ".svg" => "image/svg+xml",
                            _ => null
                        };
                        if (mime == null || new FileInfo(resolved.LocalPath).Length > 20 * 1024 * 1024)
                        {
                            return attribute.Value;
                        }

                        string encoded = Convert.ToBase64String(File.ReadAllBytes(resolved.LocalPath));
                        return attribute.Groups["prefix"].Value + "\"data:" + mime + ";base64," + encoded + "\"";
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or UriFormatException or ArgumentException)
                    {
                        return attribute.Value;
                    }
                }, RegexOptions.IgnoreCase | RegexOptions.Singleline);
            }, RegexOptions.IgnoreCase | RegexOptions.Singleline);
        }

        private const string LightCss = "body{font:15px/1.65 'Segoe UI',sans-serif;color:#24292f;background:#fff;margin:0 auto;padding:32px 42px;max-width:960px;overflow-wrap:break-word}h1,h2{border-bottom:1px solid #d8dee4;padding-bottom:.3em}a{color:#0969da}pre{background:#f6f8fa;padding:16px;overflow:auto;border-radius:6px}code{font-family:Consolas,monospace}blockquote{border-left:4px solid #d0d7de;padding-left:16px;color:#57606a}table{border-collapse:collapse;display:block;overflow:auto}td,th{border:1px solid #d0d7de;padding:6px 13px}tr:nth-child(even){background:#f6f8fa}img{max-width:100%}hr{border:0;border-top:1px solid #d8dee4}@media print{body{max-width:none;padding:0}pre,blockquote,table,figure{break-inside:avoid}h1,h2,h3{break-after:avoid}}";
        private const string DarkCss = LightCss + "body{background:#161d28;color:#e1e8f0}pre,code{background:#222d3d;color:#e1e8f0}a{color:#81b9ff}td,th{border-color:#53657a}";
    }
}
