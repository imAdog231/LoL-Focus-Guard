using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Security.Principal;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using LoLFocusGuard.Helpers;
using LoLFocusGuard.Models;
using LoLFocusGuard.Services;

namespace LoLFocusGuard;

public partial class MainWindow : Window
{
    private const int MaxLogEntries = 200;

    private sealed class WishlistItemView
    {
        public int ChampionId { get; init; }
        public string DisplayText { get; init; } = string.Empty;
    }

    private sealed class SpellRuleItemView
    {
        public ChampionSpellRule Rule { get; init; } = new();
        public string DisplayText { get; init; } = string.Empty;
    }

    private readonly ObservableCollection<LogEntry> _logs = new();
    private readonly SettingsService _settingsService = new();
    private readonly AppSettings _settings;
    private readonly GameDataService _gameDataService;
    private readonly ChampSelectService _champSelectService;
    private readonly FocusGuardService _focusGuard;
    private readonly LcuService _lcuService;
    private readonly GameProcessMonitor _gameMonitor;
    private readonly TrayService _trayService;
    private readonly DispatcherTimer _postGameCountdownTimer;
    private readonly bool _isAdminMode;

    private DateTime _postGameExemptUntilUtc = DateTime.MinValue;
    private bool _wasPostGameExemptActive;
    private bool _lolDetected;
    private bool _lcuConnected;
    private int _lcuPort;
    private string _lcuPhase = string.Empty;
    private bool _isInitializing = true;
    private bool _isExiting;

