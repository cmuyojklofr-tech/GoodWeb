using System.Windows;

namespace GoodWeb.App;

public partial class AddSiteDialog : Window
{
    public AddSiteDialog()
    {
        InitializeComponent();
    }

    public string SiteName => NameTextBox.Text.Trim();

    public string SiteUrl => UrlTextBox.Text.Trim();

    public string WorkspaceId => WorkspaceTextBox.Text.Trim();

    private void ConfirmButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
        Close();
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
