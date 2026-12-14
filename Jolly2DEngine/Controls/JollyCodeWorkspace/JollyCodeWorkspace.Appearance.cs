using MessageBox = System.Windows.MessageBox;
using MenuItem = System.Windows.Controls.MenuItem;
using System;
using System.IO;
using System.Text.Json;
using System.Windows;
using Jolly2DEngine.Controls.JollyCodeEditor;

namespace Jolly2DEngine.Controls.JollyCodeWorkspace
{
    public partial class JollyCodeWorkspace
    {
        private string AppearancePath => System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), SettingsKey, "appearance.json");

        private void LoadEditorAppearance()
        {
            try
            {
                if (File.Exists(AppearancePath) && JsonSerializer.Deserialize<EditorAppearance>(File.ReadAllText(AppearancePath)) is EditorAppearance appearance)
                {
                    EditorView.Editor.ApplyAppearance(appearance);
                    SecondEditorView.Editor.ApplyAppearance(appearance);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(ex);
            }
        }

        private void SaveEditorAppearance(EditorAppearance appearance)
        {
            EditorView.Editor.ApplyAppearance(appearance);
                    SecondEditorView.Editor.ApplyAppearance(appearance);
            try
            {
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(AppearancePath)!);
                File.WriteAllText(AppearancePath, JsonSerializer.Serialize(appearance, new JsonSerializerOptions { WriteIndented = true }));
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show(ex.Message, "Unable to save editor appearance");
            }
        }

        private void ToggleIndentationGuides(object sender, RoutedEventArgs e)
        {
            SaveEditorAppearance(Editor.Appearance with { ShowIndentationGuides = !Editor.ShowIndentationGuides });
        }

        private void ToggleAlternateLines(object sender, RoutedEventArgs e)
        {
            SaveEditorAppearance(Editor.Appearance with { AlternateLineBackgrounds = !Editor.AlternateLineBackgrounds });
        }

        private void ToggleActiveBlock(object sender, RoutedEventArgs e)
        {
            SaveEditorAppearance(Editor.Appearance with { HighlightActiveBlock = !Editor.HighlightActiveBlock });
        }

        private void ToggleCurrentLine(object sender, RoutedEventArgs e)
        {
            SaveEditorAppearance(Editor.Appearance with { HighlightCurrentLine = !Editor.HighlightCurrentLine });
        }

        private void SetGuideStyle(object sender, RoutedEventArgs e)
        {
            if (sender is System.Windows.Controls.MenuItem item && item.Tag is string style)
            {
                SaveEditorAppearance(Editor.Appearance with { GuideStyle = style });
            }
        }

        private void DefaultAppearance(object sender, RoutedEventArgs e)
        {
            SaveEditorAppearance(new EditorAppearance());
        }

        private void ContrastAppearance(object sender, RoutedEventArgs e)
        {
            SaveEditorAppearance(new EditorAppearance(Background: "#101010", Foreground: "#FFFFFF", Keyword: "#99CCFF", Comment: "#AADD99", Literal: "#FFCC99", Muted: "#BBBBBB", Selection: "#345B85", Current: "#303030"));
        }

        private void LargerFont(object sender, RoutedEventArgs e)
        {
            SaveEditorAppearance(Editor.Appearance with { FontSize = System.Math.Min(36, Editor.Appearance.FontSize + 1) });
        }

        private void SmallerFont(object sender, RoutedEventArgs e)
        {
            SaveEditorAppearance(Editor.Appearance with { FontSize = System.Math.Max(8, Editor.Appearance.FontSize - 1) });
        }
    }
}