    public MainWindow()
    {
        InitializeComponent();

        _isAdminMode = IsRunningAsAdministrator();
        Icon = IconGenerator.CreateWindowIcon();
        LogListBox.ItemsSource = _logs;

        _settings = _settingsService.Load();
        _settings.PostGameExemptionDurationSeconds = Math.Clamp(_settings.PostGameExemptionDurationSeconds, 5, 120);

        string activeLang = LocalizationService.NormalizeLanguage(_settings.Language);
        LocalizationService.ApplyLanguage(activeLang);
        if (string.IsNullOrEmpty(_settings.Language))
        {
            _settings.Language = activeLang;
            _settingsService.Save(_settings);
        }

        SelectLanguageInCombo(activeLang);
        ApplyPrivilegeBadge();

        FocusGuardToggle.IsChecked = _settings.FocusGuardEnabled;
        AutoAcceptToggle.IsChecked = _settings.AutoAcceptEnabled;
        DelaySlider.Value = Math.Clamp(_settings.AutoAcceptDelaySeconds, 0.0, 5.0);
        DelayValueText.Text = $"{DelaySlider.Value:0.0}s";
        PostGameToggle.IsChecked = _settings.PostGameExemptionEnabled;
        PostGameDurationSlider.Value = _settings.PostGameExemptionDurationSeconds;
        PostGameDurationText.Text = $"{_settings.PostGameExemptionDurationSeconds}s";
        MinimizeToTrayToggle.IsChecked = _settings.MinimizeToTrayOnClose;
        AramSniperToggle.IsChecked = _settings.AramBenchSniperEnabled;
        AutoSpellsToggle.IsChecked = _settings.AutoSummonerSpellsEnabled;

        _gameDataService = new GameDataService();
        _gameDataService.LogEmitted += OnLogReceived;
        _gameDataService.GameDataUpdated += () => Dispatcher.BeginInvoke(RefreshGameDataPickers);

        _champSelectService = new ChampSelectService(_gameDataService);
        _champSelectService.LogEmitted += OnLogReceived;
        _champSelectService.UpdateSettings(_settings);

        _lcuService = new LcuService(_gameDataService, _champSelectService)
        {
            AutoAcceptEnabled = _settings.AutoAcceptEnabled,
            AutoAcceptDelaySeconds = _settings.AutoAcceptDelaySeconds
        };
        _lcuService.LogEmitted += OnLogReceived;
        _lcuService.ConnectionStateChanged += OnLcuConnectionChanged;
        _lcuService.PostGamePhaseEntered += phase =>
            Dispatcher.BeginInvoke(() => ActivatePostGameExemption($"LCU [{phase}]"));

        _gameMonitor = new GameProcessMonitor(Dispatcher);
        _gameMonitor.GameProcessExited += () =>
            ActivatePostGameExemption("League of Legends.exe exited");

        _focusGuard = new FocusGuardService(Dispatcher)
        {
            IsEnabled = _settings.FocusGuardEnabled,
            IsPostGameExempt = () =>
                _settings.PostGameExemptionEnabled &&
                DateTime.UtcNow < _postGameExemptUntilUtc
        };
        _focusGuard.LogEmitted += OnLogReceived;
        _focusGuard.LolClientStatusChanged += OnLolClientStatusChanged;

        _postGameCountdownTimer = new DispatcherTimer(DispatcherPriority.Background, Dispatcher)
        {
            Interval = TimeSpan.FromMilliseconds(500)
        };
        _postGameCountdownTimer.Tick += (_, _) => UpdatePostGameCountdownUi();
        _postGameCountdownTimer.Start();

        _trayService = new TrayService(_isAdminMode);
        _trayService.UpdateMenuState(_settings.FocusGuardEnabled, _settings.AutoAcceptEnabled);
        _trayService.ShowWindowRequested += () => Dispatcher.Invoke(RestoreFromTray);
        _trayService.ToggleFocusGuardRequested += () => Dispatcher.Invoke(() =>
        {
            FocusGuardToggle.IsChecked = !(FocusGuardToggle.IsChecked ?? false);
        });
        _trayService.ToggleAutoAcceptRequested += () => Dispatcher.Invoke(() =>
        {
            AutoAcceptToggle.IsChecked = !(AutoAcceptToggle.IsChecked ?? false);
        });
        _trayService.ExitRequested += () => Dispatcher.Invoke(ExitApplication);

        RefreshGameDataPickers();
        RefreshSidebarSummary();
        RefreshConnectionStatusTexts();

        _isInitializing = false;

        AppendLog(new LogEntry(
            _isAdminMode ? LogCategory.Info : LogCategory.Warn,
            LocalizationService.Get(_isAdminMode ? "Log_AdminStart" : "Log_StandardStart")));

        _focusGuard.Start();
        _gameMonitor.Start();
        _lcuService.Start();

        if (App.StartMinimized)
        {
            ShowInTaskbar = false;
            WindowState = WindowState.Minimized;
            Loaded += (_, _) => Hide();
        }
    }

    private void SelectLanguageInCombo(string langCode)
    {
        foreach (object item in LanguageComboBox.Items)
        {
            if (item is ComboBoxItem cbi &&
                string.Equals(cbi.Tag?.ToString(), langCode, StringComparison.OrdinalIgnoreCase))
            {
                LanguageComboBox.SelectedItem = cbi;
                return;
            }
        }
        LanguageComboBox.SelectedIndex = 0;
    }

