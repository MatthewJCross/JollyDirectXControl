using System.Windows;

namespace Jolly2DEngine.Controls.JollyCodeWorkspace
{
    public partial class JollyCodeWorkspace
    {
        private void CommentCode(object sender, RoutedEventArgs e)
        {
            if (activeTab?.Hex == true)
            {
                return;
            }
            Editor.CommentSelection();
            Editor.Focus();
        }

        private void UncommentCode(object sender, RoutedEventArgs e)
        {
            if (activeTab?.Hex == true)
            {
                return;
            }
            Editor.UncommentSelection();
            Editor.Focus();
        }

        private void ShowFind(object sender, RoutedEventArgs e)
        {
            SearchPanel.Visibility = Visibility.Visible;
            SearchBox.Focus();
            SearchBox.SelectAll();
        }

        private void ShowReplace(object sender, RoutedEventArgs e)
        {
            SearchPanel.Visibility = Visibility.Visible;
            Replacement.Focus();
            Replacement.SelectAll();
        }

        private void ShowFilesSearch(object sender, RoutedEventArgs e)
        {
            SearchPanel.Visibility = Visibility.Visible;
            SearchBox.Focus();
            SearchBox.SelectAll();
        }

        private void ShowLine(object sender, RoutedEventArgs e)
        {
            SearchPanel.Visibility = Visibility.Visible;
            LineBox.Focus();
            LineBox.SelectAll();
        }

        private void HideSearch(object sender, RoutedEventArgs e)
        {
            SearchPanel.Visibility = Visibility.Collapsed;
            if (activeTab?.Hex == true) HexEditor.Focus();
            else Editor.Focus();
        }

        private void ToggleMinimap(object sender, RoutedEventArgs e)
        {
            Editor.ShowMinimap = !Editor.ShowMinimap;
        }

        private void SelectTextMode(object sender, RoutedEventArgs e)
        {
            if (activeTab?.Hex == true) ViewHex(sender, e);
        }

        private void SelectHexMode(object sender, RoutedEventArgs e)
        {
            if (activeTab?.Hex == false) ViewHex(sender, e);
        }
    }
}
