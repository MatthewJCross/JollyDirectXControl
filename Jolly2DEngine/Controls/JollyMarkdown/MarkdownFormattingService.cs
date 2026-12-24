namespace Jolly2DEngine.Controls.JollyMarkdown
{
    public static class MarkdownFormattingService
    {
        public static string WrapSelection(string source, int start, int length, string prefix, string suffix)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(prefix);
            ArgumentNullException.ThrowIfNull(suffix);
            if (start < 0 || length < 0 || start > source.Length - length)
            {
                throw new ArgumentOutOfRangeException(nameof(start));
            }
            return source[..start] + prefix + source.Substring(start, length) + suffix + source[(start + length)..];
        }
    }
}
