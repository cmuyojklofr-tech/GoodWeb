using System.Windows;

namespace GoodWeb.App;

public partial class TextPromptDialog : Window
{
    public TextPromptDialog(string title, string prompt, string defaultValue)
    {
        InitializeComponent();
        LabelTitle.Text = title;
        LabelPrompt.Text = prompt;
        ValueTextBox.Text = defaultValue;
        ValueTextBox.SelectAll();
        ValueTextBox.Focus();
    }

    public string Value => ValueTextBox.Text;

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
