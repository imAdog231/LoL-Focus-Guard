using System.Windows;
using System.Windows.Input;
using LoLFocusGuard.Services;

namespace LoLFocusGuard.Views;

public partial class ChannelUnlockDialog : Window
{
    public AppChannel UnlockedChannel { get; private set; } = AppChannelService.CurrentChannel;

    public ChannelUnlockDialog()
    {
        InitializeComponent();
        SourceInitialized += (_, _) => ThemeService.ApplyWindowChrome(this);
        Loaded += (_, _) => PassphraseBox.Focus();
    }

    private void OnPassphraseKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            OnConfirmClick(sender, e);
        }
    }

    private void OnConfirmClick(object sender, RoutedEventArgs e)
    {
        if (AppChannelService.TryUnlockChannel(PassphraseBox.Text, out AppChannel unlocked))
        {
            UnlockedChannel = unlocked;
            DialogResult = true;
            Close();
            return;
        }

        ErrorText.Text = LocalizationService.Get("Str_ChannelUnlockInvalid");
        ErrorText.Visibility = Visibility.Visible;
        PassphraseBox.SelectAll();
        PassphraseBox.Focus();
    }
}
