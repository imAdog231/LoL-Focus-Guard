using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using LoLFocusGuard.Models;
using LoLFocusGuard.Services;

namespace LoLFocusGuard.Views;

public partial class ChampionPickerDialog : Window
{
    private sealed class ChampionTileItem
    {
        public ChampionInfo Champion { get; init; } = new();
        public string Name => Champion.Name;
        public string Initials => string.IsNullOrWhiteSpace(Champion.Name)
            ? "?"
            : Champion.Name[..1].ToUpperInvariant();
        public ImageSource? Icon { get; init; }
    }

    private readonly GameDataService _gameDataService;
    private readonly IReadOnlyList<ChampionInfo> _allChampions;
    private readonly HashSet<int> _priorityChampionIds;
    private string _selectedRole = "all";

    public ChampionInfo? SelectedChampion { get; private set; }

    public ChampionPickerDialog(GameDataService gameDataService, IReadOnlyList<int>? priorityChampionIds = null)
    {
        InitializeComponent();
        SourceInitialized += (_, _) => ThemeService.ApplyWindowChrome(this);
        _gameDataService = gameDataService;
        _allChampions = _gameDataService.GetChampions();
        _priorityChampionIds = priorityChampionIds != null
            ? new HashSet<int>(priorityChampionIds)
            : new HashSet<int>();

        Loaded += (_, _) => SearchBox.Focus();
        ApplyFilter();
    }

    private void OnSearchTextChanged(object sender, TextChangedEventArgs e)
    {
        SearchPlaceholder.Visibility = string.IsNullOrEmpty(SearchBox.Text)
            ? Visibility.Visible
            : Visibility.Collapsed;
        ApplyFilter();
    }

    private void OnRoleChecked(object sender, RoutedEventArgs e)
    {
        if (ChampionGrid == null) return;
        if (sender is RadioButton rb && rb.Tag is string role)
        {
            _selectedRole = role;
            ApplyFilter();
        }
    }

    private void ApplyFilter()
    {
        string query = (SearchBox?.Text ?? string.Empty).Trim();

        IEnumerable<ChampionInfo> filtered = _allChampions;

        if (!string.Equals(_selectedRole, "all", StringComparison.OrdinalIgnoreCase))
        {
            filtered = filtered.Where(c => c.Roles.Any(r =>
                string.Equals(r, _selectedRole, StringComparison.OrdinalIgnoreCase)));
        }

        if (!string.IsNullOrEmpty(query))
        {
            filtered = filtered.Where(c =>
                c.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                c.Alias.Contains(query, StringComparison.OrdinalIgnoreCase));
        }

        if (_priorityChampionIds.Count > 0)
        {
            filtered = filtered.OrderByDescending(c => _priorityChampionIds.Contains(c.Id));
        }

        List<ChampionTileItem> tiles = filtered
            .Select(c => new ChampionTileItem
            {
                Champion = c,
                Icon = _gameDataService.GetChampionIcon(c.Id)
            })
            .ToList();

        ChampionGrid.ItemsSource = tiles;
        EmptyStateText.Visibility = tiles.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnChampionTileClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is ChampionInfo champ)
        {
            SelectedChampion = champ;
            DialogResult = true;
            Close();
        }
    }

    private void OnCloseClick(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