    private void OnLanguageSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing) return;
        if (LanguageComboBox.SelectedItem is not ComboBoxItem cbi) return;

        string langCode = cbi.Tag?.ToString() ?? LocalizationService.English;
        LocalizationService.ApplyLanguage(langCode);

        _settings.Language = LocalizationService.CurrentLanguage;
        _settingsService.Save(_settings);

        ApplyPrivilegeBadge();
        RefreshConnectionStatusTexts();
        RefreshSidebarSummary();
        RefreshGameDataPickers();
        UpdatePostGameCountdownUi();
        _trayService.RefreshLocalization();
    }

    private static bool IsRunningAsAdministrator()
    {
        try
        {
            using WindowsIdentity identity = WindowsIdentity.GetCurrent();
            WindowsPrincipal principal = new(identity);
            return principal.IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }

    private void ApplyPrivilegeBadge()
    {
        string modeText = LocalizationService.Get(_isAdminMode ? "Str_ModeAdmin" : "Str_ModeStandard");
        Title = $"LoL Focus Guard ({modeText})";
        ModeBadgeText.Text = modeText;

        if (_isAdminMode)
        {
            ModeBadge.Background = new SolidColorBrush(Color.FromRgb(40, 34, 20));
            ModeBadge.BorderBrush = new SolidColorBrush(Color.FromRgb(200, 155, 60));
            ModeBadgeText.Foreground = new SolidColorBrush(Color.FromRgb(240, 198, 101));
        }
        else
        {
            ModeBadge.Background = new SolidColorBrush(Color.FromRgb(30, 41, 59));
            ModeBadge.BorderBrush = new SolidColorBrush(Color.FromRgb(59, 130, 246));
            ModeBadgeText.Foreground = new SolidColorBrush(Color.FromRgb(147, 197, 253));
        }
    }

    private void OnNavTabChanged(object sender, RoutedEventArgs e)
    {
        if (FocusTabPanel == null || AramTabPanel == null || LogTabPanel == null) return;

        FocusTabPanel.Visibility = NavFocusTab.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        AramTabPanel.Visibility = NavAramTab.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        LogTabPanel.Visibility = NavLogTab.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
    }

    private void RefreshSidebarSummary()
    {
        string on = LocalizationService.Get("Str_On");
        string off = LocalizationService.Get("Str_Off");

        SidebarFocusSummary.Text = LocalizationService.Format("Str_SummaryFocus", _settings.FocusGuardEnabled ? on : off);
        SidebarQueueSummary.Text = LocalizationService.Format("Str_SummaryQueue", _settings.AutoAcceptEnabled ? on : off);
        SidebarAramSummary.Text = LocalizationService.Format("Str_SummaryAram", _settings.AramBenchSniperEnabled ? on : off);
        SidebarSpellSummary.Text = LocalizationService.Format("Str_SummarySpell", _settings.AutoSummonerSpellsEnabled ? on : off);
    }

    private void ActivatePostGameExemption(string trigger)
    {
        if (!_settings.PostGameExemptionEnabled) return;

        int duration = Math.Clamp(_settings.PostGameExemptionDurationSeconds, 5, 120);
        _postGameExemptUntilUtc = DateTime.UtcNow.AddSeconds(duration);
        _wasPostGameExemptActive = true;

        AppendLog(new LogEntry(LogCategory.Lcu, LocalizationService.Format("Log_PostGameActivated", duration, trigger)));
        UpdatePostGameCountdownUi();
    }

    private void UpdatePostGameCountdownUi()
    {
        if (_settings.PostGameExemptionEnabled && DateTime.UtcNow < _postGameExemptUntilUtc)
        {
            int remaining = (int)Math.Ceiling((_postGameExemptUntilUtc - DateTime.UtcNow).TotalSeconds);
            PostGameCountdownBadge.Visibility = Visibility.Visible;
            PostGameCountdownText.Text = LocalizationService.Format("Str_PostGameCountdown", remaining);
        }
        else
        {
            PostGameCountdownBadge.Visibility = Visibility.Collapsed;
            if (_wasPostGameExemptActive)
            {
                _wasPostGameExemptActive = false;
                AppendLog(new LogEntry(LogCategory.Info, LocalizationService.Get("Log_PostGameEnded")));
            }
        }
    }

    private void RefreshGameDataPickers()
    {
        IReadOnlyList<ChampionInfo> champs = _gameDataService.GetChampions();
        IReadOnlyList<SummonerSpellInfo> spells = _gameDataService.GetSpells();

        GameDataStatusText.Text = champs.Count > 0
            ? LocalizationService.Format("Str_GameDataLoaded", champs.Count, spells.Count)
            : LocalizationService.Get("Str_GameDataWaiting");

        FilterChampionCombo(AramChampComboBox, AramChampSearchBox.Text, champs);
        FilterChampionCombo(SpellChampComboBox, SpellChampSearchBox.Text, champs);

        int? prevS1 = (Spell1ComboBox.SelectedItem as SummonerSpellInfo)?.Id;
        int? prevS2 = (Spell2ComboBox.SelectedItem as SummonerSpellInfo)?.Id;

        Spell1ComboBox.ItemsSource = spells;
        Spell2ComboBox.ItemsSource = spells;

        Spell1ComboBox.SelectedItem = spells.FirstOrDefault(s => s.Id == (prevS1 ?? 4)) ?? spells.FirstOrDefault();
        Spell2ComboBox.SelectedItem = spells.FirstOrDefault(s => s.Id == (prevS2 ?? 14)) ?? spells.FirstOrDefault();

        RefreshAramWishlistUi();
        RefreshSpellRulesUi();
    }

    private static void FilterChampionCombo(ComboBox combo, string query, IReadOnlyList<ChampionInfo> all)
    {
        string q = (query ?? string.Empty).Trim();
        List<ChampionInfo> filtered = string.IsNullOrEmpty(q)
            ? all.ToList()
            : all.Where(c => c.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                             c.Alias.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();

        combo.ItemsSource = filtered;
        if (filtered.Count > 0) combo.SelectedIndex = 0;
    }

    private void RefreshAramWishlistUi()
    {
        List<WishlistItemView> items = _settings.AramWishlistChampionIds
            .Select((id, idx) => new WishlistItemView
            {
                ChampionId = id,
                DisplayText = $"#{idx + 1}  {_gameDataService.GetChampionName(id)}"
            })
            .ToList();

        AramWishlistBox.ItemsSource = items;
    }

    private void RefreshSpellRulesUi()
    {
        List<SpellRuleItemView> items = _settings.ChampionSpellRules
            .Select(r =>
            {
                string champ = string.IsNullOrEmpty(r.ChampionName)
                    ? _gameDataService.GetChampionName(r.ChampionId)
                    : r.ChampionName;
                string dName = _gameDataService.GetSpellName(r.Spell1Id);
                string fName = _gameDataService.GetSpellName(r.Spell2Id);
                string modeLabel = r.Mode switch
                {
                    SpellRuleMode.AramOnly => LocalizationService.Get("Str_ModeAramOnly"),
                    SpellRuleMode.SummonersRiftOnly => LocalizationService.Get("Str_ModeSR"),
                    _ => LocalizationService.Get("Str_ModeAll")
                };

                return new SpellRuleItemView
                {
                    Rule = r,
                    DisplayText = $"{champ}  |  D: {dName}  +  F: {fName}  [{modeLabel}]"
                };
            })
            .ToList();

        SpellRulesListBox.ItemsSource = items;
    }

    private void OnAramSearchChanged(object sender, TextChangedEventArgs e)
    {
        FilterChampionCombo(AramChampComboBox, AramChampSearchBox.Text, _gameDataService.GetChampions());
    }

    private void OnSpellChampSearchChanged(object sender, TextChangedEventArgs e)
    {
        FilterChampionCombo(SpellChampComboBox, SpellChampSearchBox.Text, _gameDataService.GetChampions());
    }

    private async void OnRefreshGameDataClick(object sender, RoutedEventArgs e)
    {
        bool ok = await _lcuService.RefreshGameDataNowAsync();
        if (!ok)
        {
            AppendLog(new LogEntry(LogCategory.Warn, LocalizationService.Get("Log_LcuNotConnected")));
        }
    }

    private void OnAddAramWishlistClick(object sender, RoutedEventArgs e)
    {
        if (AramChampComboBox.SelectedItem is not ChampionInfo champ) return;
        if (!_settings.AramWishlistChampionIds.Contains(champ.Id))
        {
            _settings.AramWishlistChampionIds.Add(champ.Id);
            SaveAndSyncAutomationSettings();
            RefreshAramWishlistUi();
        }
    }

    private void OnMoveAramUpClick(object sender, RoutedEventArgs e)
    {
        int idx = AramWishlistBox.SelectedIndex;
        if (idx <= 0 || idx >= _settings.AramWishlistChampionIds.Count) return;

        (_settings.AramWishlistChampionIds[idx - 1], _settings.AramWishlistChampionIds[idx]) =
            (_settings.AramWishlistChampionIds[idx], _settings.AramWishlistChampionIds[idx - 1]);

        SaveAndSyncAutomationSettings();
        RefreshAramWishlistUi();
        AramWishlistBox.SelectedIndex = idx - 1;
    }

    private void OnMoveAramDownClick(object sender, RoutedEventArgs e)
    {
        int idx = AramWishlistBox.SelectedIndex;
        if (idx < 0 || idx >= _settings.AramWishlistChampionIds.Count - 1) return;

        (_settings.AramWishlistChampionIds[idx + 1], _settings.AramWishlistChampionIds[idx]) =
            (_settings.AramWishlistChampionIds[idx], _settings.AramWishlistChampionIds[idx + 1]);

        SaveAndSyncAutomationSettings();
        RefreshAramWishlistUi();
        AramWishlistBox.SelectedIndex = idx + 1;
    }

    private void OnRemoveAramClick(object sender, RoutedEventArgs e)
    {
        int idx = AramWishlistBox.SelectedIndex;
        if (idx < 0 || idx >= _settings.AramWishlistChampionIds.Count) return;

        _settings.AramWishlistChampionIds.RemoveAt(idx);
        SaveAndSyncAutomationSettings();
        RefreshAramWishlistUi();
    }

    private void OnAddSpellRuleClick(object sender, RoutedEventArgs e)
    {
        if (SpellChampComboBox.SelectedItem is not ChampionInfo champ) return;
        if (Spell1ComboBox.SelectedItem is not SummonerSpellInfo s1) return;
        if (Spell2ComboBox.SelectedItem is not SummonerSpellInfo s2) return;

        string modeTag = (SpellModeComboBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "All";
        SpellRuleMode mode = Enum.TryParse<SpellRuleMode>(modeTag, out SpellRuleMode parsed)
            ? parsed
            : SpellRuleMode.All;

        ChampionSpellRule? existing = _settings.ChampionSpellRules
            .FirstOrDefault(r => r.ChampionId == champ.Id && r.Mode == mode);

        if (existing != null)
        {
            existing.ChampionName = champ.Name;
            existing.Spell1Id = s1.Id;
            existing.Spell2Id = s2.Id;
        }
        else
        {
            _settings.ChampionSpellRules.Add(new ChampionSpellRule
            {
                ChampionId = champ.Id,
                ChampionName = champ.Name,
                Spell1Id = s1.Id,
                Spell2Id = s2.Id,
                Mode = mode
            });
        }

        SaveAndSyncAutomationSettings();
        RefreshSpellRulesUi();
    }

    private void OnDeleteSpellRuleClick(object sender, RoutedEventArgs e)
    {
        if (SpellRulesListBox.SelectedItem is not SpellRuleItemView item) return;
        _settings.ChampionSpellRules.Remove(item.Rule);
        SaveAndSyncAutomationSettings();
        RefreshSpellRulesUi();
    }

    private void SaveAndSyncAutomationSettings()
    {
        _champSelectService.UpdateSettings(_settings);
        _settingsService.Save(_settings);
    }

    private void OnLogReceived(LogEntry entry)
    {
        if (Dispatcher.CheckAccess())
        {
            AppendLog(entry);
        }
        else
        {
            Dispatcher.BeginInvoke(() => AppendLog(entry));
        }
    }

    private void AppendLog(LogEntry entry)
    {
        _logs.Add(entry);
        while (_logs.Count > MaxLogEntries)
        {
            _logs.RemoveAt(0);
        }

        LogCountText.Text = $"({_logs.Count} / {MaxLogEntries})";
        if (_logs.Count > 0)
        {
            LogListBox.ScrollIntoView(_logs[_logs.Count - 1]);
        }
    }

    private void OnLolClientStatusChanged(bool detected)
    {
        _lolDetected = detected;
        Dispatcher.BeginInvoke(RefreshConnectionStatusTexts);
    }

    private void OnLcuConnectionChanged(bool connected, int port, string phase)
    {
        _lcuConnected = connected;
        _lcuPort = port;
        _lcuPhase = phase;
        Dispatcher.BeginInvoke(RefreshConnectionStatusTexts);
    }

    private void RefreshConnectionStatusTexts()
    {
        LolStatusText.Text = LocalizationService.Get(_lolDetected ? "Str_StatusDetected" : "Str_StatusNotRunning");
        LolDot.Fill = new SolidColorBrush(_lolDetected
            ? Color.FromRgb(63, 185, 80)
            : Color.FromRgb(100, 116, 139));

        if (_lcuConnected)
        {
            LcuStatusText.Text = string.IsNullOrEmpty(_lcuPhase) ? $"Port {_lcuPort}" : _lcuPhase;
            LcuDot.Fill = new SolidColorBrush(Color.FromRgb(10, 200, 185));
        }
        else
        {
            LcuStatusText.Text = LocalizationService.Get("Str_StatusDisconnected");
            LcuDot.Fill = new SolidColorBrush(Color.FromRgb(100, 116, 139));
        }
    }

    private void OnSettingChanged(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;

        _settings.FocusGuardEnabled = FocusGuardToggle.IsChecked ?? true;
        _settings.AutoAcceptEnabled = AutoAcceptToggle.IsChecked ?? false;
        _settings.PostGameExemptionEnabled = PostGameToggle.IsChecked ?? true;
        _settings.MinimizeToTrayOnClose = MinimizeToTrayToggle.IsChecked ?? true;
        _settings.AramBenchSniperEnabled = AramSniperToggle.IsChecked ?? false;
        _settings.AutoSummonerSpellsEnabled = AutoSpellsToggle.IsChecked ?? false;

        _focusGuard.IsEnabled = _settings.FocusGuardEnabled;
        _lcuService.AutoAcceptEnabled = _settings.AutoAcceptEnabled;
        _trayService.UpdateMenuState(_settings.FocusGuardEnabled, _settings.AutoAcceptEnabled);

        RefreshSidebarSummary();
        SaveAndSyncAutomationSettings();
    }

    private void OnDelayChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (DelayValueText == null) return;
        double val = Math.Round(e.NewValue * 2.0, MidpointRounding.AwayFromZero) / 2.0;
        DelayValueText.Text = $"{val:0.0}s";

        if (_isInitializing) return;
        _settings.AutoAcceptDelaySeconds = val;
        _lcuService.AutoAcceptDelaySeconds = val;
        _settingsService.Save(_settings);
    }

    private void OnPostGameDurationChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (PostGameDurationText == null) return;
        int sec = Math.Clamp((int)Math.Round(e.NewValue), 5, 120);
        PostGameDurationText.Text = $"{sec}s";

        if (_isInitializing) return;
        _settings.PostGameExemptionDurationSeconds = sec;
        _settingsService.Save(_settings);
    }

    private void OnClearLogClick(object sender, RoutedEventArgs e)
    {
        _logs.Clear();
        LogCountText.Text = $"(0 / {MaxLogEntries})";
    }

    private void RestoreFromTray()
    {
        ShowInTaskbar = true;
        Show();
        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }
        Activate();
    }

    private void ExitApplication()
    {
        _isExiting = true;
        Close();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_isExiting && _settings.MinimizeToTrayOnClose)
        {
            e.Cancel = true;
            Hide();
            _trayService.ShowBalloon("LoL Focus Guard", LocalizationService.Get("Tray_BalloonBody"));
            return;
        }

        _postGameCountdownTimer.Stop();
        _focusGuard.Dispose();
        _gameMonitor.Dispose();
        _lcuService.Dispose();
        _trayService.Dispose();

        base.OnClosing(e);
        Application.Current.Shutdown();
    }
}
