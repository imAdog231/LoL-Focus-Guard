using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using LoLFocusGuard.Models;
using LoLFocusGuard.Services;
using Microsoft.Win32;

namespace LoLFocusGuard.Views;

public partial class MultiProfileTransferDialog : Window
{
    public sealed class SelectableProfileItem : INotifyPropertyChanged
    {
        private bool _isSelected = true;

        public string Id { get; init; } = string.Empty;
        public string Name { get; init; } = string.Empty;
        public string BadgeText { get; init; } = string.Empty;
        public Visibility BadgeVisibility => string.IsNullOrEmpty(BadgeText) ? Visibility.Collapsed : Visibility.Visible;
        public NamedProfile? LocalProfile { get; init; }
        public ExportedNamedProfile? ImportedProfile { get; init; }

        public bool IsSelected
        {
            get => _isSelected;
            set
            {
                if (_isSelected == value) return;
                _isSelected = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
    }

    private readonly bool _isImportMode;
    private readonly List<SelectableProfileItem> _items = new();

    public string? ExportedFilePath { get; private set; }
    public bool OpenLegacyModuleExportRequested { get; private set; }
    public IReadOnlyList<NamedProfile> SelectedExportProfiles =>
        _items.Where(i => i.IsSelected && i.LocalProfile != null).Select(i => i.LocalProfile!).ToList();
    public IReadOnlyList<ExportedNamedProfile> SelectedImportProfiles =>
        _items.Where(i => i.IsSelected && i.ImportedProfile != null).Select(i => i.ImportedProfile!).ToList();
    public ProfileImportConflictMode ConflictMode =>
        ConflictRenameRadio.IsChecked == true
            ? ProfileImportConflictMode.RenameNew
            : ProfileImportConflictMode.Overwrite;

    private MultiProfileTransferDialog(bool isImportMode)
    {
        InitializeComponent();
        SourceInitialized += (_, _) => ThemeService.ApplyWindowChrome(this);
        _isImportMode = isImportMode;
    }

    public static MultiProfileTransferDialog CreateExportDialog(AppSettings settings)
    {
        var dialog = new MultiProfileTransferDialog(isImportMode: false);
        dialog.Title = LocalizationService.Get("Str_ProfileTransferExportTitle");
        dialog.DialogTitleText.Text = LocalizationService.Get("Str_ProfileTransferExportTitle");
        dialog.DialogDescText.Text = LocalizationService.Get("Str_ProfileTransferExportDesc");
        dialog.ConfirmButton.Content = LocalizationService.Get("Str_ProfileExportSelectedBtn");
        dialog.LegacyExportButton.Visibility = Visibility.Visible;

        string activeBadge = LocalizationService.Get("Str_ProfileActiveBadge");
        foreach (NamedProfile p in settings.Profiles)
        {
            bool isActive = string.Equals(p.Id, settings.ActiveProfileId, StringComparison.Ordinal);
            dialog._items.Add(new SelectableProfileItem
            {
                Id = p.Id,
                Name = p.Name,
                BadgeText = isActive ? activeBadge : string.Empty,
                LocalProfile = p,
                IsSelected = true
            });
        }

        dialog.ProfileItemsControl.ItemsSource = dialog._items;
        return dialog;
    }

    public static MultiProfileTransferDialog CreateImportDialog(
        AppSettings settings,
        MultiProfileTransferBundle bundle,
        string sourceFileName)
    {
        var dialog = new MultiProfileTransferDialog(isImportMode: true);
        dialog.Title = LocalizationService.Get("Str_ProfileTransferImportTitle");
        dialog.DialogTitleText.Text = LocalizationService.Get("Str_ProfileTransferImportTitle");
        dialog.DialogDescText.Text = LocalizationService.Format("Str_ProfileTransferImportDesc", sourceFileName);
        dialog.ConfirmButton.Content = LocalizationService.Get("Str_ProfileImportSelectedBtn");
        dialog.ConflictModePanel.Visibility = Visibility.Visible;

        string existsBadge = LocalizationService.Get("Str_ProfileExistsBadge");
        foreach (ExportedNamedProfile p in bundle.Profiles)
        {
            bool exists = settings.Profiles.Exists(local =>
                string.Equals(local.Name.Trim(), p.Name.Trim(), StringComparison.OrdinalIgnoreCase));
            dialog._items.Add(new SelectableProfileItem
            {
                Name = p.Name,
                BadgeText = exists ? existsBadge : string.Empty,
                ImportedProfile = p,
                IsSelected = true
            });
        }

        dialog.ProfileItemsControl.ItemsSource = dialog._items;
        return dialog;
    }

    private void OnSelectAllClick(object sender, RoutedEventArgs e)
    {
        foreach (SelectableProfileItem item in _items)
            item.IsSelected = true;
    }

    private void OnDeselectAllClick(object sender, RoutedEventArgs e)
    {
        foreach (SelectableProfileItem item in _items)
            item.IsSelected = false;
    }

    private void OnLegacyExportClick(object sender, RoutedEventArgs e)
    {
        OpenLegacyModuleExportRequested = true;
        DialogResult = false;
        Close();
    }

    private void OnConfirmClick(object sender, RoutedEventArgs e)
    {
        if (_isImportMode)
        {
            if (SelectedImportProfiles.Count == 0)
                return;

            DialogResult = true;
            Close();
            return;
        }

        IReadOnlyList<NamedProfile> selected = SelectedExportProfiles;
        if (selected.Count == 0)
            return;

        var saveDialog = new SaveFileDialog
        {
            Title = LocalizationService.Get("Str_ProfileTransferExportTitle"),
            Filter = "JSON Profile (*.json)|*.json|All files (*.*)|*.*",
            DefaultExt = ".json",
            FileName = $"LoL-AFK2Ready-Profiles-{DateTime.Now:yyyyMMdd}.json"
        };

        if (saveDialog.ShowDialog(this) != true)
            return;

        SettingsService.SaveMultiProfileBundle(saveDialog.FileName, selected);
        ExportedFilePath = saveDialog.FileName;
        DialogResult = true;
        Close();
    }

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
