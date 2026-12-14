using System.Text.RegularExpressions;
using System.Xml.Linq;
using System.Windows.Controls.Primitives;
using ContextMenu = System.Windows.Controls.ContextMenu;
using MenuItem = System.Windows.Controls.MenuItem;

namespace Jolly2DEngine.Controls.JollyCodeEditor
{
    public sealed partial class JollyCodeEditor
    {
        private readonly Dictionary<string, HashSet<string>> languageWords = new(StringComparer.OrdinalIgnoreCase);
        public IEnumerable<string> AvailableLanguages => languageWords.Keys.OrderBy(x => x);

        public void LoadLanguages(string path)
        {
            LoadLanguageDefinitions(XDocument.Load(path));
        }

        public void LoadDefaultLanguages()
        {
            using var stream = typeof(JollyCodeEditor).Assembly.GetManifestResourceStream("Jolly2DEngine.EditorLanguages.xml") ?? throw new InvalidOperationException("Embedded editor languages are missing.");
            LoadLanguageDefinitions(XDocument.Load(stream));
        }

        private void LoadLanguageDefinitions(XDocument definitions)
        {
            languageWords.Clear();
            foreach (var element in definitions.Root!.Elements("Language"))
            {
                string name = (string?)element.Attribute("Name") ?? "PlainText";
                bool ignoreCase = (bool?)element.Attribute("IgnoreCase") ?? false;
                languageWords[name] = new HashSet<string>(element.Value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries), ignoreCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
            }
            InvalidateSyntax();
            Draw();
        }

        private bool IsLanguageKeyword(string word)
        {
            return languageWords.TryGetValue(Language, out var words) ? words.Contains(word) : Tokens().IsMatch(word);
        }

        public async void ShowCompletion()
        {
            int end = caret;
            int start = end;
            while (start > 0 && Regex.IsMatch(Document.GetText(start - 1, 1), @"[\w]"))
            {
                start--;
            }
            string prefix = Document.GetText(start, end - start);
            IEnumerable<string> words = languageWords.TryGetValue(Language, out var set) ? set : Array.Empty<string>();
            var candidates = words.Concat(Regex.Matches(Document.ToString(), @"[A-Za-z_][A-Za-z_0-9]*").Cast<Match>().Select(m => m.Value)).Distinct().Where(w => w.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && w != prefix).OrderBy(w => w).Take(80).Select(w => new EditorCompletion(w, w)).ToList();
            var snapshot = Document;
            string source = snapshot.ToString();
            string language = Language;
            if (LanguageService is { } service)
            {
                try
                {
                    var supplied = await service.CompleteAsync(new EditorLanguageRequest(language, source, end, LanguageServiceFilePath), System.Threading.CancellationToken.None);
                    if (!ReferenceEquals(snapshot, Document) || caret != end || Language != language || Document.ToString() != source) { return; }
                    candidates.InsertRange(0, supplied);
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine(ex);
                }
            }
            if (!ReferenceEquals(snapshot, Document) || caret != end || Language != language || Document.ToString() != source) { return; }
            if (candidates.Count == 0)
            {
                return;
            }
            ContextMenu menu = new() { PlacementTarget = this, Placement = PlacementMode.Relative, HorizontalOffset = Gutter, VerticalOffset = (DisplayRow(Document.LineOf(caret)) - DisplayRow(first) + 1) * RowHeight };
            CodeDocument document = Document;
            foreach (var candidate in candidates.DistinctBy(x => x.InsertText).Take(80))
            {
                MenuItem item = new() { Header = candidate.DisplayText, ToolTip = candidate.Description };
                item.Click += (_, _) =>
                {
                    if (ReferenceEquals(document, Document) && caret == end && Document.GetText(start, end - start) == prefix)
                    {
                        Select(start, end - start);
                        Insert(candidate.InsertText);
                        Focus();
                    }
                };
                menu.Items.Add(item);
            }
            menu.IsOpen = true;
        }
    }
}
