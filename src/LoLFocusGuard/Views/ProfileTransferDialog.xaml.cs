using System;
using System.Windows;
using System.Windows.Controls;
using LoLFocusGuard.Models;
using LoLFocusGuard.Services;
using Microsoft.Win32;

namespace LoLFocusGuard.Views;

public partial class ProfileTransferDialog : Window
{
    private readonly bool _isImportMode;
    private readonly AppSettings _currentSettings;
    private readonly ConfigTransferBundle? _importBundle;
    private readonly ConfigModules _availableModules;

    public ConfigModules SelectedModules { get; private set; }
    public ListConflictStrategy ConflictStrategy =>
        MergeRadio.IsChecked == true ? ListConflictStrategy.Merge : ListConflictStrategy.Overwrite;
    public string? ExportedFilePath { get; private set; }

    private ProfileTransferDialog(
        bool isImportMode,
        AppSettings currentSettings,
        ConfigModules initialSelection,
        ConfigTransferBundle? importBundle,
        ConfigModules availableModules,
        string? sourceFileName)
    {
        InitializeComponent();
        SourceInitialized += (_, _) => ThemeService.ApplyWindowChrome(this);

        _isImportMode = isImportMode;
        _currentSettings = currentSettings ?? throw new ArgumentNullException(nameof(currentSettings));
        _importBundle = importBundle;
        _availableModules = availableModules;

        if (_isImportMode)
        {
            ConfigureImportMode(sourceFileName ?? string.Empty);
        }
        else
        {
            ConfigureExportMode(initialSelection);
        }

        UpdateConfirmButtonState();
    }

    public static ProfileTransferDialog CreateExportDialog(
        AppSettings currentSettings,
        ConfigModules initialSelection = ConfigModules.All)
    {
        return new ProfileTransferDialog(
            isImportMode: false,
            currentSettings: currentSettings,
            initialSelection: initialSelection,
            importBundle: null,
            availableModules: ConfigModules.All,
            sourceFileName: null);
    }

    public static ProfileTransferDialog CreateImportDialog(
        AppSettings currentSettings,
        ConfigTransferBundle bundle,
        ConfigModules availableModules,
        string sourceFileName)
    {
        return new ProfileTransferDialog(
            isImportMode: true,
            currentSettings: currentSettings,
            initialSelection: availableModules,
            importBundle: bundle,
            availableModules: availableModules,
            sourceFileName: sourceFileName);
    }

    private void ConfigureExportMode(ConfigModules initialSelection)
    {
        Title = LocalizationService.Get("Str_TransferExportTitle");
        DialogTitleText.Text = LocalizationService.Get("Str_TransferExportTitle");
        DialogSubtitleText.Text = LocalizationService.Get("Str_TransferExportSubtitle");
        ConfirmButton.Content = LocalizationService.Get("Str_TransferExportAction");

        SourceInfoBorder.Visibility = Visibility.Collapsed;
        ConflictPanel.Visibility = Visibility.Collapsed;

        ChkFocusQueue.IsChecked = initialSelection.HasFlag(ConfigModules.FocusQueue);
        ChkAramWishlist.IsChecked = initialSelection.HasFlag(ConfigModules.AramWishlist);
        ChkSpellRules.IsChecked = initialSelection.HasFlag(ConfigModules.SpellRules);
        ChkQuickChat.IsChecked = initialSelection.HasFlag(ConfigModules.QuickChat);
        ChkAppearanceSystem.IsChecked = initialSelection.HasFlag(ConfigModules.AppearanceSystem);

        BadgeAramText.Text = LocalizationService.Format(
            "Str_TransferCountChampions",
            _currentSettings.AramWishlistChampionIds?.Count ?? 0);
        BadgeSpellsText.Text = LocalizationService.Format(
            "Str_TransferCountRules",
            _currentSettings.ChampionSpellRules?.Count ?? 0);
        BadgeQuickChatText.Text = LocalizationService.Format(
            "Str_TransferCountRules",
            _currentSettings.QuickChatRules?.Count ?? 0);
    }

