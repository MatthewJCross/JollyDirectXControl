using System;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using Jolly2DEngine.Controls.JollyCodeEditor;
using MenuItem = System.Windows.Controls.MenuItem;
using ListBox = System.Windows.Controls.ListBox;

namespace Jolly2DEngine.Controls.JollyCodeWorkspace
{
    public partial class JollyCodeWorkspace
    {
        private record Difference(int Left, int LeftCount, int Right, int RightCount);
        private readonly List<Difference> differences = new();
        private int differenceIndex = -1;

        private void FinalEdit(object sender, RoutedEventArgs e)
        {
            if (activeTab?.Hex == true || sender is not MenuItem item || item.Tag is not string operation) return;
            Editor.EditLines(operation);
            Editor.Focus();
        }

        private void ShowOutline(object sender, RoutedEventArgs e)
        {
            if (activeTab?.Hex == true) return;
            var editor = Editor;
            string text = editor.Document.ToString();
            var matches = Regex.Matches(text, @"(?m)^[ \t]*(?:(?:public|private|protected|internal|static|sealed|partial|virtual|override|async|abstract|readonly|unsafe)\s+)*(?:namespace\s+[\w.]+|(?:class|struct|interface|enum|record)\s+\w+|#region[^\n]*|[\w.<>,?\[\]]+\s+\w+\s*(?:\([^\n;]*\)|\{\s*(?:get|set|init))|[A-Za-z_]\w*\s*:)").Cast<Match>().ToArray();
            ListBox list = new() { Margin = new Thickness(8) };
            foreach (Match match in matches) list.Items.Add($"{editor.Document.LineOf(match.Index) + 1}: {match.Value.Trim()}");
            Window window = new() { Title = "Document outline", Width = 560, Height = 500, Content = list, Owner = Window.GetWindow(this), WindowStartupLocation = WindowStartupLocation.CenterOwner };
            list.MouseDoubleClick += (_, _) =>
            {
                if (list.SelectedIndex < 0) return;
                editor.Select(matches[list.SelectedIndex].Index, 0);
                window.Close();
                editor.Focus();
            };
            window.ShowDialog();
        }

        private void CompareSplit(object sender, RoutedEventArgs e)
        {
            if (!splitOpen || splitTab == null)
            {
                OpenSecondFile(sender, e);
                if (splitTab == null) return;
            }
            RebuildDifferences();
            differenceIndex = -1;
            NavigateDifference(1);
        }

        private void RebuildDifferences()
        {
            differences.Clear();
            var left = EditorView.Editor.Document;
            var right = SecondEditorView.Editor.Document;
            string[] a = left.ToString().Split('\n');
            string[] b = right.ToString().Split('\n');
            int i = 0;
            int j = 0;
            while (i < a.Length || j < b.Length)
            {
                if (i < a.Length && j < b.Length && a[i] == b[j]) { i++; j++; continue; }
                int x = i;
                int y = j;
                int best = int.MaxValue;
                for (int di = 0; di <= 64 && i + di < a.Length; di++)
                {
                    for (int dj = 0; dj <= 64 && j + dj < b.Length; dj++)
                    {
                        if (di + dj >= best || a[i + di] != b[j + dj]) continue;
                        best = di + dj;
                        x = i + di;
                        y = j + dj;
                    }
                }
                if (best == int.MaxValue)
                {
                    x = System.Math.Min(a.Length, i + 1);
                    y = System.Math.Min(b.Length, j + 1);
                }
                differences.Add(new Difference(i, x - i, j, y - j));
                i = x;
                j = y;
            }
            EditorView.Editor.SetComparisonLines(differences.SelectMany(d => Enumerable.Range(d.Left, d.LeftCount)), false);
            SecondEditorView.Editor.SetComparisonLines(differences.SelectMany(d => Enumerable.Range(d.Right, d.RightCount)), true);
        }

        private void NextDifference(object sender, RoutedEventArgs e) => NavigateDifference(1);
        private void PreviousDifference(object sender, RoutedEventArgs e) => NavigateDifference(-1);

        private void NavigateDifference(int direction)
        {
            if (!splitOpen || splitTab == null) return;
            RebuildDifferences();
            if (differences.Count == 0) { Status.Text = "Files are identical."; return; }
            differenceIndex = (differenceIndex + direction + differences.Count) % differences.Count;
            var d = differences[differenceIndex];
            synchronizingScroll = true;
            try
            {
                EditorView.Editor.ScrollToLine(d.Left);
                SecondEditorView.Editor.ScrollToLine(d.Right);
                RememberSplitScroll();
            }
            finally
            {
                synchronizingScroll = false;
            }
            Status.Text = $"Difference {differenceIndex + 1} of {differences.Count}";
        }

        private void MergeRight(object sender, RoutedEventArgs e) => MergeDifference(true);
        private void MergeLeft(object sender, RoutedEventArgs e) => MergeDifference(false);

        private void MergeDifference(bool toRight)
        {
            if (!splitOpen || splitTab == null || differenceIndex < 0) return;
            RebuildDifferences();
            if (differenceIndex >= differences.Count) return;
            var d = differences[differenceIndex];
            var source = (toRight ? EditorView : SecondEditorView).Editor.Document;
            var target = (toRight ? SecondEditorView : EditorView).Editor.Document;
            int from = toRight ? d.Left : d.Right;
            int count = toRight ? d.LeftCount : d.RightCount;
            int at = toRight ? d.Right : d.Left;
            int remove = toRight ? d.RightCount : d.LeftCount;
            var lines = target.ToString().Split('\n').ToList();
            lines.RemoveRange(at, remove);
            lines.InsertRange(at, Enumerable.Range(from, count).Select(source.GetLine));
            target.Replace(0, target.Length, string.Join("\n", lines));
            differenceIndex--;
            NavigateDifference(1);
        }
    }
}
