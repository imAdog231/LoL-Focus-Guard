using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using LoLFocusGuard.Models;
using LoLFocusGuard.Services;

namespace LoLFocusGuard.Views;

public partial class ChampionPickerDialog : Window
{
    private sealed class ChampionTileItem : INotifyPropertyChanged
    {
        private bool _isSelected;

        public ChampionInfo Champion { get; init; } = new();
        public string Name => Champion.Name;
        public string Initials => string.IsNullOrWhiteSpace(Champion.Name)
            ? "?"
            : Champion.Name[..1].ToUpperInvariant();
        public ImageSource? Icon { get; init; }
        public bool IsAlreadyAdded { get; init; }

        public bool IsSelected
        {
            get => _isSelected;
            set
            {
                if (_isSelected == value) return;
                _isSelected = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SelectedBadgeVisibility)));
            }
        }

        public Visibility SelectedBadgeVisibility => _isSelected ? Visibility.Visible : Visibility.Collapsed;

        public event PropertyChangedEventHandler? PropertyChanged;
    }

    private readonly GameDataService _gameDataService;
    private readonly IReadOnlyList<ChampionInfo> _allChampions;
    private readonly HashSet<int> _priorityChampionIds;
    private readonly HashSet<int> _existingChampionIds;
    private readonly bool _multiSelect;
    private readonly int? _maxSelectionCount;
    private readonly List<ChampionInfo> _selectedChampionsInOrder = new();
    private readonly HashSet<int> _selectedChampionIds = new();
    private readonly List<ChampionTileItem> _currentTiles = new();
    private string _selectedRole = "all";
    private int _lastClickedTileIndex = -1;

    public ChampionInfo? SelectedChampion { get; private set; }
    public IReadOnlyList<ChampionInfo> SelectedChampions => _selectedChampionsInOrder;

    public ChampionPickerDialog(
        GameDataService gameDataService,
        IReadOnlyList<int>? priorityChampionIds = null,
        bool multiSelect = false,
        IEnumerable<int>? existingChampionIds = null,
        int? maxSelectionCount = null)
    {
        InitializeComponent();
        SourceInitialized += (_, _) => ThemeService.ApplyWindowChrome(this);
        _gameDataService = gameDataService;
        _allChampions = _gameDataService.GetChampions();
        _priorityChampionIds = priorityChampionIds != null
            ? new HashSet<int>(priorityChampionIds)
            : new HashSet<int>();
        _multiSelect = multiSelect;
        _existingChampionIds = existingChampionIds != null
            ? new HashSet<int>(existingChampionIds)
            : new HashSet<int>();
        _maxSelectionCount = maxSelectionCount;

        if (_multiSelect)
        {
            MultiSelectFooter.Visibility = Visibility.Visible;
            RefreshMultiSelectFooter();
        }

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

        _currentTiles.Clear();
        foreach (ChampionInfo c in filtered)
        {
            _currentTiles.Add(new ChampionTileItem
            {
                Champion = c,
                Icon = _gameDataService.GetChampionIcon(c.Id),
                IsAlreadyAdded = _existingChampionIds.Contains(c.Id),
                IsSelected = _selectedChampionIds.Contains(c.Id)
            });
        }

        _lastClickedTileIndex = -1;
        ChampionGrid.ItemsSource = null;
        ChampionGrid.ItemsSource = _currentTiles;
        EmptyStateText.Visibility = _currentTiles.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        RefreshMultiSelectFooter();
    }

    private void OnChampionTileClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not ChampionTileItem tile)
            return;

        if (tile.IsAlreadyAdded)
        {
            if (_multiSelect)
            {
                SelectionStatusText.Text = LocalizationService.Get("Str_ChampAlreadyInListHint");
            }
            return;
        }

        if (!_multiSelect)
        {
            SelectedChampion = tile.Champion;
            DialogResult = true;
            Close();
            return;
        }

        int clickedIndex = _currentTiles.IndexOf(tile);
        bool shiftHeld = (System.Windows.Input.Keyboard.Modifiers & System.Windows.Input.ModifierKeys.Shift) != 0;

        if (shiftHeld && _lastClickedTileIndex >= 0 && clickedIndex >= 0)
        {
            int start = Math.Min(_lastClickedTileIndex, clickedIndex);
            int end = Math.Max(_lastClickedTileIndex, clickedIndex);
            for (int i = start; i <= end; i++)
            {
                ChampionTileItem rangeTile = _currentTiles[i];
                if (rangeTile.IsAlreadyAdded || _selectedChampionIds.Contains(rangeTile.Champion.Id))
                    continue;
                if (_maxSelectionCount.HasValue && _selectedChampionsInOrder.Count >= _maxSelectionCount.Value)
                    break;

                _selectedChampionIds.Add(rangeTile.Champion.Id);
                _selectedChampionsInOrder.Add(rangeTile.Champion);
                rangeTile.IsSelected = true;
            }
            _lastClickedTileIndex = clickedIndex;
            RefreshMultiSelectFooter();
            return;
        }

        int champId = tile.Champion.Id;
        if (_selectedChampionIds.Contains(champId))
        {
            _selectedChampionIds.Remove(champId);
            _selectedChampionsInOrder.RemoveAll(c => c.Id == champId);
            tile.IsSelected = false;
        }
        else
        {
            if (_maxSelectionCount.HasValue && _selectedChampionsInOrder.Count >= _maxSelectionCount.Value)
            {
                RefreshMultiSelectFooter();
                return;
            }

            _selectedChampionIds.Add(champId);
            _selectedChampionsInOrder.Add(tile.Champion);
            tile.IsSelected = true;
        }

        _lastClickedTileIndex = clickedIndex;
        RefreshMultiSelectFooter();
    }

    private void RefreshMultiSelectFooter()
    {
        if (!_multiSelect) return;

        int count = _selectedChampionsInOrder.Count;
        SelectionStatusText.Text = _maxSelectionCount.HasValue
            ? LocalizationService.Format("Str_PickerSelectedCountMax", count, _maxSelectionCount.Value)
            : LocalizationService.Format("Str_PickerSelectedCount", count);

        bool canSelectMore = !_maxSelectionCount.HasValue || count < _maxSelectionCount.Value;
        bool hasUnselectedVisible = canSelectMore && _currentTiles.Any(t =>
            !t.IsAlreadyAdded && !_selectedChampionIds.Contains(t.Champion.Id));
        SelectAllButton.IsEnabled = hasUnselectedVisible;
        ClearSelectionButton.IsEnabled = count > 0;
        ConfirmAddButton.IsEnabled = count > 0;
        ConfirmAddButton.Content = count > 0
            ? LocalizationService.Format("Str_AddSelectedWithCount", count)
            : LocalizationService.Get("Str_AddSelected");
    }

    private void OnSelectAllClick(object sender, RoutedEventArgs e)
    {
        if (!_multiSelect) return;

        foreach (ChampionTileItem tile in _currentTiles)
        {
            if (tile.IsAlreadyAdded || _selectedChampionIds.Contains(tile.Champion.Id))
                continue;
            if (_maxSelectionCount.HasValue && _selectedChampionsInOrder.Count >= _maxSelectionCount.Value)
                break;

            _selectedChampionIds.Add(tile.Champion.Id);
            _selectedChampionsInOrder.Add(tile.Champion);
            tile.IsSelected = true;
        }

        RefreshMultiSelectFooter();
    }

    private void OnClearSelectionClick(object sender, RoutedEventArgs e)
    {
        _selectedChampionIds.Clear();
        _selectedChampionsInOrder.Clear();
        _lastClickedTileIndex = -1;
        foreach (ChampionTileItem tile in _currentTiles)
        {
            tile.IsSelected = false;
        }
        RefreshMultiSelectFooter();
    }

    private void OnConfirmMultiSelectClick(object sender, RoutedEventArgs e)
    {
        if (_selectedChampionsInOrder.Count == 0) return;
        SelectedChampion = _selectedChampionsInOrder[0];
        DialogResult = true;
        Close();
    }

    private void OnCloseClick(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
