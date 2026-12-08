using System.Windows;
using LoLFocusGuard.Services;

namespace LoLFocusGuard.Views;

public partial class WhatsNewDialog : Window
{
    public WhatsNewDialog()
    {
        InitializeComponent();
        VersionBadgeText.Text = $"v{UpdateCheckService.GetCurrentVersionString()}";
    }

    private void OnGotItClick(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
        Close();
    }
}