    private void ConfigureImportMode(string sourceFileName)
    {
        Title = LocalizationService.Get("Str_TransferImportTitle");
        DialogTitleText.Text = LocalizationService.Get("Str_TransferImportTitle");
        DialogSubtitleText.Text = LocalizationService.Get("Str_TransferImportSubtitle");
        ConfirmButton.Content = LocalizationService.Get("Str_TransferImportAction");

        SourceInfoBorder.Visibility = Visibility.Visible;
        ConflictPanel.Visibility = Visibility.Visible;

        SourceFileText.Text = LocalizationService.Format("Str_TransferSourceFile", sourceFileName);
        if (_importBundle != null && _importBundle.ExportedAtUtc != default)
        {
            string localTime = _importBundle.ExportedAtUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm");
            SourceTimeText.Text = LocalizationService.Format("Str_TransferExportedAt", localTime);
        }
        else
        {
            SourceTimeText.Text = string.Empty;
        }

        string missingText = LocalizationService.Get("Str_TransferNotIncluded");

        SetupImportModuleRow(
            ChkFocusQueue,
            RowFocusQueue,
            _availableModules.HasFlag(ConfigModules.FocusQueue),
            BadgeFocusBorder,
            BadgeFocusText,
            null,
            missingText);

        SetupImportModuleRow(
            ChkAramWishlist,
            RowAramWishlist,
            _availableModules.HasFlag(ConfigModules.AramWishlist),
            BadgeAramBorder,
            BadgeAramText,
            LocalizationService.Format(
                "Str_TransferCountChampions",
                _importBundle?.AramWishlist?.AramWishlistChampionIds?.Count ?? 0),
            missingText);

        SetupImportModuleRow(
            ChkSpellRules,
            RowSpellRules,
            _availableModules.HasFlag(ConfigModules.SpellRules),
            BadgeSpellsBorder,
            BadgeSpellsText,
            LocalizationService.Format(
                "Str_TransferCountRules",
                _importBundle?.SpellRules?.ChampionSpellRules?.Count ?? 0),
            missingText);

        SetupImportModuleRow(
            ChkQuickChat,
            RowQuickChat,
            _availableModules.HasFlag(ConfigModules.QuickChat),
            BadgeQuickChatBorder,
            BadgeQuickChatText,
            LocalizationService.Format(
                "Str_TransferCountRules",
                _importBundle?.QuickChat?.QuickChatRules?.Count ?? 0),
            missingText);

        SetupImportModuleRow(
            ChkAppearanceSystem,
            RowAppearanceSystem,
            _availableModules.HasFlag(ConfigModules.AppearanceSystem),
            BadgeSystemBorder,
            BadgeSystemText,
            null,
            missingText);
    }

    private static void SetupImportModuleRow(
        CheckBox checkBox,
        UIElement row,
        bool isAvailable,
        Border badgeBorder,
        TextBlock badgeText,
        string? availableBadgeText,
        string missingBadgeText)
    {
        checkBox.IsEnabled = isAvailable;
        checkBox.IsChecked = isAvailable;
        row.Opacity = isAvailable ? 1.0 : 0.45;

        if (isAvailable)
        {
            if (!string.IsNullOrEmpty(availableBadgeText))
            {
                badgeText.Text = availableBadgeText;
                badgeBorder.Visibility = Visibility.Visible;
            }
            else
            {
                badgeBorder.Visibility = Visibility.Collapsed;
            }
        }
        else
        {
            badgeText.Text = missingBadgeText;
            badgeText.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
            badgeBorder.Visibility = Visibility.Visible;
        }
    }

    private ConfigModules GetCheckedModules()
    {
        ConfigModules modules = ConfigModules.None;
        if (ChkFocusQueue.IsEnabled && ChkFocusQueue.IsChecked == true) modules |= ConfigModules.FocusQueue;
        if (ChkAramWishlist.IsEnabled && ChkAramWishlist.IsChecked == true) modules |= ConfigModules.AramWishlist;
        if (ChkSpellRules.IsEnabled && ChkSpellRules.IsChecked == true) modules |= ConfigModules.SpellRules;
        if (ChkQuickChat.IsEnabled && ChkQuickChat.IsChecked == true) modules |= ConfigModules.QuickChat;
        if (ChkAppearanceSystem.IsEnabled && ChkAppearanceSystem.IsChecked == true) modules |= ConfigModules.AppearanceSystem;
        return modules;
    }

    private void UpdateConfirmButtonState()
    {
        if (ConfirmButton == null) return;
        bool anySelected = GetCheckedModules() != ConfigModules.None;
        ConfirmButton.IsEnabled = anySelected;
        ConfirmButton.Opacity = anySelected ? 1.0 : 0.45;
    }

    private void OnModuleCheckChanged(object sender, RoutedEventArgs e)
    {
        UpdateConfirmButtonState();
    }

    private void OnSelectAllClick(object sender, RoutedEventArgs e)
    {
        SetAllEnabledCheckBoxes(true);
    }

    private void OnDeselectAllClick(object sender, RoutedEventArgs e)
    {
        SetAllEnabledCheckBoxes(false);
    }

    private void SetAllEnabledCheckBoxes(bool isChecked)
    {
        CheckBox[] boxes = { ChkFocusQueue, ChkAramWishlist, ChkSpellRules, ChkQuickChat, ChkAppearanceSystem };
        foreach (CheckBox box in boxes)
        {
            if (box.IsEnabled)
            {
                box.IsChecked = isChecked;
            }
        }
        UpdateConfirmButtonState();
    }

    private void OnConfirmClick(object sender, RoutedEventArgs e)
    {
        ConfigModules selected = GetCheckedModules();
        if (selected == ConfigModules.None) return;

        if (_isImportMode)
        {
            SelectedModules = selected;
            DialogResult = true;
            return;
        }

        var saveDialog = new SaveFileDialog
        {
            Title = LocalizationService.Get("Str_TransferExportTitle"),
            Filter = "JSON Profile (*.json)|*.json|All files (*.*)|*.*",
            DefaultExt = ".json",
            FileName = ConfigTransferService.GetDefaultExportFileName()
        };

        if (saveDialog.ShowDialog(this) != true)
            return;

        try
        {
            ConfigTransferService.ExportToFile(
                saveDialog.FileName,
                _currentSettings,
                selected,
                UpdateCheckService.GetCurrentVersionString());

            SelectedModules = selected;
            ExportedFilePath = saveDialog.FileName;
            DialogResult = true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                this,
                LocalizationService.Format("Str_TransferExportFailedBody", ex.Message),
                LocalizationService.Get("Str_TransferErrorTitle"),
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }
}
