using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Principal;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using LoLFocusGuard.Helpers;
using LoLFocusGuard.Models;
using LoLFocusGuard.Services;
using LoLFocusGuard.Views;
using Microsoft.Win32;

namespace LoLFocusGuard;

public partial class MainWindow : Window
{
    private const int MaxLogEntries = 200;

    private sealed class WishlistItemView
    {
        public int ChampionId { get; init; }
        public string RankText { get; init; } = string.Empty;
        public string ChampionName { get; init; } = string.Empty;
        public ImageSource? Icon { get; init; }
    }

    private sealed class SpellComboItemView
    {
        public SummonerSpellInfo Spell { get; init; } = new();
        public string Name => Spell.Name;
        public ImageSource? Icon { get; init; }
    }

    private sealed class SpellRuleItemView
    {
        public ChampionSpellRule Rule { get; init; } = new();
        public ImageSource? ChampionIcon { get; init; }
        public string ChampionName { get; init; } = string.Empty;
        public ImageSource? Spell1Icon { get; init; }
        public string Spell1Name { get; init; } = string.Empty;
        public ImageSource? Spell2Icon { get; init; }
        public string Spell2Name { get; init; } = string.Empty;
        public string ModeLabel { get; init; } = string.Empty;
    }

    private sealed class QuickChatRuleItemView
    {
        public QuickChatRule Rule { get; init; } = new();
        public string KeyName => $"[{Rule.KeyName}]";
        public string ChannelLabel { get; init; } = string.Empty;
        public string ModeLabel { get; init; } = string.Empty;
        public string Message => Rule.Message;
    }

    private sealed class ChannelMatrixRowView
    {
        public string FeatureName { get; init; } = string.Empty;
        public string ConditionText { get; init; } = string.Empty;
        public Visibility ConditionVisibility { get; init; } = Visibility.Collapsed;
        public string StableMark { get; init; } = "—";
        public string BetaMark { get; init; } = "—";
        public string DevMark { get; init; } = "✓";
        public Brush StableBrush { get; init; } = Brushes.Gray;
        public Brush BetaBrush { get; init; } = Brushes.Gray;
        public Brush DevBrush { get; init; } = Brushes.Teal;
        public GridLength DevColumnWidth { get; init; } = new(96);
        public Visibility DevColumnVisibility { get; init; } = Visibility.Visible;
    }

    private readonly ObservableCollection<LogEntry> _logs = new();
    private readonly SettingsService _settingsService = new();
    private readonly AppSettings _settings;
    private readonly GameDataService _gameDataService;
    private readonly ChampSelectService _champSelectService;
    private readonly FocusGuardService _focusGuard;
    private readonly LcuService _lcuService;
    private readonly GameProcessMonitor _gameMonitor;
    private readonly QuickChatService _quickChatService;
    private readonly ZhuyinTraditionalSimplifiedService _zhuyinService;
    private readonly BathroomBreakService _bathroomBreakService;
    private readonly UpdateCheckService _updateCheckService;
    private readonly TrayService _trayService;
    private readonly DispatcherTimer _postGameCountdownTimer;
    private readonly bool _isAdminMode;

    private UpdateCheckResult? _pendingUpdate;
    private ChampionInfo? _selectedSpellChampion;
    private ChampionInfo? _selectedAramSpellChampion;
    private DateTime _postGameExemptUntilUtc = DateTime.MinValue;
    private DateTime _gameLoadingEnteredUtc = DateTime.MinValue;
    private DateTime _bathroomBreakReconnectAllowUntilUtc = DateTime.MinValue;
    private bool _wasPostGameExemptActive;
    private RepeatOverlayWindow? _repeatOverlayWindow;
    private bool _lolDetected;
    private bool _lcuConnected;
    private int _lcuPort;
    private string _lcuPhase = string.Empty;
    private bool _isInitializing = true;
    private string _pendingBlacklistPuuid = string.Empty;
    private string _pendingBlacklistDisplayName = string.Empty;
    private bool _isSyncingProfileCombo;
    private bool _isExiting;
    private int _versionClickCount;
    private DateTime _lastVersionClickUtc = DateTime.MinValue;
    private enum ChampSyncUiState
    {
        Synced,
        Pending,
        Applied,
        AppliedInChampSelect
    }

    private AppChannel? _lastAppliedTerminologyChannel;
    private bool? _lastShowDevInBetaBadge;
    private ChampSyncUiState _champSyncState = ChampSyncUiState.Synced;
    private DispatcherTimer? _autoApplyDebounceTimer;

    public MainWindow()
    {
        InitializeComponent();

        _isAdminMode = IsRunningAsAdministrator();
        Icon = IconGenerator.CreateWindowIcon();
        LogListBox.ItemsSource = _logs;

        _settings = _settingsService.Load();
        _settings.PostGameExemptionDurationSeconds = Math.Clamp(_settings.PostGameExemptionDurationSeconds, 5, 120);
        AppChannel highestAtStartup;
        if (!AppChannelService.HasCliOverride && !AppChannelService.HasDedicatedChannelPackage)
        {
            if (AppChannelService.TryVerifyProtectedChannelToken(_settings.UnlockedChannelToken, out AppChannel verifiedTier, out AppChannel verifiedActive))
            {
                highestAtStartup = verifiedTier;
                AppChannelService.SetChannel(verifiedActive);
                string verifiedTierStr = AppChannelService.ChannelToString(verifiedTier);
                string verifiedActiveStr = AppChannelService.ChannelToString(verifiedActive);
                if (!string.Equals(_settings.UnlockedChannelTier, verifiedTierStr, StringComparison.OrdinalIgnoreCase) ||
                    !string.Equals(_settings.UpdateChannel, verifiedActiveStr, StringComparison.OrdinalIgnoreCase))
                {
                    _settings.UnlockedChannelTier = verifiedTierStr;
                    _settings.UpdateChannel = verifiedActiveStr;
                    _settingsService.Save(_settings);
                }
            }
            else
            {
                highestAtStartup = AppChannel.Stable;
                AppChannelService.SetChannel(AppChannel.Stable);
                if (!string.Equals(_settings.UpdateChannel, "stable", StringComparison.OrdinalIgnoreCase) ||
                    !string.Equals(_settings.UnlockedChannelTier, "stable", StringComparison.OrdinalIgnoreCase) ||
                    !string.IsNullOrEmpty(_settings.UnlockedChannelToken))
                {
                    _settings.UpdateChannel = "stable";
                    _settings.UnlockedChannelTier = "stable";
                    _settings.UnlockedChannelToken = null;
                    _settingsService.Save(_settings);
                }
            }
        }
        else
        {
            AppChannelService.ApplyPersistedChannel(_settings.UpdateChannel);
            highestAtStartup = AppChannelService.GetHighestTier(
                AppChannelService.ParseChannelOrStable(_settings.UnlockedChannelTier),
                AppChannelService.CurrentChannel);
            string normalizedTier = AppChannelService.ChannelToString(highestAtStartup);
            if (!string.Equals(_settings.UnlockedChannelTier, normalizedTier, StringComparison.OrdinalIgnoreCase))
            {
                _settings.UnlockedChannelTier = normalizedTier;
                _settingsService.Save(_settings);
            }
        }
        FeatureFlags.ApplyRemoteEnabledFeatures(_settings.CachedRemoteEnabledFeatures);

        string activeLang = LocalizationService.NormalizeLanguage(_settings.Language);
        bool showDevBadgeAtStartup = highestAtStartup == AppChannel.Dev;
        LocalizationService.ShowDevInBetaBadge = showDevBadgeAtStartup;
        _lastShowDevInBetaBadge = showDevBadgeAtStartup;
        LocalizationService.ApplyLanguage(activeLang);
        if (string.IsNullOrEmpty(_settings.Language))
        {
            _settings.Language = activeLang;
            _settingsService.Save(_settings);
        }

        string activeTheme = ThemeService.ResolveThemeForCurrentChannel(_settings.Theme);
        ThemeService.ApplyTheme(activeTheme);
        if (!string.Equals(_settings.Theme, activeTheme, StringComparison.Ordinal))
        {
            _settings.Theme = activeTheme;
            _settingsService.Save(_settings);
        }

        // Sync startup settings with actual Windows registration (e.g., set by installer)
        bool actualWinStartup = AutoLaunchService.IsStartWithWindowsRegistered(_isAdminMode);
        bool actualLolWatcher = AutoLaunchService.IsAutoLaunchWithLolRegistered(_isAdminMode);
        if (_settings.StartWithWindowsEnabled != actualWinStartup ||
            _settings.AutoLaunchWithLolEnabled != actualLolWatcher)
        {
            _settings.StartWithWindowsEnabled = actualWinStartup;
            _settings.AutoLaunchWithLolEnabled = actualLolWatcher;
            _settingsService.Save(_settings);
        }

        SelectLanguageInCombo(activeLang);
        SelectThemeInCombo(activeTheme);
        SettingsService.EnsureDefaultProfile(_settings, LocalizationService.Get("Str_DefaultProfileName"));
        _settingsService.Save(_settings);
        RefreshProfilesUi();
        ApplyPrivilegeBadge();

        FocusGuardToggle.IsChecked = _settings.FocusGuardEnabled;
        SrBlockReadyCheckToggle.IsChecked = _settings.SrBlockReadyCheckPopup;
        SrBlockIntentToggle.IsChecked = !_settings.GetEffectiveSrAllowIntentPopup();
        SrBlockBanToggle.IsChecked = !_settings.GetEffectiveSrAllowBanPopup();
        SrBlockPickToggle.IsChecked = !_settings.GetEffectiveSrAllowPickPopup();
        SrBlockOtherBgToggle.IsChecked = _settings.SrBlockOtherBackgroundPopup;
        AramBlockReadyCheckToggle.IsChecked = _settings.AramBlockReadyCheckPopup;
        AramBlockChampSelectToggle.IsChecked = !_settings.AramAllowChampSelectPopup;
        AramBlockOtherBgToggle.IsChecked = _settings.AramBlockOtherBackgroundPopup;
        BlockLoadingScreenToggle.IsChecked = _settings.BlockGameLoadingScreenPopup;
        BlockPostGamePopupToggle.IsChecked = _settings.BlockPostGamePopup;
        ChampSelectLocalChatNotifyToggle.IsChecked = _settings.ChampSelectLocalChatNotifyEnabled;
        AutoAcceptToggle.IsChecked = _settings.AutoAcceptEnabled;
        DelaySlider.Value = Math.Clamp(_settings.AutoAcceptDelaySeconds, 0.0, 5.0);
        DelayValueBox.Text = $"{DelaySlider.Value:0.0}";
        PostGameToggle.IsChecked = _settings.PostGameExemptionEnabled;
        PostGameDurationSlider.Value = _settings.PostGameExemptionDurationSeconds;
        PostGameDurationBox.Text = _settings.PostGameExemptionDurationSeconds.ToString();
        MinimizeToTrayToggle.IsChecked = _settings.MinimizeToTrayOnClose;
        AutoApplyOnChangeToggle.IsChecked = _settings.AutoApplyOnSettingChange;
        StartWithWindowsToggle.IsChecked = _settings.StartWithWindowsEnabled;
        AutoLaunchLolToggle.IsChecked = _settings.AutoLaunchWithLolEnabled;
        FriendAutoUpdateToggle.IsChecked = _settings.AutoUpdateOnStartupForPreRelease;
        AramSniperToggle.IsChecked = _settings.AramBenchSniperEnabled;
        AramAutoSpellsToggle.IsChecked = _settings.AramAutoSummonerSpellsEnabled;
        AramDefaultSpellToggle.IsChecked = _settings.AramDefaultSpellEnabled;
        AutoSpellsToggle.IsChecked = _settings.AutoSummonerSpellsEnabled;
        QuickChatToggle.IsChecked = _settings.QuickChatEnabled;
        AutoPlayAgainToggle.IsChecked = _settings.AutoPlayAgainEnabled;
        AutoRequeueToggle.IsChecked = _settings.AutoRequeueEnabled;
        AutoHoverToggle.IsChecked = _settings.AutoHoverEnabled;
        SelectComboBoxByTag(AutoHoverModeComboBox, _settings.AutoHoverMode.ToString());
        AutoLockInToggle.IsChecked = _settings.AutoLockInEnabled;
        _settings.AutoLockInRemainingSeconds = Math.Clamp(_settings.AutoLockInRemainingSeconds, 1, 15);
        AutoLockInSlider.Value = _settings.AutoLockInRemainingSeconds;
        AutoLockInValueBox.Text = _settings.AutoLockInRemainingSeconds.ToString();

        AutoBanToggle.IsChecked = _settings.AutoBanEnabled;
        AutoBanConfirmToggle.IsChecked = _settings.AutoBanConfirmEnabled;
        _settings.AutoBanConfirmRemainingSeconds = Math.Clamp(_settings.AutoBanConfirmRemainingSeconds, 1, 15);
        AutoBanSlider.Value = _settings.AutoBanConfirmRemainingSeconds;
        AutoBanValueBox.Text = _settings.AutoBanConfirmRemainingSeconds.ToString();

        AutoTransferOwnerToggle.IsChecked = _settings.AutoTransferOwnerEnabled;
        AutoTransferTargetBox.Text = _settings.AutoTransferOwnerTargetName ?? string.Empty;
        AutoTransferFallbackCheck.IsChecked = _settings.AutoTransferOwnerFallbackFirst;
        SelectComboBoxByTag(AutoTransferFallbackStrategyComboBox, _settings.AutoTransferOwnerFallbackStrategy.ToString());
        AutoTransferAfterGameCheck.IsChecked = _settings.AutoTransferOwnerOnlyAfterGame;
        _settings.AutoTransferOwnerDelaySeconds = Math.Clamp(_settings.AutoTransferOwnerDelaySeconds, 0, 15);
        AutoTransferDelaySlider.Value = _settings.AutoTransferOwnerDelaySeconds;
        AutoTransferDelayBox.Text = _settings.AutoTransferOwnerDelaySeconds.ToString();

        ChampSelectAutoChatToggle.IsChecked = _settings.ChampSelectAutoChatEnabled;
        ChampSelectAutoChatMessageBox.Text = _settings.ChampSelectAutoChatMessage ?? string.Empty;
        ChampSelectAutoChatDelayBox.Text = Math.Clamp(_settings.ChampSelectAutoChatDelayMs, 300, 10000).ToString();

        AutoHonorToggle.IsChecked = _settings.AutoHonorEnabled;
        SelectComboBoxByTag(AutoHonorStrategyComboBox, _settings.AutoHonorStrategy.ToString());
        SelectComboBoxByTag(AutoHonorMaxCountComboBox, Math.Clamp(_settings.AutoHonorMaxCount, 0, 4).ToString());
        AutoHonorTargetBox.Text = _settings.AutoHonorTargetNames ?? string.Empty;
        AutoReportToggle.IsChecked = _settings.AutoReportEnabled;
        AutoReportIncludeAlliesCheck.IsChecked = _settings.AutoReportIncludeAllies;
        AutoReportIncludeEnemiesCheck.IsChecked = _settings.AutoReportIncludeEnemies;
        AutoReportTargetBox.Text = _settings.AutoReportTargetNames ?? string.Empty;
        AutoReportAllEnemiesToggle.IsChecked = _settings.AutoReportAllEnemies;
        AutoReportSimplifiedIdToggle.IsChecked = _settings.AutoReportSimplifiedIdEnabled;
        SelectComboBoxByTag(AutoReportSimplifiedIdCategoryComboBox, string.IsNullOrWhiteSpace(_settings.AutoReportSimplifiedIdCategory) ? "RANDOM" : _settings.AutoReportSimplifiedIdCategory);
        AutoReportSimplifiedIdCommentBox.Text = _settings.AutoReportSimplifiedIdComment ?? "中國人";
        SelectComboBoxByTag(AutoReportScopeComboBox, _settings.GetEffectiveAutoReportScope().ToString());
        SelectComboBoxByTag(AutoReportCategoryComboBox, _settings.AutoReportCategory);
        AutoReportCommentBox.Text = _settings.AutoReportComment ?? string.Empty;

        if (_settings.QuickChatRules.Count > 0)
        {
            QuickChatRule first = _settings.QuickChatRules[0];
            QuickChatHotkeyRecorder.SetHotkey(first.KeyName, first.Modifiers, (uint)first.VirtualKey);
        }
        else
        {
            QuickChatHotkeyRecorder.SetHotkey("F9");
        }

        RandomPoolHotkeyRecorder.SetHotkey(
            string.IsNullOrWhiteSpace(_settings.QuickChatRandomPoolKey) ? "F8" : _settings.QuickChatRandomPoolKey);
        RandomPoolToggle.IsChecked = _settings.QuickChatRandomPoolEnabled;
        RandomPoolChannelComboBox.SelectedIndex = _settings.QuickChatRandomPoolChannel == QuickChatChannel.All ? 1 : 0;
        RandomPoolAvoidRepeatCheck.IsChecked = _settings.QuickChatRandomAvoidRepeat;

        var multiSearchKeys = new List<string> { "None" };
        multiSearchKeys.AddRange(QuickChatService.SupportedKeys);
        MultiSearchHotkeyComboBox.ItemsSource = multiSearchKeys;
        MultiSearchHotkeyComboBox.SelectedItem = multiSearchKeys.Contains(_settings.MultiSearchHotkey)
            ? _settings.MultiSearchHotkey
            : "None";
        SelectComboBoxByTag(MultiSearchProviderComboBox, _settings.MultiSearchProvider);
        SelectComboBoxByTag(MultiSearchRegionComboBox, _settings.MultiSearchRegion);

        SelectComboBoxByTag(QuickChatConvertModeComboBox, _settings.GetEffectiveQuickChatConvertMode().ToString());
        ZhuyinToggleSwitch.IsChecked = _settings.ZhuyinToggleEnabled;
        ZhuyinHotkeyRecorder.SetQuickPickKeys(ZhuyinTraditionalSimplifiedService.SupportedHotkeys);
        ZhuyinHotkeyRecorder.SetHotkey(ZhuyinTraditionalSimplifiedService.NormalizeHotkey(_settings.ZhuyinToggleHotkey));
        ZhuyinOnlyInLolToggle.IsChecked = _settings.ZhuyinToggleOnlyInLol;
        BathroomBreakToggle.IsChecked = _settings.BathroomBreakEnabled;
        _settings.BathroomBreakReconnectSeconds = Math.Clamp(
            _settings.BathroomBreakReconnectSeconds,
            BathroomBreakService.MinReconnectSeconds,
            BathroomBreakService.MaxReconnectSeconds);
        BathroomBreakSecondsBox.Text = _settings.BathroomBreakReconnectSeconds.ToString();
        BathroomBreakHotkeyRecorder.SetHotkey(string.IsNullOrWhiteSpace(_settings.BathroomBreakHotkey) ? "F6" : _settings.BathroomBreakHotkey);

        _gameDataService = new GameDataService();
        _gameDataService.LogEmitted += OnLogReceived;
        _gameDataService.GameDataUpdated += () => Dispatcher.BeginInvoke(RefreshGameDataPickers);
        _gameDataService.IconsUpdated += () => Dispatcher.BeginInvoke(RefreshGameDataPickers);

        _champSelectService = new ChampSelectService(_gameDataService);
        _champSelectService.LogEmitted += OnLogReceived;
        _champSelectService.UpdateSettings(_settings);
        RefreshSpellToggleReminders();

        _lcuService = new LcuService(_gameDataService, _champSelectService)
        {
            AutoAcceptEnabled = _settings.AutoAcceptEnabled,
            AutoAcceptDelaySeconds = _settings.AutoAcceptDelaySeconds,
            AutoPlayAgainEnabled = _settings.AutoPlayAgainEnabled,
            AutoRequeueEnabled = _settings.AutoRequeueEnabled
        };
        _lcuService.LogEmitted += OnLogReceived;
        _lcuService.ConnectionStateChanged += OnLcuConnectionChanged;
        _lcuService.PostGamePhaseEntered += phase =>
            Dispatcher.BeginInvoke(() => ActivatePostGameExemption($"LCU [{phase}]"));
        _lcuService.AutoReportSingleMatchConsumed += () =>
            Dispatcher.BeginInvoke(OnAutoReportSingleMatchConsumed);
        _lcuService.SystemNotificationRequested += (title, msg) =>
            Dispatcher.BeginInvoke(() => _trayService?.ShowBalloon(title, msg));

        _bathroomBreakService = new BathroomBreakService(ct => _lcuService.PostReconnectAsync(ct));
        _bathroomBreakService.LogEmitted += OnLogReceived;
        _bathroomBreakService.ReconnectInitiated += () =>
        {
            Dispatcher.BeginInvoke(() =>
            {
                _bathroomBreakReconnectAllowUntilUtc = DateTime.UtcNow.AddSeconds(15);
                _focusGuard?.NotifyLcuTransition("BathroomBreakReconnect", 15000);
            });
        };
        _bathroomBreakService.HotkeyTriggered += () =>
            Dispatcher.BeginInvoke(ToggleBathroomBreakByHotkey);
        _bathroomBreakService.CountdownStateChanged += remaining =>
            Dispatcher.BeginInvoke(() => UpdateBathroomBreakCountdownUi(remaining));
        _lcuService.GameflowPhasePolled += phase => _bathroomBreakService.OnLcuPhasePolled(phase);
        _lcuService.ConnectionStateChanged += (connected, _, _) =>
        {
            if (!connected) _bathroomBreakService.OnDisconnected();
        };

        _gameMonitor = new GameProcessMonitor(Dispatcher);
        _gameMonitor.GameProcessExited += () =>
            ActivatePostGameExemption("League of Legends.exe exited");

        _quickChatService = new QuickChatService(Dispatcher);
        _quickChatService.LogEmitted += OnLogReceived;
        _quickChatService.RepeatStateChanged += (active, rule) =>
            Dispatcher.BeginInvoke(() => UpdateRepeatStatusUi(active, rule));
        _quickChatService.HotkeyConflictsChanged += failed =>
            Dispatcher.BeginInvoke(() => UpdateHotkeyConflictBanner(failed));

        _zhuyinService = new ZhuyinTraditionalSimplifiedService(Dispatcher);
        _zhuyinService.LogEmitted += OnLogReceived;
        _zhuyinService.StateChanged += isSimp =>
            Dispatcher.BeginInvoke(() => UpdateZhuyinStateUi(isSimp));

        SourceInitialized += (_, _) =>
        {
            ThemeService.ApplyWindowChrome(this);
            _quickChatService.AttachToWindow(this);
            _zhuyinService.AttachToWindow(this);
            _bathroomBreakService.AttachToWindow(this);
            _quickChatService.ApplyConfiguration(_settings.QuickChatEnabled, _settings.QuickChatRules);
            ApplyFriendHotkeyServices();
        };

        _updateCheckService = new UpdateCheckService();
        _updateCheckService.LogEmitted += OnLogReceived;
        FeatureFlags.FlagsChanged += () => Dispatcher.BeginInvoke(RefreshChannelUi);
        RefreshChannelUi();

        _focusGuard = new FocusGuardService(Dispatcher)
        {
            IsEnabled = _settings.FocusGuardEnabled,
            BlockLoadingScreenPopup = _settings.BlockGameLoadingScreenPopup,
            IsPostGameExempt = () =>
                !_settings.BlockPostGamePopup &&
                _settings.PostGameExemptionEnabled &&
                DateTime.UtcNow < _postGameExemptUntilUtc,
            IsPopupAllowedNow = ShouldAllowPopupForCurrentPhase,
            IsCriticalWindowNow = IsCriticalFocusWindowNow,
            IsGameLoadingPhaseNow = IsGameLoadingPhaseNow,
            GetCurrentPhaseKey = GetCurrentFocusPhaseKey,
            IsRelaxedNonCriticalNow = IsRelaxedNonCriticalFocusWindowNow,
            GetPopupPolicyContext = FormatCurrentPopupPolicyContext,
            IsInternalFocusRefreshActive = () => _zhuyinService.IsFocusRefreshing
        };
        _focusGuard.LogEmitted += OnLogReceived;
        _focusGuard.LolClientStatusChanged += OnLolClientStatusChanged;
        _champSelectService.SubPhaseChanged += subPhase =>
        {
            if (subPhase != ChampSelectSubPhase.Unknown)
            {
                _focusGuard.NotifyLcuTransition($"ChampSelect:{subPhase}", 2000);
            }
        };
        _champSelectService.CriticalGuardWindowTriggered += (reason, windowMs) =>
        {
            _focusGuard.NotifyLcuTransition(reason, windowMs);
        };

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
        RefreshQuickChatRulesUi();
        if (QuickChatRulesListBox.Items.Count > 0)
        {
            QuickChatRulesListBox.SelectedIndex = 0;
        }
        RefreshRandomQuotesUi();
        RefreshSidebarSummary();
        RefreshConnectionStatusTexts();

        _isInitializing = false;

        AppendLog(new LogEntry(
            _isAdminMode ? LogCategory.Info : LogCategory.Warn,
            LocalizationService.Get(_isAdminMode ? "Log_AdminStart" : "Log_StandardStart")));

        _focusGuard.Start();
        _gameMonitor.Start();
        _lcuService.Start();

        _ = CheckForUpdatesOnStartupAsync();

        if (App.StartMinimized)
        {
            ShowInTaskbar = false;
            WindowState = WindowState.Minimized;
            Loaded += (_, _) => Hide();
        }
        else
        {
            Loaded += (_, _) => ShowWhatsNewIfNeeded();
        }
    }

    private void ShowWhatsNewIfNeeded()
    {
        string currentVer = UpdateCheckService.GetCurrentVersionString();
        if (string.Equals(_settings.LastSeenWhatsNewVersion, currentVer, StringComparison.OrdinalIgnoreCase))
            return;

        _settings.LastSeenWhatsNewVersion = currentVer;
        _settingsService.Save(_settings);

        WhatsNewDialog dialog = new() { Owner = this };
        dialog.ShowDialog();
    }

    private void SelectLanguageInCombo(string langCode)
    {
        SelectComboBoxByTag(LanguageComboBox, langCode);
    }

    private void SelectThemeInCombo(string themeName)
    {
        SelectComboBoxByTag(ThemeComboBox, themeName);
    }

    private static void SelectComboBoxByTag(ComboBox combo, string tag)
    {
        foreach (object item in combo.Items)
        {
            if (item is ComboBoxItem cbi &&
                string.Equals(cbi.Tag?.ToString(), tag, StringComparison.OrdinalIgnoreCase))
            {
                combo.SelectedItem = cbi;
                return;
            }
        }
        if (combo.Items.Count > 0) combo.SelectedIndex = 0;
    }

    private void OnThemeSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing) return;
        if (ThemeComboBox.SelectedItem is not ComboBoxItem cbi) return;

        ApplySelectedTheme(cbi.Tag?.ToString() ?? ThemeService.Dark);
    }

    private void ApplySelectedTheme(string themeName)
    {
        ThemeService.ApplyTheme(themeName);
        _settings.Theme = ThemeService.CurrentTheme;
        _settingsService.Save(_settings);

        _isInitializing = true;
        SelectThemeInCombo(ThemeService.CurrentTheme);
        _isInitializing = false;
        RefreshChannelMatrixUi();
    }

    private void OnLanguageSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing) return;
        if (LanguageComboBox.SelectedItem is not ComboBoxItem cbi) return;

        ApplySelectedLanguage(cbi.Tag?.ToString() ?? LocalizationService.English);
    }

    private void ApplySelectedLanguage(string langCode)
    {
        LocalizationService.ApplyLanguage(langCode);

        _settings.Language = LocalizationService.CurrentLanguage;
        _settingsService.Save(_settings);

        _isInitializing = true;
        SelectLanguageInCombo(LocalizationService.CurrentLanguage);
        _isInitializing = false;

        ApplyPrivilegeBadge();
        RefreshConnectionStatusTexts();
        RefreshChannelUi();
        RefreshSidebarSummary();
        RefreshGameDataPickers();
        RefreshQuickChatRulesUi();
        RefreshChampListButtonStates();
        RefreshChampSyncStatusUi();
        UpdateSelectedSpellChampionPreview();
        UpdatePostGameCountdownUi();
        RefreshUpdateBannerText();
        UpdateRepeatStatusUi(_quickChatService.IsRepeating, _quickChatService.ActiveRepeatRule);
        RefreshChannelUi();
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
        Title = $"LoL AFK2Ready ({modeText})";
        ModeBadgeText.Text = modeText;

        if (_isAdminMode)
        {
            ModeBadge.SetResourceReference(Border.BackgroundProperty, "BadgeAdminBg");
            ModeBadge.SetResourceReference(Border.BorderBrushProperty, "BadgeAdminBorder");
            ModeBadgeText.SetResourceReference(TextBlock.ForegroundProperty, "BadgeAdminText");
            if (QuickChatAdminNoticeBanner != null)
                QuickChatAdminNoticeBanner.Visibility = Visibility.Collapsed;
            if (ZhuyinAdminNoticeBanner != null)
                ZhuyinAdminNoticeBanner.Visibility = Visibility.Collapsed;
        }
        else
        {
            ModeBadge.SetResourceReference(Border.BackgroundProperty, "BadgeStdBg");
            ModeBadge.SetResourceReference(Border.BorderBrushProperty, "BadgeStdBorder");
            ModeBadgeText.SetResourceReference(TextBlock.ForegroundProperty, "BadgeStdText");
            if (QuickChatAdminNoticeBanner != null)
                QuickChatAdminNoticeBanner.Visibility = Visibility.Visible;
            if (ZhuyinAdminNoticeBanner != null)
                ZhuyinAdminNoticeBanner.Visibility = Visibility.Visible;
        }
    }

    private void OnChampSpellsSectionChanged(object sender, RoutedEventArgs e)
    {
        if (AramSectionPanel == null || SrSectionPanel == null) return;
        bool isAram = ChampSectionAramRadio.IsChecked == true;
        AramSectionPanel.Visibility = isAram ? Visibility.Visible : Visibility.Collapsed;
        SrSectionPanel.Visibility = isAram ? Visibility.Collapsed : Visibility.Visible;
    }

    private void OnNavTabChanged(object sender, RoutedEventArgs e)
    {
        if (FocusTabPanel == null || AramTabPanel == null || ExperimentalTabPanel == null || ZhuyinTabPanel == null || HonorReportTabPanel == null || LogTabPanel == null || SystemTabPanel == null) return;

        FocusTabPanel.Visibility = NavFocusTab.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        AramTabPanel.Visibility = NavAramTab.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        ExperimentalTabPanel.Visibility = NavQuickChatTab.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        ZhuyinTabPanel.Visibility = NavZhuyinTab.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        HonorReportTabPanel.Visibility = NavHonorReportTab.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        OtherTabPanel.Visibility = NavOtherTab.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        LogTabPanel.Visibility = NavLogTab.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        SystemTabPanel.Visibility = NavSystemTab.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
    }

    private void RefreshSidebarSummary()
    {
        string on = LocalizationService.Get("Str_On");
        string off = LocalizationService.Get("Str_Off");

        SidebarFocusSummary.Text = LocalizationService.Format("Str_SummaryFocus", _settings.FocusGuardEnabled ? on : off);
        SidebarQueueSummary.Text = LocalizationService.Format("Str_SummaryQueue", _settings.AutoAcceptEnabled ? on : off);
        SidebarAramSummary.Text = LocalizationService.Format("Str_SummaryAram", _settings.AramBenchSniperEnabled ? on : off);
        bool anySpellsOn = _settings.AutoSummonerSpellsEnabled || _settings.AramAutoSummonerSpellsEnabled;
        SidebarSpellSummary.Text = LocalizationService.Format("Str_SummarySpell", anySpellsOn ? on : off);
        SidebarBathroomSummary.Text = LocalizationService.Format(
            "Str_SummaryBathroomBreak",
            _settings.BathroomBreakEnabled ? on : off);
        if (_quickChatService != null && _quickChatService.IsRepeating && _quickChatService.ActiveRepeatRule != null)
        {
            SidebarChatSummary.Text = LocalizationService.Format("Str_SummaryChatRepeating", _quickChatService.ActiveRepeatRule.KeyName);
            SidebarChatSummary.SetResourceReference(TextBlock.ForegroundProperty, "RiskBannerText");
            SidebarChatSummary.FontWeight = FontWeights.Bold;
        }
        else
        {
            SidebarChatSummary.Text = LocalizationService.Format("Str_SummaryChat", _settings.QuickChatEnabled ? on : off);
            SidebarChatSummary.SetResourceReference(TextBlock.ForegroundProperty, "RiskBannerText");
            SidebarChatSummary.FontWeight = _settings.QuickChatEnabled ? FontWeights.Bold : FontWeights.Normal;
        }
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
        IReadOnlyList<SummonerSpellInfo> allSpells = _gameDataService.GetSpells();
        IReadOnlyList<SummonerSpellInfo> srSpells = _gameDataService.GetSummonersRiftSpells();
        IReadOnlyList<SummonerSpellInfo> aramSpells = _gameDataService.GetAramSpells();

        GameDataStatusText.Text = champs.Count > 0
            ? LocalizationService.Format("Str_GameDataLoaded", champs.Count, allSpells.Count)
            : LocalizationService.Get("Str_GameDataWaiting");

        int? prevS1 = (Spell1ComboBox.SelectedItem as SpellComboItemView)?.Spell.Id;
        int? prevS2 = (Spell2ComboBox.SelectedItem as SpellComboItemView)?.Spell.Id;

        List<SpellComboItemView> srSpellItems = srSpells
            .Select(s => new SpellComboItemView
            {
                Spell = s,
                Icon = _gameDataService.GetSpellIcon(s.Id)
            })
            .ToList();

        Spell1ComboBox.ItemsSource = srSpellItems;
        Spell2ComboBox.ItemsSource = srSpellItems;

        Spell1ComboBox.SelectedItem = srSpellItems.FirstOrDefault(s => s.Spell.Id == (prevS1 ?? 4)) ?? srSpellItems.FirstOrDefault();
        Spell2ComboBox.SelectedItem = srSpellItems.FirstOrDefault(s => s.Spell.Id == (prevS2 ?? 14)) ?? srSpellItems.FirstOrDefault();

        int? prevAramS1 = (AramSpell1ComboBox.SelectedItem as SpellComboItemView)?.Spell.Id;
        int? prevAramS2 = (AramSpell2ComboBox.SelectedItem as SpellComboItemView)?.Spell.Id;

        List<SpellComboItemView> aramSpellItems = aramSpells
            .Select(s => new SpellComboItemView
            {
                Spell = s,
                Icon = _gameDataService.GetSpellIcon(s.Id)
            })
            .ToList();

        bool prevInit = _isInitializing;
        _isInitializing = true;
        AramDefaultSpell1ComboBox.ItemsSource = aramSpellItems;
        AramDefaultSpell2ComboBox.ItemsSource = aramSpellItems;
        AramDefaultSpell1ComboBox.SelectedItem = aramSpellItems.FirstOrDefault(s => s.Spell.Id == _settings.AramDefaultSpell1Id)
                                                  ?? aramSpellItems.FirstOrDefault(s => s.Spell.Id == 4)
                                                  ?? aramSpellItems.FirstOrDefault();
        AramDefaultSpell2ComboBox.SelectedItem = aramSpellItems.FirstOrDefault(s => s.Spell.Id == _settings.AramDefaultSpell2Id)
                                                  ?? aramSpellItems.FirstOrDefault(s => s.Spell.Id == 32)
                                                  ?? aramSpellItems.FirstOrDefault();
        _isInitializing = prevInit;

        AramSpell1ComboBox.ItemsSource = aramSpellItems;
        AramSpell2ComboBox.ItemsSource = aramSpellItems;
        AramSpell1ComboBox.SelectedItem = aramSpellItems.FirstOrDefault(s => s.Spell.Id == (prevAramS1 ?? 4)) ?? aramSpellItems.FirstOrDefault();
        AramSpell2ComboBox.SelectedItem = aramSpellItems.FirstOrDefault(s => s.Spell.Id == (prevAramS2 ?? 32)) ?? aramSpellItems.FirstOrDefault();

        UpdateSelectedSpellChampionPreview();
        UpdateSelectedAramSpellChampionPreview();
        RefreshAramWishlistUi();
        RefreshAutoBanUi();
        RefreshAutoHoverUi();
        RefreshSpellRulesUi();
        RefreshAramSpellRulesUi();
        RefreshAutoReportChampionsUi();
        RefreshBlacklistUi();
    }

    private void UpdateSelectedSpellChampionPreview()
    {
        if (_selectedSpellChampion == null)
        {
            SelectedSpellChampIcon.Source = null;
            SelectedSpellChampText.Text = LocalizationService.Get("Str_NoChampionSelected");
        }
        else
        {
            SelectedSpellChampIcon.Source = _gameDataService.GetChampionIcon(_selectedSpellChampion.Id);
            SelectedSpellChampText.Text = _selectedSpellChampion.Name;
        }
    }

    private void UpdateSelectedAramSpellChampionPreview()
    {
        if (_selectedAramSpellChampion == null)
        {
            SelectedAramSpellChampIcon.Source = null;
            SelectedAramSpellChampText.Text = LocalizationService.Get("Str_NoChampionSelected");
        }
        else
        {
            SelectedAramSpellChampIcon.Source = _gameDataService.GetChampionIcon(_selectedAramSpellChampion.Id);
            SelectedAramSpellChampText.Text = _selectedAramSpellChampion.Name;
        }
    }

    private void RefreshAramWishlistUi()
    {
        List<WishlistItemView> items = _settings.AramWishlistChampionIds
            .Select((id, idx) => new WishlistItemView
            {
                ChampionId = id,
                RankText = $"#{idx + 1}",
                ChampionName = _gameDataService.GetChampionName(id),
                Icon = _gameDataService.GetChampionIcon(id)
            })
            .ToList();

        AramWishlistBox.ItemsSource = items;
        RefreshChampListButtonStates();
    }

    private void RefreshAutoBanUi()
    {
        if (AutoBanListBox == null) return;
        List<WishlistItemView> items = _settings.AutoBanChampionIds
            .Take(3)
            .Select((id, idx) => new WishlistItemView
            {
                ChampionId = id,
                RankText = $"#{idx + 1}",
                ChampionName = _gameDataService.GetChampionName(id),
                Icon = _gameDataService.GetChampionIcon(id)
            })
            .ToList();

        AutoBanListBox.ItemsSource = items;
        if (AddAutoBanButton != null)
        {
            bool canAdd = _settings.AutoBanChampionIds.Count < 3;
            AddAutoBanButton.IsEnabled = canAdd;
            AddAutoBanButton.Opacity = canAdd ? 1.0 : 0.45;
        }
        RefreshChampListButtonStates();
    }

    private void OnPickAutoBanChampionClick(object sender, RoutedEventArgs e)
    {
        if (_settings.AutoBanChampionIds.Count >= 3) return;

        int remainingSlots = Math.Max(0, 3 - _settings.AutoBanChampionIds.Count);
        ChampionPickerDialog picker = new(
            _gameDataService,
            multiSelect: true,
            existingChampionIds: _settings.AutoBanChampionIds,
            maxSelectionCount: remainingSlots)
        { Owner = this };

        if (picker.ShowDialog() == true && picker.SelectedChampions.Count > 0)
        {
            bool changed = false;
            var conflictedNames = new List<string>();
            foreach (ChampionInfo champ in picker.SelectedChampions)
            {
                if (_settings.AutoBanChampionIds.Count >= 3) break;
                if (_settings.AutoHoverChampionIds.Contains(champ.Id))
                {
                    conflictedNames.Add(champ.Name);
                    continue;
                }
                if (!_settings.AutoBanChampionIds.Contains(champ.Id))
                {
                    _settings.AutoBanChampionIds.Add(champ.Id);
                    changed = true;
                }
            }

            if (conflictedNames.Count > 0)
            {
                MessageBox.Show(
                    this,
                    LocalizationService.Format("Str_AutoBanConflictWithHover", string.Join(", ", conflictedNames)),
                    LocalizationService.Get("Str_AutoBanTitle"),
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }

            if (changed)
            {
                SaveAndSyncAutomationSettings();
                RefreshAutoBanUi();
            }
        }
    }

    private void OnMoveAutoBanUpClick(object sender, RoutedEventArgs e)
    {
        if (AutoBanListBox.SelectedItems.Count != 1) return;
        int idx = AutoBanListBox.SelectedIndex;
        if (idx <= 0 || idx >= _settings.AutoBanChampionIds.Count) return;

        (_settings.AutoBanChampionIds[idx - 1], _settings.AutoBanChampionIds[idx]) =
            (_settings.AutoBanChampionIds[idx], _settings.AutoBanChampionIds[idx - 1]);

        SaveAndSyncAutomationSettings();
        RefreshAutoBanUi();
        AutoBanListBox.SelectedIndex = idx - 1;
    }

    private void OnMoveAutoBanDownClick(object sender, RoutedEventArgs e)
    {
        if (AutoBanListBox.SelectedItems.Count != 1) return;
        int idx = AutoBanListBox.SelectedIndex;
        if (idx < 0 || idx >= _settings.AutoBanChampionIds.Count - 1) return;

        (_settings.AutoBanChampionIds[idx + 1], _settings.AutoBanChampionIds[idx]) =
            (_settings.AutoBanChampionIds[idx], _settings.AutoBanChampionIds[idx + 1]);

        SaveAndSyncAutomationSettings();
        RefreshAutoBanUi();
        AutoBanListBox.SelectedIndex = idx + 1;
    }

    private void OnRemoveAutoBanClick(object sender, RoutedEventArgs e)
    {
        List<int> selectedIds = AutoBanListBox.SelectedItems
            .OfType<WishlistItemView>()
            .Select(x => x.ChampionId)
            .ToList();
        if (selectedIds.Count == 0) return;

        var removeSet = new HashSet<int>(selectedIds);
        _settings.AutoBanChampionIds.RemoveAll(id => removeSet.Contains(id));
        SaveAndSyncAutomationSettings();
        RefreshAutoBanUi();
    }

    private void OnAutoBanSliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (AutoBanValueBox == null) return;
        int sec = Math.Clamp((int)Math.Round(e.NewValue), 1, 15);
        AutoBanValueBox.Text = sec.ToString();

        if (_isInitializing) return;
        _settings.AutoBanConfirmRemainingSeconds = sec;
        SaveAndSyncAutomationSettings();
    }

    private void RefreshAutoHoverUi()
    {
        List<WishlistItemView> items = _settings.AutoHoverChampionIds
            .Take(3)
            .Select((id, idx) => new WishlistItemView
            {
                ChampionId = id,
                RankText = $"#{idx + 1}",
                ChampionName = _gameDataService.GetChampionName(id),
                Icon = _gameDataService.GetChampionIcon(id)
            })
            .ToList();

        AutoHoverListBox.ItemsSource = items;
        if (AddAutoHoverButton != null)
        {
            bool canAdd = _settings.AutoHoverChampionIds.Count < 3;
            AddAutoHoverButton.IsEnabled = canAdd;
            AddAutoHoverButton.Opacity = canAdd ? 1.0 : 0.45;
        }
        RefreshChampListButtonStates();
    }

    private void OnPickAutoHoverChampionClick(object sender, RoutedEventArgs e)
    {
        if (_settings.AutoHoverChampionIds.Count >= 3) return;

        int remainingSlots = Math.Max(0, 3 - _settings.AutoHoverChampionIds.Count);
        ChampionPickerDialog picker = new(
            _gameDataService,
            multiSelect: true,
            existingChampionIds: _settings.AutoHoverChampionIds,
            maxSelectionCount: remainingSlots)
        { Owner = this };

        if (picker.ShowDialog() == true && picker.SelectedChampions.Count > 0)
        {
            bool changed = false;
            var conflictedNames = new List<string>();
            foreach (ChampionInfo champ in picker.SelectedChampions)
            {
                if (_settings.AutoHoverChampionIds.Count >= 3) break;
                if (_settings.AutoBanChampionIds.Contains(champ.Id))
                {
                    conflictedNames.Add(champ.Name);
                    continue;
                }
                if (!_settings.AutoHoverChampionIds.Contains(champ.Id))
                {
                    _settings.AutoHoverChampionIds.Add(champ.Id);
                    changed = true;
                }
            }

            if (conflictedNames.Count > 0)
            {
                MessageBox.Show(
                    this,
                    LocalizationService.Format("Str_AutoHoverConflictWithBan", string.Join(", ", conflictedNames)),
                    LocalizationService.Get("Str_AutoHoverTitle"),
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }

            if (changed)
            {
                SaveAndSyncAutomationSettings();
                RefreshAutoHoverUi();
            }
        }
    }

    private void OnMoveAutoHoverUpClick(object sender, RoutedEventArgs e)
    {
        if (AutoHoverListBox.SelectedItems.Count != 1) return;
        int idx = AutoHoverListBox.SelectedIndex;
        if (idx <= 0 || idx >= _settings.AutoHoverChampionIds.Count) return;

        (_settings.AutoHoverChampionIds[idx - 1], _settings.AutoHoverChampionIds[idx]) =
            (_settings.AutoHoverChampionIds[idx], _settings.AutoHoverChampionIds[idx - 1]);

        SaveAndSyncAutomationSettings();
        RefreshAutoHoverUi();
        AutoHoverListBox.SelectedIndex = idx - 1;
    }

    private void OnMoveAutoHoverDownClick(object sender, RoutedEventArgs e)
    {
        if (AutoHoverListBox.SelectedItems.Count != 1) return;
        int idx = AutoHoverListBox.SelectedIndex;
        if (idx < 0 || idx >= _settings.AutoHoverChampionIds.Count - 1) return;

        (_settings.AutoHoverChampionIds[idx + 1], _settings.AutoHoverChampionIds[idx]) =
            (_settings.AutoHoverChampionIds[idx], _settings.AutoHoverChampionIds[idx + 1]);

        SaveAndSyncAutomationSettings();
        RefreshAutoHoverUi();
        AutoHoverListBox.SelectedIndex = idx + 1;
    }

    private void OnRemoveAutoHoverClick(object sender, RoutedEventArgs e)
    {
        List<int> selectedIds = AutoHoverListBox.SelectedItems
            .OfType<WishlistItemView>()
            .Select(x => x.ChampionId)
            .ToList();
        if (selectedIds.Count == 0) return;

        var removeSet = new HashSet<int>(selectedIds);
        _settings.AutoHoverChampionIds.RemoveAll(id => removeSet.Contains(id));
        SaveAndSyncAutomationSettings();
        RefreshAutoHoverUi();
    }

    private void OnAutoHoverModeChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing || AutoHoverModeComboBox == null) return;
        string modeTag = (AutoHoverModeComboBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "All";
        _settings.AutoHoverMode = Enum.TryParse<SpellRuleMode>(modeTag, out SpellRuleMode parsed)
            ? parsed
            : SpellRuleMode.All;
        SaveAndSyncAutomationSettings();
    }

    private void OnAutoLockInSliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (AutoLockInValueBox == null) return;
        int sec = Math.Clamp((int)Math.Round(e.NewValue), 1, 15);
        AutoLockInValueBox.Text = sec.ToString();

        if (_isInitializing) return;
        _settings.AutoLockInRemainingSeconds = sec;
        SaveAndSyncAutomationSettings();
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
                    ChampionIcon = _gameDataService.GetChampionIcon(r.ChampionId),
                    ChampionName = champ,
                    Spell1Icon = _gameDataService.GetSpellIcon(r.Spell1Id),
                    Spell1Name = dName,
                    Spell2Icon = _gameDataService.GetSpellIcon(r.Spell2Id),
                    Spell2Name = fName,
                    ModeLabel = modeLabel
                };
            })
            .ToList();

        SpellRulesListBox.ItemsSource = items;
        RefreshChampListButtonStates();
    }

    private void RefreshAramSpellRulesUi()
    {
        List<SpellRuleItemView> items = _settings.AramChampionSpellRules
            .Select(r =>
            {
                string champ = string.IsNullOrEmpty(r.ChampionName)
                    ? _gameDataService.GetChampionName(r.ChampionId)
                    : r.ChampionName;
                string dName = _gameDataService.GetSpellName(r.Spell1Id);
                string fName = _gameDataService.GetSpellName(r.Spell2Id);

                return new SpellRuleItemView
                {
                    Rule = r,
                    ChampionIcon = _gameDataService.GetChampionIcon(r.ChampionId),
                    ChampionName = champ,
                    Spell1Icon = _gameDataService.GetSpellIcon(r.Spell1Id),
                    Spell1Name = dName,
                    Spell2Icon = _gameDataService.GetSpellIcon(r.Spell2Id),
                    Spell2Name = fName,
                    ModeLabel = LocalizationService.Get("Str_ModeAramOnly")
                };
            })
            .ToList();

        AramSpellRulesListBox.ItemsSource = items;
        RefreshChampListButtonStates();
    }

    private async void OnRefreshGameDataClick(object sender, RoutedEventArgs e)
    {
        bool ok = await _lcuService.RefreshGameDataNowAsync();
        if (!ok)
        {
            AppendLog(new LogEntry(LogCategory.Warn, LocalizationService.Get("Log_LcuNotConnected")));
        }
    }

    private void OnPickAramChampionClick(object sender, RoutedEventArgs e)
    {
        ChampionPickerDialog picker = new(
            _gameDataService,
            multiSelect: true,
            existingChampionIds: _settings.AramWishlistChampionIds)
        { Owner = this };

        if (picker.ShowDialog() == true && picker.SelectedChampions.Count > 0)
        {
            bool changed = false;
            foreach (ChampionInfo champ in picker.SelectedChampions)
            {
                if (!_settings.AramWishlistChampionIds.Contains(champ.Id))
                {
                    _settings.AramWishlistChampionIds.Add(champ.Id);
                    changed = true;
                }
            }

            if (changed)
            {
                SaveAndSyncAutomationSettings();
                RefreshAramWishlistUi();
            }
        }
    }

    private void OnPickSpellChampionClick(object sender, RoutedEventArgs e)
    {
        ChampionPickerDialog picker = new(_gameDataService) { Owner = this };
        if (picker.ShowDialog() == true && picker.SelectedChampion != null)
        {
            _selectedSpellChampion = picker.SelectedChampion;
            UpdateSelectedSpellChampionPreview();
        }
    }

    private void OnPickAramSpellChampionClick(object sender, RoutedEventArgs e)
    {
        ChampionPickerDialog picker = new(_gameDataService) { Owner = this };
        if (picker.ShowDialog() == true && picker.SelectedChampion != null)
        {
            _selectedAramSpellChampion = picker.SelectedChampion;
            UpdateSelectedAramSpellChampionPreview();
        }
    }

    private void OnAramDefaultSpellChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing) return;
        if (AramDefaultSpell1ComboBox.SelectedItem is SpellComboItemView s1)
            _settings.AramDefaultSpell1Id = s1.Spell.Id;
        if (AramDefaultSpell2ComboBox.SelectedItem is SpellComboItemView s2)
            _settings.AramDefaultSpell2Id = s2.Spell.Id;
        SaveAndSyncAutomationSettings();
    }

    private void OnChampListSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        RefreshChampListButtonStates();
    }

    private void RefreshChampListButtonStates()
    {
        UpdateWishlistActionButtons(AramWishlistBox, AramMoveUpButton, AramMoveDownButton, AramRemoveButton);
        UpdateWishlistActionButtons(AutoBanListBox, AutoBanMoveUpButton, AutoBanMoveDownButton, AutoBanRemoveButton);
        UpdateWishlistActionButtons(AutoHoverListBox, AutoHoverMoveUpButton, AutoHoverMoveDownButton, AutoHoverRemoveButton);
        UpdateSpellRuleDeleteButton(AramSpellRulesListBox, DeleteAramSpellRuleButton);
        UpdateSpellRuleDeleteButton(SpellRulesListBox, DeleteSpellRuleButton);
    }

    private static void UpdateWishlistActionButtons(ListBox? box, Button? moveUpBtn, Button? moveDownBtn, Button? removeBtn)
    {
        if (box == null) return;
        int count = box.SelectedItems.Count;
        int idx = box.SelectedIndex;

        if (moveUpBtn != null)
            moveUpBtn.IsEnabled = count == 1 && idx > 0;
        if (moveDownBtn != null)
            moveDownBtn.IsEnabled = count == 1 && idx >= 0 && idx < box.Items.Count - 1;
        if (removeBtn != null)
        {
            removeBtn.IsEnabled = count > 0;
            removeBtn.Content = count > 1
                ? LocalizationService.Format("Str_RemoveWithCount", count)
                : LocalizationService.Get("Str_Remove");
        }
    }

    private static void UpdateSpellRuleDeleteButton(ListBox? box, Button? deleteBtn)
    {
        if (box == null || deleteBtn == null) return;
        int count = box.SelectedItems.Count;
        deleteBtn.IsEnabled = count > 0;
        deleteBtn.Content = count > 1
            ? LocalizationService.Format("Str_DeleteRuleWithCount", count)
            : LocalizationService.Get("Str_DeleteRule");
    }

    private void OnMoveAramUpClick(object sender, RoutedEventArgs e)
    {
        if (AramWishlistBox.SelectedItems.Count != 1) return;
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
        if (AramWishlistBox.SelectedItems.Count != 1) return;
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
        List<int> selectedIds = AramWishlistBox.SelectedItems
            .OfType<WishlistItemView>()
            .Select(x => x.ChampionId)
            .ToList();
        if (selectedIds.Count == 0) return;

        var removeSet = new HashSet<int>(selectedIds);
        _settings.AramWishlistChampionIds.RemoveAll(id => removeSet.Contains(id));
        SaveAndSyncAutomationSettings();
        RefreshAramWishlistUi();
    }

    private void OnAddSpellRuleClick(object sender, RoutedEventArgs e)
    {
        if (_selectedSpellChampion == null) return;
        if (Spell1ComboBox.SelectedItem is not SpellComboItemView s1) return;
        if (Spell2ComboBox.SelectedItem is not SpellComboItemView s2) return;

        SpellRuleMode mode = SpellRuleMode.SummonersRiftOnly;

        ChampionSpellRule? existing = _settings.ChampionSpellRules
            .FirstOrDefault(r => r.ChampionId == _selectedSpellChampion.Id);

        if (existing != null)
        {
            existing.ChampionName = _selectedSpellChampion.Name;
            existing.Spell1Id = s1.Spell.Id;
            existing.Spell2Id = s2.Spell.Id;
            existing.Mode = mode;
        }
        else
        {
            _settings.ChampionSpellRules.Add(new ChampionSpellRule
            {
                ChampionId = _selectedSpellChampion.Id,
                ChampionName = _selectedSpellChampion.Name,
                Spell1Id = s1.Spell.Id,
                Spell2Id = s2.Spell.Id,
                Mode = mode
            });
        }

        SaveAndSyncAutomationSettings();
        RefreshSpellRulesUi();
    }

    private void OnDeleteSpellRuleClick(object sender, RoutedEventArgs e)
    {
        List<ChampionSpellRule> selectedRules = SpellRulesListBox.SelectedItems
            .OfType<SpellRuleItemView>()
            .Select(x => x.Rule)
            .ToList();
        if (selectedRules.Count == 0) return;

        foreach (ChampionSpellRule rule in selectedRules)
        {
            _settings.ChampionSpellRules.Remove(rule);
        }
        SaveAndSyncAutomationSettings();
        RefreshSpellRulesUi();
    }

    private void OnAddAramSpellRuleClick(object sender, RoutedEventArgs e)
    {
        if (_selectedAramSpellChampion == null) return;
        if (AramSpell1ComboBox.SelectedItem is not SpellComboItemView s1) return;
        if (AramSpell2ComboBox.SelectedItem is not SpellComboItemView s2) return;

        ChampionSpellRule? existing = _settings.AramChampionSpellRules
            .FirstOrDefault(r => r.ChampionId == _selectedAramSpellChampion.Id);

        if (existing != null)
        {
            existing.ChampionName = _selectedAramSpellChampion.Name;
            existing.Spell1Id = s1.Spell.Id;
            existing.Spell2Id = s2.Spell.Id;
            existing.Mode = SpellRuleMode.AramOnly;
        }
        else
        {
            _settings.AramChampionSpellRules.Add(new ChampionSpellRule
            {
                ChampionId = _selectedAramSpellChampion.Id,
                ChampionName = _selectedAramSpellChampion.Name,
                Spell1Id = s1.Spell.Id,
                Spell2Id = s2.Spell.Id,
                Mode = SpellRuleMode.AramOnly
            });
        }

        SaveAndSyncAutomationSettings();
        RefreshAramSpellRulesUi();
    }

    private void OnDeleteAramSpellRuleClick(object sender, RoutedEventArgs e)
    {
        List<ChampionSpellRule> selectedRules = AramSpellRulesListBox.SelectedItems
            .OfType<SpellRuleItemView>()
            .Select(x => x.Rule)
            .ToList();
        if (selectedRules.Count == 0) return;

        foreach (ChampionSpellRule rule in selectedRules)
        {
            _settings.AramChampionSpellRules.Remove(rule);
        }
        SaveAndSyncAutomationSettings();
        RefreshAramSpellRulesUi();
    }

    private void RefreshQuickChatRulesUi()
    {
        List<QuickChatRuleItemView> items = _settings.QuickChatRules
            .Select(r => new QuickChatRuleItemView
            {
                Rule = r,
                ChannelLabel = LocalizationService.Get(
                    r.Channel == QuickChatChannel.All ? "Str_ChannelAll" : "Str_ChannelTeam"),
                ModeLabel = r.SendMode == QuickChatSendMode.ToggleRepeat
                    ? LocalizationService.Format("Str_ModeRepeatShort", Math.Clamp(r.RepeatIntervalMs, QuickChatService.MinRepeatIntervalMs, QuickChatService.MaxRepeatIntervalMs))
                    : LocalizationService.Get("Str_ModeSingleShort")
            })
            .ToList();

        QuickChatRulesListBox.ItemsSource = items;
    }

    private void OnQuickChatModeChanged(object sender, SelectionChangedEventArgs e)
    {
        if (RepeatIntervalPanel == null || QuickChatModeComboBox == null) return;
        string modeTag = (QuickChatModeComboBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "Single";
        bool isRepeat = string.Equals(modeTag, "ToggleRepeat", StringComparison.OrdinalIgnoreCase);
        RepeatIntervalPanel.IsEnabled = isRepeat;
        RepeatIntervalPanel.Opacity = isRepeat ? 1.0 : 0.5;
    }

    private void OnHotkeyRecordingStarted()
    {
        _quickChatService.SetRecordingPaused(true);
        _zhuyinService?.SetRecordingPaused(true);
        _bathroomBreakService?.SetRecordingPaused(true);
    }

    private void OnHotkeyRecordingEnded()
    {
        _quickChatService.SetRecordingPaused(false);
        _zhuyinService?.SetRecordingPaused(false);
        _bathroomBreakService?.SetRecordingPaused(false);
        ApplyFriendHotkeyServices();
    }

    private void OnRandomPoolHotkeyChanged()
    {
        if (_isInitializing) return;
        _settings.QuickChatRandomPoolKey = RandomPoolHotkeyRecorder.HotkeyText;
        _settingsService.Save(_settings);
        ApplyFriendHotkeyServices();
    }

    private void UpdateHotkeyConflictBanner(IReadOnlyList<string> failedKeys)
    {
        if (QuickChatConflictBanner == null || QuickChatConflictText == null) return;
        if (failedKeys == null || failedKeys.Count == 0)
        {
            QuickChatConflictBanner.Visibility = Visibility.Collapsed;
            return;
        }

        QuickChatConflictText.Text = LocalizationService.Format(
            "Str_HotkeyConflictWarning",
            string.Join(", ", failedKeys));
        QuickChatConflictBanner.Visibility = Visibility.Visible;
    }

    private void OnQuickChatRuleSelected(object sender, SelectionChangedEventArgs e)
    {
        if (QuickChatRulesListBox.SelectedItem is not QuickChatRuleItemView item)
        {
            ClearQuickChatSelectionButton.Visibility = Visibility.Collapsed;
            return;
        }
        ClearQuickChatSelectionButton.Visibility = Visibility.Visible;
        QuickChatHotkeyRecorder.SetHotkey(item.Rule.KeyName, item.Rule.Modifiers, (uint)item.Rule.VirtualKey);
        QuickChatChannelComboBox.SelectedIndex = item.Rule.Channel == QuickChatChannel.All ? 1 : 0;
        QuickChatModeComboBox.SelectedIndex = item.Rule.SendMode == QuickChatSendMode.ToggleRepeat ? 1 : 0;
        QuickChatIntervalBox.Text = Math.Clamp(item.Rule.RepeatIntervalMs, QuickChatService.MinRepeatIntervalMs, QuickChatService.MaxRepeatIntervalMs).ToString();
        QuickChatMessageBox.Text = item.Rule.Message;
    }

    private void OnClearQuickChatSelectionClick(object sender, RoutedEventArgs e)
    {
        QuickChatRulesListBox.SelectedItem = null;
        ClearQuickChatSelectionButton.Visibility = Visibility.Collapsed;
    }

    private static bool IsSameHotkey(QuickChatRule rule, string keyName, HotkeyModifiers modifiers, uint virtualKey)
    {
        if (virtualKey > 0 &&
            HotkeyHelper.TryResolveRule(rule, out HotkeyModifiers ruleMods, out uint ruleVk, out _))
        {
            return ruleMods == modifiers && ruleVk == virtualKey;
        }
        return string.Equals(rule.KeyName, keyName, StringComparison.OrdinalIgnoreCase);
    }

    private void OnQuickChatHotkeyChanged()
    {
        if (_isInitializing) return;
        if (QuickChatRulesListBox.SelectedItem is not QuickChatRuleItemView item) return;

        string newKey = QuickChatHotkeyRecorder.HotkeyText;
        HotkeyModifiers newMods = QuickChatHotkeyRecorder.Modifiers;
        uint newVk = QuickChatHotkeyRecorder.VirtualKey;
        if (string.IsNullOrWhiteSpace(newKey) || newVk == 0) return;

        bool duplicate = _settings.QuickChatRules.Any(r =>
            !ReferenceEquals(r, item.Rule) &&
            IsSameHotkey(r, newKey, newMods, newVk));
        if (duplicate)
        {
            QuickChatHotkeyRecorder.SetHotkey(item.Rule.KeyName, item.Rule.Modifiers, (uint)item.Rule.VirtualKey);
            UpdateHotkeyConflictBanner(new[] { newKey });
            return;
        }

        item.Rule.KeyName = newKey;
        item.Rule.Modifiers = newMods;
        item.Rule.VirtualKey = (int)newVk;

        _settingsService.Save(_settings);
        _quickChatService.ApplyConfiguration(_settings.QuickChatEnabled, _settings.QuickChatRules);
        RefreshQuickChatRulesUi();
        QuickChatRulesListBox.SelectedItem = (QuickChatRulesListBox.ItemsSource as IEnumerable<QuickChatRuleItemView>)
            ?.FirstOrDefault(v => ReferenceEquals(v.Rule, item.Rule));
    }

    private void OnAddQuickChatRuleClick(object sender, RoutedEventArgs e)
    {
        string key = QuickChatHotkeyRecorder.HotkeyText;
        HotkeyModifiers modifiers = QuickChatHotkeyRecorder.Modifiers;
        uint vk = QuickChatHotkeyRecorder.VirtualKey;
        string msg = (QuickChatMessageBox.Text ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(msg)) return;

        string chTag = (QuickChatChannelComboBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "Team";
        QuickChatChannel channel = string.Equals(chTag, "All", StringComparison.OrdinalIgnoreCase)
            ? QuickChatChannel.All
            : QuickChatChannel.Team;

        string modeTag = (QuickChatModeComboBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "Single";
        QuickChatSendMode sendMode = string.Equals(modeTag, "ToggleRepeat", StringComparison.OrdinalIgnoreCase)
            ? QuickChatSendMode.ToggleRepeat
            : QuickChatSendMode.Single;

        int intervalMs = 500;
        if (int.TryParse(QuickChatIntervalBox.Text?.Trim(), out int parsed))
        {
            intervalMs = Math.Clamp(parsed, QuickChatService.MinRepeatIntervalMs, QuickChatService.MaxRepeatIntervalMs);
        }
        QuickChatIntervalBox.Text = intervalMs.ToString();

        QuickChatRule? selectedRule = (QuickChatRulesListBox.SelectedItem as QuickChatRuleItemView)?.Rule;
        QuickChatRule? existing = selectedRule ?? _settings.QuickChatRules
            .FirstOrDefault(r => IsSameHotkey(r, key, modifiers, vk));

        if (existing != null)
        {
            _settings.QuickChatRules.RemoveAll(r =>
                !ReferenceEquals(r, existing) &&
                IsSameHotkey(r, key, modifiers, vk));
            existing.KeyName = key;
            existing.Modifiers = modifiers;
            existing.VirtualKey = (int)vk;
            existing.Channel = channel;
            existing.SendMode = sendMode;
            existing.RepeatIntervalMs = intervalMs;
            existing.Message = msg;
        }
        else
        {
            _settings.QuickChatRules.Add(new QuickChatRule
            {
                KeyName = key,
                Modifiers = modifiers,
                VirtualKey = (int)vk,
                Channel = channel,
                SendMode = sendMode,
                RepeatIntervalMs = intervalMs,
                Message = msg
            });
        }

        _settingsService.Save(_settings);
        _quickChatService.ApplyConfiguration(_settings.QuickChatEnabled, _settings.QuickChatRules);
        RefreshQuickChatRulesUi();
    }

    private void OnStopRepeatClick(object sender, RoutedEventArgs e)
    {
        _quickChatService.StopRepeat("UI button");
    }

    private void UpdateRepeatStatusUi(bool active, QuickChatRule? rule)
    {
        if (active && rule != null)
        {
            string msg = LocalizationService.Format("Str_RepeatActiveStatus", rule.KeyName, rule.RepeatIntervalMs);
            RepeatStatusText.Text = msg;
            RepeatStatusBanner.Visibility = Visibility.Visible;
            TopRepeatBadgeText.Text = msg;
            TopRepeatBadge.Visibility = Visibility.Visible;
            _trayService.SetAutoSpamStatus(true, rule.KeyName);
            ShowRepeatBorderOverlay();
        }
        else
        {
            RepeatStatusBanner.Visibility = Visibility.Collapsed;
            TopRepeatBadge.Visibility = Visibility.Collapsed;
            _trayService.SetAutoSpamStatus(false, null);
            HideRepeatBorderOverlay();
        }
        RefreshSidebarSummary();
    }

    private void ShowRepeatBorderOverlay()
    {
        try
        {
            if (_repeatOverlayWindow == null)
            {
                _repeatOverlayWindow = new RepeatOverlayWindow();
            }
            _repeatOverlayWindow.ShowOverlay();
        }
        catch
        {
            // Ignore overlay creation issues
        }
    }

    private void HideRepeatBorderOverlay()
    {
        try
        {
            _repeatOverlayWindow?.HideOverlay();
        }
        catch
        {
            // Ignore overlay hide issues
        }
    }

    private void OnDeleteQuickChatRuleClick(object sender, RoutedEventArgs e)
    {
        if (QuickChatRulesListBox.SelectedItem is not QuickChatRuleItemView item) return;
        _settings.QuickChatRules.Remove(item.Rule);
        _settingsService.Save(_settings);
        _quickChatService.ApplyConfiguration(_settings.QuickChatEnabled, _settings.QuickChatRules);
        RefreshQuickChatRulesUi();
    }

    private void SaveAndSyncAutomationSettings()
    {
        _champSelectService.ForceReapplySpells();
        _champSelectService.UpdateSettings(_settings);
        _settingsService.Save(_settings);
        RefreshSpellToggleReminders();
        _champSyncState = ChampSyncUiState.Pending;
        RefreshChampSyncStatusUi();

        if (_settings.AutoApplyOnSettingChange)
        {
            ScheduleAutoApplyPendingSettings();
        }
        else
        {
            _autoApplyDebounceTimer?.Stop();
        }
    }

    private void ScheduleAutoApplyPendingSettings()
    {
        if (_autoApplyDebounceTimer == null)
        {
            _autoApplyDebounceTimer = new DispatcherTimer(DispatcherPriority.Background, Dispatcher)
            {
                Interval = TimeSpan.FromMilliseconds(200)
            };
            _autoApplyDebounceTimer.Tick += async (_, _) =>
            {
                _autoApplyDebounceTimer.Stop();
                if (!_settings.AutoApplyOnSettingChange) return;
                await ApplyAndLogSettingsAsync(isAutoApply: true);
            };
        }

        _autoApplyDebounceTimer.Stop();
        _autoApplyDebounceTimer.Start();
    }

    private void OnAutoApplyOnChangeToggled(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        _settings.AutoApplyOnSettingChange = AutoApplyOnChangeToggle.IsChecked ?? false;
        _settingsService.Save(_settings);

        if (_settings.AutoApplyOnSettingChange)
        {
            if (_champSyncState == ChampSyncUiState.Pending)
            {
                ScheduleAutoApplyPendingSettings();
            }
        }
        else
        {
            _autoApplyDebounceTimer?.Stop();
        }
    }

    private void RefreshChampSyncStatusUi()
    {
        if (ChampSyncStatusText == null) return;

        switch (_champSyncState)
        {
            case ChampSyncUiState.Pending:
                ChampSyncStatusText.Text = LocalizationService.Get("Str_ChampStatusPending");
                ChampSyncStatusText.SetResourceReference(TextBlock.ForegroundProperty, "AccentGold");
                break;
            case ChampSyncUiState.Applied:
                ChampSyncStatusText.Text = LocalizationService.Get("Str_ChampStatusApplied");
                ChampSyncStatusText.SetResourceReference(TextBlock.ForegroundProperty, "AccentTeal");
                break;
            case ChampSyncUiState.AppliedInChampSelect:
                ChampSyncStatusText.Text = LocalizationService.Get("Str_ChampStatusAppliedInChampSelect");
                ChampSyncStatusText.SetResourceReference(TextBlock.ForegroundProperty, "AccentTeal");
                break;
            default:
                ChampSyncStatusText.Text = LocalizationService.Get("Str_ChampStatusSynced");
                ChampSyncStatusText.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
                break;
        }
    }

    private async void OnSaveAndApplyChampSettingsClick(object sender, RoutedEventArgs e)
    {
        _autoApplyDebounceTimer?.Stop();
        await ApplyAndLogSettingsAsync(isAutoApply: false);
    }

    private async Task ApplyAndLogSettingsAsync(bool isAutoApply)
    {
        _champSelectService.ForceReevaluateNow();
        _champSelectService.UpdateSettings(_settings);
        _settingsService.Save(_settings);
        RefreshSpellToggleReminders();

        bool evaluated = await _lcuService.TriggerImmediateChampSelectPollAsync();
        _champSyncState = evaluated
            ? ChampSyncUiState.AppliedInChampSelect
            : ChampSyncUiState.Applied;
        RefreshChampSyncStatusUi();

        AppendLog(new LogEntry(
            LogCategory.Info,
            LocalizationService.Get(isAutoApply ? "Log_ChampSettingsAutoApplied" : "Log_ChampSettingsApplied")));
    }

    private void RefreshSpellToggleReminders()
    {
        if (AramSpellToggleReminderBanner != null)
        {
            bool showAramReminder = !_settings.AramAutoSummonerSpellsEnabled &&
                                    ((_settings.AramChampionSpellRules?.Count ?? 0) > 0 || _settings.AramDefaultSpellEnabled);
            AramSpellToggleReminderBanner.Visibility = showAramReminder ? Visibility.Visible : Visibility.Collapsed;
        }

        if (SrSpellToggleReminderBanner != null)
        {
            bool showSrReminder = !_settings.AutoSummonerSpellsEnabled &&
                                  (_settings.ChampionSpellRules?.Count ?? 0) > 0;
            SrSpellToggleReminderBanner.Visibility = showSrReminder ? Visibility.Visible : Visibility.Collapsed;
        }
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
        bool phaseChanged = !string.Equals(_lcuPhase, phase, StringComparison.OrdinalIgnoreCase);
        _lcuConnected = connected;
        _lcuPort = port;
        _lcuPhase = phase;
        Dispatcher.BeginInvoke(RefreshConnectionStatusTexts);

        if (connected && phaseChanged)
        {
            if (phase.Equals("GameStart", StringComparison.OrdinalIgnoreCase) ||
                phase.Equals("InProgress", StringComparison.OrdinalIgnoreCase))
            {
                if (_gameLoadingEnteredUtc == DateTime.MinValue)
                    _gameLoadingEnteredUtc = DateTime.UtcNow;
                if (_settings.BlockGameLoadingScreenPopup)
                    _focusGuard?.NotifyLcuTransition("GameLoading", 2500);
            }
            else
            {
                _gameLoadingEnteredUtc = DateTime.MinValue;
            }
        }

        if (connected && phaseChanged &&
            (phase.Equals("ReadyCheck", StringComparison.OrdinalIgnoreCase) ||
             phase.Equals("ChampSelect", StringComparison.OrdinalIgnoreCase) ||
             phase.Equals("InProgress", StringComparison.OrdinalIgnoreCase) ||
             phase.Equals("GameStart", StringComparison.OrdinalIgnoreCase) ||
             phase.Equals("PreEndOfGame", StringComparison.OrdinalIgnoreCase) ||
             phase.Equals("EndOfGame", StringComparison.OrdinalIgnoreCase)))
        {
            int guardMs = phase.Equals("ChampSelect", StringComparison.OrdinalIgnoreCase) ? 2500
                        : phase.Equals("ReadyCheck", StringComparison.OrdinalIgnoreCase) ? 2500
                        : 1800;
            _focusGuard?.NotifyLcuTransition(phase, guardMs);
        }
    }

    private bool IsGameLoadingPhaseNow()
    {
        string phase = _lcuService.CurrentPhase;
        if (phase.Equals("GameStart", StringComparison.OrdinalIgnoreCase))
            return true;
        if (phase.Equals("InProgress", StringComparison.OrdinalIgnoreCase) &&
            _gameLoadingEnteredUtc != DateTime.MinValue &&
            (DateTime.UtcNow - _gameLoadingEnteredUtc).TotalSeconds <= 60)
        {
            return true;
        }
        return false;
    }

    private string GetCurrentFocusPhaseKey()
    {
        string phase = _lcuService.CurrentPhase;
        if (phase.Equals("ReadyCheck", StringComparison.OrdinalIgnoreCase))
            return "ReadyCheck";

        if (IsGameLoadingPhaseNow())
            return "GameLoading";

        if (phase.Equals("PreEndOfGame", StringComparison.OrdinalIgnoreCase) ||
            phase.Equals("EndOfGame", StringComparison.OrdinalIgnoreCase) ||
            phase.Equals("WaitingForStats", StringComparison.OrdinalIgnoreCase))
        {
            return "PostGame";
        }

        if (phase.Equals("ChampSelect", StringComparison.OrdinalIgnoreCase))
        {
            return _champSelectService.IsInEntryGuardWindow
                ? "ChampSelect:Init"
                : $"ChampSelect:{_champSelectService.CurrentSubPhase}";
        }

        return string.Empty;
    }

    private bool IsRelaxedNonCriticalFocusWindowNow()
    {
        return _lcuService.CurrentPhase.Equals("ChampSelect", StringComparison.OrdinalIgnoreCase) &&
               !_champSelectService.IsCriticalPopupWindow;
    }

    private bool IsCriticalFocusWindowNow()
    {
        string phase = _lcuService.CurrentPhase;
        if (phase.Equals("ReadyCheck", StringComparison.OrdinalIgnoreCase))
            return true;

        if (phase.Equals("ChampSelect", StringComparison.OrdinalIgnoreCase))
            return _champSelectService.IsCriticalPopupWindow;

        return false;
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

    private bool ShouldAllowPopupForCurrentPhase()
    {
        if (DateTime.UtcNow < _bathroomBreakReconnectAllowUntilUtc)
            return true;

        string phase = _lcuService.CurrentPhase;
        bool isAram = _lcuService.CurrentGameMode.Equals("ARAM", StringComparison.OrdinalIgnoreCase) ||
                      _lcuService.CurrentMapId == 12;

        if (phase.Equals("ReadyCheck", StringComparison.OrdinalIgnoreCase))
        {
            return isAram ? !_settings.AramBlockReadyCheckPopup : !_settings.SrBlockReadyCheckPopup;
        }

        if (phase.Equals("ChampSelect", StringComparison.OrdinalIgnoreCase))
        {
            if (isAram)
                return _settings.AramAllowChampSelectPopup;

            return _champSelectService.CurrentSubPhase switch
            {
                ChampSelectSubPhase.Planning => _settings.GetEffectiveSrAllowIntentPopup(),
                ChampSelectSubPhase.Banning => _settings.GetEffectiveSrAllowBanPopup(),
                ChampSelectSubPhase.Picking => _settings.GetEffectiveSrAllowPickPopup(),
                ChampSelectSubPhase.Finalization => _settings.GetEffectiveSrAllowPickPopup(),
                _ => !_settings.SrBlockOtherBackgroundPopup
            };
        }

        if (IsGameLoadingPhaseNow())
        {
            return !_settings.BlockGameLoadingScreenPopup;
        }

        if (phase.Equals("PreEndOfGame", StringComparison.OrdinalIgnoreCase) ||
            phase.Equals("EndOfGame", StringComparison.OrdinalIgnoreCase) ||
            phase.Equals("WaitingForStats", StringComparison.OrdinalIgnoreCase))
        {
            return !_settings.BlockPostGamePopup;
        }

        // Home (None), Lobby, Matchmaking, InProgress (active game), and post-game phases must never trigger BLOCK.
        return true;
    }

    private string FormatCurrentPopupPolicyContext()
    {
        string modeLabel = _lcuService.CurrentModeLabel;
        string phase = _lcuService.CurrentPhase;
        bool allowed = ShouldAllowPopupForCurrentPhase();
        string actionLabel = allowed ? "Allow" : "Block";

        if (phase.Equals("ChampSelect", StringComparison.OrdinalIgnoreCase))
        {
            double secLeft = _champSelectService.CurrentPhaseTimeLeftSeconds;
            string critTag = !_champSelectService.IsCriticalPopupWindow
                ? string.Empty
                : (secLeft >= 0 && secLeft <= 12.0 ? " <=12s" : " Init");
            string timeTag = secLeft >= 0
                ? $" ({Math.Max(0, (int)Math.Ceiling(secLeft))}s{critTag})"
                : string.Empty;
            return $"{modeLabel} | ChampSelect:{_champSelectService.CurrentSubPhase}{timeTag} | {actionLabel}";
        }

        return $"{modeLabel} | {phase} | {actionLabel}";
    }

    private void OnFocusPopupDetailToggleChanged(object sender, RoutedEventArgs e)
    {
        if (FocusPopupDetailsPanel == null) return;
        FocusPopupDetailsPanel.Visibility = FocusPopupDetailToggle.IsChecked == true
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private void OnSettingChanged(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;

        _settings.FocusGuardEnabled = FocusGuardToggle.IsChecked ?? true;
        _settings.SrBlockReadyCheckPopup = SrBlockReadyCheckToggle.IsChecked ?? true;
        bool srBlockIntent = SrBlockIntentToggle.IsChecked ?? false;
        bool srBlockBan = SrBlockBanToggle.IsChecked ?? false;
        bool srBlockPick = SrBlockPickToggle.IsChecked ?? false;
        bool aramBlockChampSelect = AramBlockChampSelectToggle.IsChecked ?? false;
        _settings.SrAllowChampSelectIntentPopup = !srBlockIntent;
        _settings.SrAllowChampSelectBanPopup = !srBlockBan;
        _settings.SrAllowChampSelectPickPopup = !srBlockPick;
        _settings.SrAllowChampSelectPopup = !srBlockPick;
        _settings.SrBlockOtherBackgroundPopup = SrBlockOtherBgToggle.IsChecked ?? true;
        _settings.AramBlockReadyCheckPopup = AramBlockReadyCheckToggle.IsChecked ?? true;
        _settings.AramAllowChampSelectPopup = !aramBlockChampSelect;
        _settings.AramBlockOtherBackgroundPopup = AramBlockOtherBgToggle.IsChecked ?? true;
        _settings.BlockGameLoadingScreenPopup = BlockLoadingScreenToggle.IsChecked ?? false;
        _settings.BlockPostGamePopup = BlockPostGamePopupToggle.IsChecked ?? false;
        _focusGuard.BlockLoadingScreenPopup = _settings.BlockGameLoadingScreenPopup;
        _settings.ChampSelectLocalChatNotifyEnabled = ChampSelectLocalChatNotifyToggle.IsChecked ?? true;
        _settings.AutoAcceptEnabled = AutoAcceptToggle.IsChecked ?? false;
        _settings.PostGameExemptionEnabled = PostGameToggle.IsChecked ?? true;
        _settings.AutoPlayAgainEnabled = AutoPlayAgainToggle.IsChecked ?? false;
        _settings.AutoRequeueEnabled = AutoRequeueToggle.IsChecked ?? false;
        _settings.MinimizeToTrayOnClose = MinimizeToTrayToggle.IsChecked ?? true;
        _settings.AramBenchSniperEnabled = AramSniperToggle.IsChecked ?? false;
        _settings.AramAutoSummonerSpellsEnabled = AramAutoSpellsToggle.IsChecked ?? false;
        _settings.AramDefaultSpellEnabled = AramDefaultSpellToggle.IsChecked ?? true;
        _settings.AutoBanEnabled = AutoBanToggle.IsChecked ?? false;
        _settings.AutoBanConfirmEnabled = AutoBanConfirmToggle.IsChecked ?? true;
        _settings.AutoHoverEnabled = AutoHoverToggle.IsChecked ?? false;
        _settings.AutoLockInEnabled = AutoLockInToggle.IsChecked ?? false;
        _settings.AutoSummonerSpellsEnabled = AutoSpellsToggle.IsChecked ?? false;
        _settings.QuickChatEnabled = QuickChatToggle.IsChecked ?? false;

        _focusGuard.IsEnabled = _settings.FocusGuardEnabled;
        _focusGuard.BlockLoadingScreenPopup = _settings.BlockGameLoadingScreenPopup;
        _lcuService.AutoAcceptEnabled = _settings.AutoAcceptEnabled;
        _lcuService.AutoPlayAgainEnabled = _settings.AutoPlayAgainEnabled;
        _lcuService.AutoRequeueEnabled = _settings.AutoRequeueEnabled;
        _quickChatService.ApplyConfiguration(_settings.QuickChatEnabled, _settings.QuickChatRules);
        ApplyFriendHotkeyServices();
        _trayService.UpdateMenuState(_settings.FocusGuardEnabled, _settings.AutoAcceptEnabled);

        RefreshSidebarSummary();
        SaveAndSyncAutomationSettings();
    }

    private void OnDelayChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (DelayValueBox == null) return;
        double val = Math.Round(e.NewValue * 2.0, MidpointRounding.AwayFromZero) / 2.0;
        DelayValueBox.Text = $"{val:0.0}";

        if (_isInitializing) return;
        _settings.AutoAcceptDelaySeconds = val;
        _lcuService.AutoAcceptDelaySeconds = val;
        _settingsService.Save(_settings);
    }

    private void OnPostGameDurationChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (PostGameDurationBox == null) return;
        int sec = Math.Clamp((int)Math.Round(e.NewValue), 5, 120);
        PostGameDurationBox.Text = sec.ToString();

        if (_isInitializing) return;
        _settings.PostGameExemptionDurationSeconds = sec;
        _settingsService.Save(_settings);
    }

    private void OnNumericSecondsBoxKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        e.Handled = true;
        if (sender == DelayValueBox) CommitDelayBox();
        else if (sender == PostGameDurationBox) CommitPostGameDurationBox();
        else if (sender == AutoTransferDelayBox) CommitAutoTransferDelayBox();
        else if (sender == AutoBanValueBox) CommitAutoBanBox();
        else if (sender == AutoLockInValueBox) CommitAutoLockInBox();
    }

    private void OnDelayBoxLostFocus(object sender, RoutedEventArgs e) => CommitDelayBox();
    private void OnPostGameDurationBoxLostFocus(object sender, RoutedEventArgs e) => CommitPostGameDurationBox();
    private void OnAutoTransferDelayBoxLostFocus(object sender, RoutedEventArgs e) => CommitAutoTransferDelayBox();
    private void OnAutoBanBoxLostFocus(object sender, RoutedEventArgs e) => CommitAutoBanBox();
    private void OnAutoLockInBoxLostFocus(object sender, RoutedEventArgs e) => CommitAutoLockInBox();

    private void CommitDelayBox()
    {
        if (_isInitializing || DelayValueBox == null || DelaySlider == null) return;
        string raw = (DelayValueBox.Text ?? string.Empty).Trim().TrimEnd('s', 'S').Replace(',', '.');
        if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed))
        {
            DelayValueBox.Text = $"{_settings.AutoAcceptDelaySeconds:0.0}";
            return;
        }

        double clamped = Math.Clamp(parsed, 0.0, 5.0);
        double snapped = Math.Round(clamped * 2.0, MidpointRounding.AwayFromZero) / 2.0;

        _isInitializing = true;
        DelaySlider.Value = snapped;
        DelayValueBox.Text = $"{snapped:0.0}";
        _isInitializing = false;

        _settings.AutoAcceptDelaySeconds = snapped;
        _lcuService.AutoAcceptDelaySeconds = snapped;
        _settingsService.Save(_settings);
    }

    private void CommitIntSecondsBox(
        TextBox box,
        Slider slider,
        int min,
        int max,
        int currentValue,
        Action<int> applyValue)
    {
        if (_isInitializing || box == null || slider == null) return;
        string raw = (box.Text ?? string.Empty).Trim().TrimEnd('s', 'S').Replace(',', '.');
        if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed))
        {
            box.Text = currentValue.ToString();
            return;
        }

        int sec = Math.Clamp((int)Math.Round(parsed), min, max);

        _isInitializing = true;
        slider.Value = sec;
        box.Text = sec.ToString();
        _isInitializing = false;

        applyValue(sec);
    }

    private void CommitPostGameDurationBox() => CommitIntSecondsBox(
        PostGameDurationBox, PostGameDurationSlider, 5, 120, _settings.PostGameExemptionDurationSeconds,
        sec => { _settings.PostGameExemptionDurationSeconds = sec; _settingsService.Save(_settings); });

    private void CommitAutoTransferDelayBox() => CommitIntSecondsBox(
        AutoTransferDelayBox, AutoTransferDelaySlider, 0, 15, _settings.AutoTransferOwnerDelaySeconds,
        sec => { _settings.AutoTransferOwnerDelaySeconds = sec; _settingsService.Save(_settings); SyncLcuAutoTransferSettings(); });

    private void CommitAutoBanBox() => CommitIntSecondsBox(
        AutoBanValueBox, AutoBanSlider, 1, 15, _settings.AutoBanConfirmRemainingSeconds,
        sec => { _settings.AutoBanConfirmRemainingSeconds = sec; SaveAndSyncAutomationSettings(); });

    private void CommitAutoLockInBox() => CommitIntSecondsBox(
        AutoLockInValueBox, AutoLockInSlider, 1, 15, _settings.AutoLockInRemainingSeconds,
        sec => { _settings.AutoLockInRemainingSeconds = sec; SaveAndSyncAutomationSettings(); });

    private void OnClearLogClick(object sender, RoutedEventArgs e)
    {
        _logs.Clear();
        LogCountText.Text = $"(0 / {MaxLogEntries})";
    }

    private async Task CheckForUpdatesOnStartupAsync(int delayMs = 3000)
    {
        if (delayMs > 0) await Task.Delay(delayMs);
        UpdateCheckResult result = await _updateCheckService.CheckForUpdateAsync();
        if (!result.Success) return;

        SyncRemoteFeatureFlags(result);
        if (!result.UpdateAvailable) return;

        string normalizedLatest = (result.LatestVersion ?? string.Empty).Trim().TrimStart('v', 'V');
        if ((!string.IsNullOrEmpty(_settings.SkippedUpdateVersion) &&
             string.Equals(_settings.SkippedUpdateVersion.Trim().TrimStart('v', 'V'), normalizedLatest, StringComparison.OrdinalIgnoreCase)) ||
            (!string.IsNullOrEmpty(_settings.LastAppliedUpdateVersion) &&
             string.Equals(_settings.LastAppliedUpdateVersion.Trim().TrimStart('v', 'V'), normalizedLatest, StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        await Dispatcher.InvokeAsync(() =>
        {
            _pendingUpdate = result;
            RefreshUpdateBannerText();
            UpdateBanner.Visibility = Visibility.Visible;

            bool autoStart = AppChannelService.IsPreReleaseChannel && _settings.AutoUpdateOnStartupForPreRelease;
            UpdatePromptDialog dialog = new(_updateCheckService, result, AppendLog, autoStart) { Owner = this };
            dialog.ShowDialog();
            if (dialog.ShouldExitApp)
            {
                _settings.LastAppliedUpdateVersion = normalizedLatest;
                _settingsService.Save(_settings);
                ExitApplication();
            }
        });
    }

    private async void OnCheckUpdatesClick(object sender, RoutedEventArgs e)
    {
        CheckUpdatesButton.IsEnabled = false;
        UpdateStatusText.Text = LocalizationService.Get("Str_CheckingUpdates");
        UpdateStatusText.Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184));
        UpdateStatusText.Visibility = Visibility.Visible;

        UpdateCheckResult result = await _updateCheckService.CheckForUpdateAsync();

        CheckUpdatesButton.IsEnabled = true;

        if (!result.Success)
        {
            UpdateStatusText.Text = LocalizationService.Get("Str_UpdateCheckFailed");
            UpdateStatusText.Foreground = new SolidColorBrush(Color.FromRgb(251, 191, 36));
            await HideUpdateStatusAfterDelayAsync();
            return;
        }

        SyncRemoteFeatureFlags(result);

        string normalizedLatest = (result.LatestVersion ?? string.Empty).Trim().TrimStart('v', 'V');
        string normalizedApplied = (_settings.LastAppliedUpdateVersion ?? string.Empty).Trim().TrimStart('v', 'V');
        bool alreadyAppliedSameCore = !string.IsNullOrEmpty(normalizedApplied) &&
            string.Equals(normalizedLatest, normalizedApplied, StringComparison.OrdinalIgnoreCase) &&
            UpdateCheckService.HasSameCoreVersion(normalizedLatest, UpdateCheckService.GetCurrentVersionString());

        if (result.UpdateAvailable && !alreadyAppliedSameCore)
        {
            UpdateStatusText.Visibility = Visibility.Collapsed;
            _pendingUpdate = result;
            RefreshUpdateBannerText();
            UpdateBanner.Visibility = Visibility.Visible;

            UpdatePromptDialog dialog = new(_updateCheckService, result, AppendLog) { Owner = this };
            dialog.ShowDialog();
            if (dialog.ShouldExitApp)
            {
                _settings.LastAppliedUpdateVersion = normalizedLatest;
                _settingsService.Save(_settings);
                ExitApplication();
            }
        }
        else
        {
            UpdateStatusText.Text = LocalizationService.Get("Str_UpToDate");
            UpdateStatusText.Foreground = new SolidColorBrush(Color.FromRgb(94, 234, 212));
            await HideUpdateStatusAfterDelayAsync();
        }
    }

    private void RefreshChannelUi()
    {
        AppChannel currentChannel = AppChannelService.CurrentChannel;
        AppChannel highestUnlocked = AppChannelService.GetHighestTier(
            AppChannelService.ParseChannelOrStable(_settings.UnlockedChannelTier),
            currentChannel);
        bool showDevInBetaBadge = currentChannel == AppChannel.Dev || highestUnlocked == AppChannel.Dev;
        LocalizationService.ShowDevInBetaBadge = showDevInBetaBadge;

        if (_lastAppliedTerminologyChannel != currentChannel || _lastShowDevInBetaBadge != showDevInBetaBadge)
        {
            _lastAppliedTerminologyChannel = currentChannel;
            _lastShowDevInBetaBadge = showDevInBetaBadge;
            LocalizationService.ApplyLanguage(LocalizationService.CurrentLanguage);
            RefreshSidebarSummary();
        }

        VersionLabel.Text = AppChannelService.GetDisplayVersion(UpdateCheckService.GetCurrentVersionString());
        bool isPreRelease = AppChannelService.IsPreReleaseChannel;

        if (isPreRelease)
        {
            Grid.SetColumnSpan(VersionLabel, 2);
            Grid.SetRow(SidebarActionButtonsPanel, 1);
            SidebarActionButtonsPanel.HorizontalAlignment = HorizontalAlignment.Right;
            SidebarActionButtonsPanel.Margin = new Thickness(0, 5, 0, 0);
        }
        else
        {
            Grid.SetColumnSpan(VersionLabel, 1);
            Grid.SetRow(SidebarActionButtonsPanel, 0);
            SidebarActionButtonsPanel.HorizontalAlignment = HorizontalAlignment.Right;
            SidebarActionButtonsPanel.Margin = new Thickness(0);
        }

        bool hasUnlockedPreRelease = highestUnlocked > AppChannel.Stable;

        ChannelUnlockCard.Visibility = hasUnlockedPreRelease ? Visibility.Visible : Visibility.Collapsed;
        ChannelFriendActivePanel.Visibility = hasUnlockedPreRelease ? Visibility.Visible : Visibility.Collapsed;
        ChannelAutoUpdatePanel.Visibility = isPreRelease ? Visibility.Visible : Visibility.Collapsed;
        AutoUpdateButton.Visibility = isPreRelease ? Visibility.Visible : Visibility.Collapsed;

        if (currentChannel == AppChannel.Dev)
        {
            ChannelActiveTitleText.Text = LocalizationService.Get("Str_ChannelDevActiveTitle");
            ChannelActiveDescText.Text = LocalizationService.Get("Str_ChannelDevActiveDesc");
        }
        else if (currentChannel == AppChannel.Beta)
        {
            ChannelActiveTitleText.Text = LocalizationService.Get("Str_ChannelBetaActiveTitle");
            ChannelActiveDescText.Text = LocalizationService.Get("Str_ChannelBetaActiveDesc");
        }
        else
        {
            ChannelActiveTitleText.Text = LocalizationService.Get("Str_ChannelStableActiveTitle");
            ChannelActiveDescText.Text = LocalizationService.Get("Str_ChannelStableActiveDesc");
        }

        if (ChannelSwitchComboBox != null)
        {
            bool prevInit = _isInitializing;
            _isInitializing = true;
            ChannelSwitchComboBox.Items.Clear();
            ChannelSwitchComboBox.Items.Add(new ComboBoxItem
            {
                Content = LocalizationService.Get("Str_ChannelOptionStable"),
                Tag = "stable"
            });
            if (highestUnlocked >= AppChannel.Beta)
            {
                ChannelSwitchComboBox.Items.Add(new ComboBoxItem
                {
                    Content = LocalizationService.Get("Str_ChannelOptionBeta"),
                    Tag = "beta"
                });
            }
            if (highestUnlocked >= AppChannel.Dev)
            {
                ChannelSwitchComboBox.Items.Add(new ComboBoxItem
                {
                    Content = LocalizationService.Get("Str_ChannelOptionDev"),
                    Tag = "dev"
                });
            }
            SelectComboBoxByTag(ChannelSwitchComboBox, AppChannelService.ChannelToString(currentChannel));
            _isInitializing = prevInit;
        }

        if (ThemeComboBox != null && ThemeNiloongItem != null)
        {
            bool prevInit = _isInitializing;
            _isInitializing = true;
            if (isPreRelease)
            {
                if (!ThemeComboBox.Items.Contains(ThemeNiloongItem))
                {
                    ThemeComboBox.Items.Add(ThemeNiloongItem);
                }
            }
            else
            {
                ThemeComboBox.Items.Remove(ThemeNiloongItem);
            }

            string safeTheme = ThemeService.ResolveThemeForCurrentChannel(_settings.Theme);
            if (!string.Equals(_settings.Theme, safeTheme, StringComparison.Ordinal) ||
                !string.Equals(ThemeService.CurrentTheme, safeTheme, StringComparison.Ordinal))
            {
                _settings.Theme = safeTheme;
                ThemeService.ApplyTheme(safeTheme);
                _settingsService.Save(_settings);
            }
            SelectThemeInCombo(safeTheme);
            _isInitializing = prevInit;
        }

        bool randomPoolUnlocked = FeatureFlags.IsEnabled(FeatureFlagKeys.RandomQuotePool);
        bool multiSearchUnlocked = FeatureFlags.IsEnabled(FeatureFlagKeys.LobbyMultiSearch);
        bool isChineseUi = LocalizationService.IsCurrentLanguageChinese;
        bool zhuyinUnlocked = FeatureFlags.IsEnabled(FeatureFlagKeys.ZhuyinTradSimpToggle) && isChineseUi;
        bool autoSimpUnlocked = FeatureFlags.IsEnabled(FeatureFlagKeys.QuickChatAutoSimplified) && isChineseUi;

        FriendRandomQuotePoolCard.Visibility = randomPoolUnlocked ? Visibility.Visible : Visibility.Collapsed;
        FriendMultiSearchCard.Visibility = multiSearchUnlocked ? Visibility.Visible : Visibility.Collapsed;
        NavZhuyinTab.Visibility = zhuyinUnlocked ? Visibility.Visible : Visibility.Collapsed;
        if (!zhuyinUnlocked && NavZhuyinTab.IsChecked == true)
        {
            NavFocusTab.IsChecked = true;
        }
        QuickChatConvertCard.Visibility = autoSimpUnlocked ? Visibility.Visible : Visibility.Collapsed;
        DevChannelMatrixCard.Visibility = AppChannelService.IsPreReleaseChannel ? Visibility.Visible : Visibility.Collapsed;
        DevAutoTransferOwnerCard.Visibility = FeatureFlags.IsEnabled(FeatureFlagKeys.AutoTransferLobbyOwner)
            ? Visibility.Visible
            : Visibility.Collapsed;
        BetaChampSelectAutoChatCard.Visibility = FeatureFlags.IsEnabled(FeatureFlagKeys.ChampSelectAutoChat)
            ? Visibility.Visible
            : Visibility.Collapsed;

        bool autoReportUnlocked = FeatureFlags.IsEnabled(FeatureFlagKeys.PostGameHonorReport);
        bool simplifiedIdUnlocked = FeatureFlags.IsEnabled(FeatureFlagKeys.AutoReportSimplifiedId);
        NavHonorReportTab.Visibility = Visibility.Visible;
        NavHonorReportTab.Content = LocalizationService.Get(autoReportUnlocked ? "Str_NavHonorReport" : "Str_NavAutoHonor");
        AutoReportCard.Visibility = autoReportUnlocked ? Visibility.Visible : Visibility.Collapsed;
        AutoReportSimplifiedIdCard.Visibility = simplifiedIdUnlocked ? Visibility.Visible : Visibility.Collapsed;
        AutoReportBlacklistCard.Visibility = autoReportUnlocked ? Visibility.Visible : Visibility.Collapsed;

        BetaF12LoopHintBanner.Visibility = isPreRelease ? Visibility.Visible : Visibility.Collapsed;
        if (isPreRelease)
        {
            EnsureBetaDefaultF12LoopRule();
        }

        RefreshZhuyinStateUi();
        RefreshChannelMatrixUi();
        SyncLcuAutoTransferSettings();
        SyncLcuHonorReportSettings();

        ApplyFriendHotkeyServices();
    }

    private void EnsureBetaDefaultF12LoopRule()
    {
        if (_settings.BetaDefaultF12LoopSeeded) return;
        _settings.BetaDefaultF12LoopSeeded = true;

        bool hasF10 = _settings.QuickChatRules.Any(r =>
            string.Equals(r.KeyName, "F10", StringComparison.OrdinalIgnoreCase));
        if (!hasF10)
        {
            _settings.QuickChatRules.Add(new QuickChatRule
            {
                KeyName = "F10",
                Modifiers = HotkeyModifiers.None,
                VirtualKey = 0x79,
                Channel = QuickChatChannel.All,
                SendMode = QuickChatSendMode.ToggleRepeat,
                RepeatIntervalMs = 300,
                Message = "?"
            });
            RefreshQuickChatRulesUi();
            _quickChatService?.ApplyConfiguration(_settings.QuickChatEnabled, _settings.QuickChatRules);
        }

        _settingsService.Save(_settings);
    }

    private void SyncLcuHonorReportSettings()
    {
        if (_lcuService == null) return;
        bool autoReportUnlocked = FeatureFlags.IsEnabled(FeatureFlagKeys.PostGameHonorReport);
        bool simplifiedIdUnlocked = FeatureFlags.IsEnabled(FeatureFlagKeys.AutoReportSimplifiedId);
        _lcuService.AutoHonorEnabled = _settings.AutoHonorEnabled;
        _lcuService.AutoHonorStrategy = _settings.AutoHonorStrategy;
        _lcuService.AutoHonorMaxCount = Math.Clamp(_settings.AutoHonorMaxCount, 0, 4);
        _lcuService.AutoHonorTargetNames = _settings.AutoHonorTargetNames ?? string.Empty;
        _lcuService.AutoReportEnabled = autoReportUnlocked && _settings.AutoReportEnabled;
        _lcuService.AutoReportIncludeAllies = _settings.AutoReportIncludeAllies;
        _lcuService.AutoReportIncludeEnemies = _settings.AutoReportIncludeEnemies;
        _lcuService.AutoReportTargetNames = _settings.AutoReportTargetNames ?? string.Empty;
        _lcuService.AutoReportChampionIds = _settings.AutoReportChampionIds.ToList();
        _lcuService.AutoReportAllEnemies = _settings.AutoReportAllEnemies;
        _lcuService.AutoReportSimplifiedIdEnabled = simplifiedIdUnlocked && _settings.AutoReportSimplifiedIdEnabled;
        _lcuService.AutoReportSimplifiedIdCategory = string.IsNullOrWhiteSpace(_settings.AutoReportSimplifiedIdCategory) ? "RANDOM" : _settings.AutoReportSimplifiedIdCategory;
        _lcuService.AutoReportSimplifiedIdComment = _settings.AutoReportSimplifiedIdComment ?? "中國人";
        _lcuService.AutoReportBlacklist = (_settings.AutoReportBlacklist ?? new List<BlacklistEntry>()).ToList();
        _lcuService.AutoReportSingleMatchOnly = _settings.GetEffectiveAutoReportScope() == AutoReportScopeMode.SingleMatchOnly;
        _lcuService.AutoReportCategory = string.IsNullOrWhiteSpace(_settings.AutoReportCategory) ? "NEGATIVE_ATTITUDE" : _settings.AutoReportCategory;
        _lcuService.AutoReportComment = _settings.AutoReportComment ?? string.Empty;
    }

    private async void OnRestartUxClick(object sender, RoutedEventArgs e)
    {
        RestartUxButton.IsEnabled = false;
        try
        {
            await _lcuService.RestartClientUxAsync();
            await System.Threading.Tasks.Task.Delay(4000);
        }
        finally
        {
            RestartUxButton.IsEnabled = true;
        }
    }

    private void OnChampSelectAutoChatChanged(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        _settings.ChampSelectAutoChatEnabled = ChampSelectAutoChatToggle.IsChecked ?? false;
        SaveAndSyncAutomationSettings();
    }

    private void OnChampSelectAutoChatTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_isInitializing) return;
        _settings.ChampSelectAutoChatMessage = ChampSelectAutoChatMessageBox.Text ?? string.Empty;
        SaveAndSyncAutomationSettings();
    }

    private void OnChampSelectAutoChatDelayLostFocus(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        if (int.TryParse(ChampSelectAutoChatDelayBox.Text?.Trim(), out int ms))
        {
            _settings.ChampSelectAutoChatDelayMs = Math.Clamp(ms, 300, 10000);
        }
        ChampSelectAutoChatDelayBox.Text = _settings.ChampSelectAutoChatDelayMs.ToString();
        SaveAndSyncAutomationSettings();
    }

    private void OnHonorReportConfigChanged(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;

        _settings.AutoHonorEnabled = AutoHonorToggle.IsChecked ?? false;
        string stratTag = (AutoHonorStrategyComboBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "RandomTeammate";
        _settings.AutoHonorStrategy = Enum.TryParse<AutoHonorStrategy>(stratTag, out AutoHonorStrategy parsedStrat)
            ? parsedStrat
            : AutoHonorStrategy.RandomTeammate;
        string maxHonorTag = (AutoHonorMaxCountComboBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "0";
        _settings.AutoHonorMaxCount = int.TryParse(maxHonorTag, out int maxHonorVal)
            ? Math.Clamp(maxHonorVal, 0, 4)
            : 0;
        _settings.AutoHonorTargetNames = AutoHonorTargetBox.Text?.Trim() ?? string.Empty;

        _settings.AutoReportEnabled = AutoReportToggle.IsChecked ?? false;
        _settings.AutoReportIncludeAllies = AutoReportIncludeAlliesCheck.IsChecked ?? false;
        _settings.AutoReportIncludeEnemies = AutoReportIncludeEnemiesCheck.IsChecked ?? true;
        _settings.AutoReportTargetNames = AutoReportTargetBox.Text?.Trim() ?? string.Empty;
        _settings.AutoReportAllEnemies = AutoReportAllEnemiesToggle.IsChecked ?? false;
        _settings.AutoReportSimplifiedIdEnabled = AutoReportSimplifiedIdToggle.IsChecked ?? false;
        _settings.AutoReportSimplifiedIdCategory = (AutoReportSimplifiedIdCategoryComboBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "RANDOM";
        _settings.AutoReportSimplifiedIdComment = AutoReportSimplifiedIdCommentBox.Text?.Trim() ?? string.Empty;
        string scopeTag = (AutoReportScopeComboBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "SingleMatchOnly";
        AutoReportScopeMode parsedScope = Enum.TryParse<AutoReportScopeMode>(scopeTag, out AutoReportScopeMode scopeVal)
            ? scopeVal
            : AutoReportScopeMode.SingleMatchOnly;
        _settings.AutoReportScope = parsedScope;
        _settings.AutoReportSingleMatchOnly = parsedScope == AutoReportScopeMode.SingleMatchOnly;
        _settings.AutoReportCategory = (AutoReportCategoryComboBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "NEGATIVE_ATTITUDE";
        _settings.AutoReportComment = AutoReportCommentBox.Text?.Trim() ?? string.Empty;

        _settingsService.Save(_settings);
        SyncLcuHonorReportSettings();
    }

    private void RefreshAutoReportChampionsUi()
    {
        if (AutoReportChampionsListBox == null) return;
        var items = _settings.AutoReportChampionIds
            .Where(id => id > 0)
            .Distinct()
            .Select((id, i) => new WishlistItemView
            {
                ChampionId = id,
                RankText = $"#{i + 1}",
                ChampionName = _gameDataService.GetChampionName(id),
                Icon = _gameDataService.GetChampionIcon(id)
            })
            .ToList();
        AutoReportChampionsListBox.ItemsSource = items;
        if (AutoReportSelectAllChampsButton != null)
        {
            AutoReportSelectAllChampsButton.IsEnabled = items.Count > 0;
        }
    }

    private async void OnPickAutoReportChampionClick(object sender, RoutedEventArgs e)
    {
        List<int> enemyIds = await _lcuService.FetchCurrentGameEnemyChampionsAsync();
        ChampionPickerDialog picker = new(
            _gameDataService,
            priorityChampionIds: enemyIds,
            multiSelect: true,
            existingChampionIds: _settings.AutoReportChampionIds)
        { Owner = this };

        if (picker.ShowDialog() == true && picker.SelectedChampions.Count > 0)
        {
            bool changed = false;
            foreach (ChampionInfo champ in picker.SelectedChampions)
            {
                if (!_settings.AutoReportChampionIds.Contains(champ.Id))
                {
                    _settings.AutoReportChampionIds.Add(champ.Id);
                    changed = true;
                }
            }

            if (changed)
            {
                _settingsService.Save(_settings);
                SyncLcuHonorReportSettings();
                RefreshAutoReportChampionsUi();
            }
        }
    }

    private void OnAutoReportChampionsKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if ((Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control && e.Key == Key.A)
        {
            if (AutoReportChampionsListBox.Items.Count > 0)
            {
                AutoReportChampionsListBox.SelectAll();
            }
            e.Handled = true;
        }
    }

    private void OnSelectAllAutoReportChampionsClick(object sender, RoutedEventArgs e)
    {
        if (AutoReportChampionsListBox.Items.Count == 0) return;
        AutoReportChampionsListBox.SelectAll();
        AutoReportChampionsListBox.Focus();
    }

    private void OnRemoveAutoReportChampionClick(object sender, RoutedEventArgs e)
    {
        var selectedIds = AutoReportChampionsListBox.SelectedItems
            .OfType<WishlistItemView>()
            .Select(x => x.ChampionId)
            .ToHashSet();
        if (selectedIds.Count == 0) return;

        _settings.AutoReportChampionIds.RemoveAll(id => selectedIds.Contains(id));
        _settingsService.Save(_settings);
        SyncLcuHonorReportSettings();
        RefreshAutoReportChampionsUi();
    }

    private void OnAutoReportSingleMatchConsumed()
    {
        _settings.AutoReportChampionIds.Clear();
        _settings.AutoReportAllEnemies = false;
        _isInitializing = true;
        AutoReportAllEnemiesToggle.IsChecked = false;
        _isInitializing = false;
        _settingsService.Save(_settings);
        SyncLcuHonorReportSettings();
        RefreshAutoReportChampionsUi();
    }

    private sealed class MatchPlayerItemView
    {
        public LcuService.MatchPlayerCandidate Candidate { get; init; } = null!;
        public string TeamBadge { get; init; } = string.Empty;
        public string ChampionName { get; init; } = string.Empty;
        public string DisplayLabel { get; init; } = string.Empty;
    }

    private sealed class BlacklistEntryItemView
    {
        public BlacklistEntry Entry { get; init; } = new();
        public string NameLabel { get; init; } = string.Empty;
        public string ReasonLabel { get; init; } = string.Empty;
        public string NoteLabel { get; init; } = string.Empty;
    }

    private string GetLocalizedReportReasonLabel(string? tag)
    {
        return (tag ?? "RANDOM").ToUpperInvariant() switch
        {
            "RANDOM" => LocalizationService.Get("Str_ReportCatRandom"),
            "NEGATIVE_ATTITUDE" => LocalizationService.Get("Str_ReportCatNegative"),
            "VERBAL_ABUSE" => LocalizationService.Get("Str_ReportCatVerbal"),
            "LEAVING_AFK" => LocalizationService.Get("Str_ReportCatAfk"),
            "INTENTIONAL_FEEDING" => LocalizationService.Get("Str_ReportCatFeeding"),
            "HATE_SPEECH" => LocalizationService.Get("Str_ReportCatHate"),
            _ => tag ?? "RANDOM"
        };
    }

    private void RefreshBlacklistUi()
    {
        if (BlacklistEntriesListBox == null) return;
        _settings.AutoReportBlacklist ??= new();
        var items = _settings.AutoReportBlacklist
            .Select(e => new BlacklistEntryItemView
            {
                Entry = e,
                NameLabel = !string.IsNullOrWhiteSpace(e.RiotId) ? e.RiotId : e.DisplayName,
                ReasonLabel = GetLocalizedReportReasonLabel(e.Reason),
                NoteLabel = string.IsNullOrWhiteSpace(e.Note) ? "-" : e.Note
            })
            .ToList();
        BlacklistEntriesListBox.ItemsSource = items;
        if (BlacklistCountText != null)
        {
            BlacklistCountText.Text = LocalizationService.Format("Str_BlacklistListCount", items.Count);
        }
    }

    private async void OnRefreshBlacklistPlayersClick(object sender, RoutedEventArgs e)
    {
        List<LcuService.MatchPlayerCandidate> players = await _lcuService.FetchMatchPlayersForBlacklistAsync();
        string allyBadge = LocalizationService.Get("Str_BlacklistTeamAlly");
        string enemyBadge = LocalizationService.Get("Str_BlacklistTeamEnemy");
        string selfTag = LocalizationService.Get("Str_BlacklistSelfTag");

        BlacklistMatchPlayersListBox.ItemsSource = players
            .Select(p => new MatchPlayerItemView
            {
                Candidate = p,
                TeamBadge = p.IsAlly ? allyBadge : enemyBadge,
                ChampionName = p.ChampionName,
                DisplayLabel = p.IsLocal ? $"{p.DisplayName} ({selfTag})" : p.DisplayName
            })
            .ToList();
    }

    private void OnBlacklistMatchPlayerSelected(object sender, SelectionChangedEventArgs e)
    {
        if (BlacklistMatchPlayersListBox.SelectedItem is not MatchPlayerItemView view) return;
        if (view.Candidate.IsLocal) return;

        BlacklistRiotIdBox.Text = !string.IsNullOrWhiteSpace(view.Candidate.RiotId)
            ? view.Candidate.RiotId
            : view.Candidate.DisplayName;
        _pendingBlacklistPuuid = view.Candidate.Puuid ?? string.Empty;
        _pendingBlacklistDisplayName = view.Candidate.DisplayName ?? string.Empty;

        BlacklistEntry? existing = FindExistingBlacklistEntry(_pendingBlacklistPuuid, BlacklistRiotIdBox.Text);
        if (existing != null)
        {
            SelectComboBoxByTag(BlacklistReasonComboBox, string.IsNullOrWhiteSpace(existing.Reason) ? "RANDOM" : existing.Reason);
            BlacklistNoteBox.Text = existing.Note ?? string.Empty;
        }
    }

    private void OnBlacklistEntrySelected(object sender, SelectionChangedEventArgs e)
    {
        if (BlacklistEntriesListBox.SelectedItem is not BlacklistEntryItemView view) return;
        BlacklistRiotIdBox.Text = !string.IsNullOrWhiteSpace(view.Entry.RiotId) ? view.Entry.RiotId : view.Entry.DisplayName;
        _pendingBlacklistPuuid = view.Entry.Puuid ?? string.Empty;
        _pendingBlacklistDisplayName = view.Entry.DisplayName ?? string.Empty;
        SelectComboBoxByTag(BlacklistReasonComboBox, string.IsNullOrWhiteSpace(view.Entry.Reason) ? "RANDOM" : view.Entry.Reason);
        BlacklistNoteBox.Text = view.Entry.Note ?? string.Empty;
    }

    private BlacklistEntry? FindExistingBlacklistEntry(string puuid, string riotId)
    {
        _settings.AutoReportBlacklist ??= new();
        if (!string.IsNullOrWhiteSpace(puuid))
        {
            BlacklistEntry? byPuuid = _settings.AutoReportBlacklist.FirstOrDefault(x =>
                !string.IsNullOrWhiteSpace(x.Puuid) &&
                x.Puuid.Trim().Equals(puuid.Trim(), StringComparison.OrdinalIgnoreCase));
            if (byPuuid != null) return byPuuid;
        }

        string norm = LcuService.NormalizeRiotIdKey(riotId);
        if (string.IsNullOrEmpty(norm)) return null;
        return _settings.AutoReportBlacklist.FirstOrDefault(x =>
            LcuService.NormalizeRiotIdKey(x.RiotId) == norm ||
            LcuService.NormalizeRiotIdKey(x.DisplayName) == norm);
    }

    private void OnAddOrUpdateBlacklistClick(object sender, RoutedEventArgs e)
    {
        string riotId = (BlacklistRiotIdBox.Text ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(riotId)) return;

        string reason = (BlacklistReasonComboBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "RANDOM";
        string note = (BlacklistNoteBox.Text ?? string.Empty).Trim();

        _settings.AutoReportBlacklist ??= new();
        BlacklistEntry? existing = FindExistingBlacklistEntry(_pendingBlacklistPuuid, riotId);
        if (existing != null)
        {
            existing.RiotId = riotId;
            if (!string.IsNullOrWhiteSpace(_pendingBlacklistPuuid))
                existing.Puuid = _pendingBlacklistPuuid;
            if (!string.IsNullOrWhiteSpace(_pendingBlacklistDisplayName))
                existing.DisplayName = _pendingBlacklistDisplayName;
            existing.Reason = reason;
            existing.Note = note;
            AppendLog(new LogEntry(LogCategory.Info, LocalizationService.Format("Log_BlacklistUpdated", riotId)));
        }
        else
        {
            _settings.AutoReportBlacklist.Add(new BlacklistEntry
            {
                RiotId = riotId,
                Puuid = _pendingBlacklistPuuid,
                DisplayName = string.IsNullOrWhiteSpace(_pendingBlacklistDisplayName) ? riotId : _pendingBlacklistDisplayName,
                Reason = reason,
                Note = note,
                AddedAt = DateTime.UtcNow
            });
            AppendLog(new LogEntry(LogCategory.Info, LocalizationService.Format("Log_BlacklistAdded", riotId)));
        }

        _pendingBlacklistPuuid = string.Empty;
        _pendingBlacklistDisplayName = string.Empty;
        _settingsService.Save(_settings);
        SyncLcuHonorReportSettings();
        RefreshBlacklistUi();
    }

    private void OnRemoveBlacklistEntryClick(object sender, RoutedEventArgs e)
    {
        if (BlacklistEntriesListBox.SelectedItem is not BlacklistEntryItemView view) return;
        _settings.AutoReportBlacklist.Remove(view.Entry);
        _settingsService.Save(_settings);
        SyncLcuHonorReportSettings();
        RefreshBlacklistUi();
    }

    private void SyncLcuAutoTransferSettings()
    {
        if (_lcuService == null) return;
        bool unlocked = FeatureFlags.IsEnabled(FeatureFlagKeys.AutoTransferLobbyOwner);
        _lcuService.AutoTransferOwnerEnabled = unlocked && _settings.AutoTransferOwnerEnabled;
        _lcuService.AutoTransferOwnerTargetName = _settings.AutoTransferOwnerTargetName ?? string.Empty;
        _lcuService.AutoTransferOwnerFallbackFirst = _settings.AutoTransferOwnerFallbackFirst;
        _lcuService.AutoTransferOwnerFallbackStrategy = _settings.AutoTransferOwnerFallbackStrategy;
        _lcuService.AutoTransferOwnerOnlyAfterGame = _settings.AutoTransferOwnerOnlyAfterGame;
        _lcuService.AutoTransferOwnerDelaySeconds = Math.Clamp(_settings.AutoTransferOwnerDelaySeconds, 0, 15);
        if (_lcuService.AutoTransferOwnerEnabled)
        {
            _lcuService.ResetAutoTransferStateForLobby();
        }
    }

    private void OnAutoTransferConfigChanged(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;

        _settings.AutoTransferOwnerEnabled = AutoTransferOwnerToggle.IsChecked ?? false;
        _settings.AutoTransferOwnerTargetName = AutoTransferTargetBox.Text?.Trim() ?? string.Empty;
        _settings.AutoTransferOwnerFallbackFirst = AutoTransferFallbackCheck.IsChecked ?? true;
        string fbTag = (AutoTransferFallbackStrategyComboBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "FirstOtherMember";
        _settings.AutoTransferOwnerFallbackStrategy = Enum.TryParse<AutoTransferFallbackStrategy>(fbTag, out AutoTransferFallbackStrategy parsedFb)
            ? parsedFb
            : AutoTransferFallbackStrategy.FirstOtherMember;
        _settings.AutoTransferOwnerOnlyAfterGame = AutoTransferAfterGameCheck.IsChecked ?? false;

        _settingsService.Save(_settings);
        SyncLcuAutoTransferSettings();
    }

    private void OnAutoTransferDelayChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (AutoTransferDelayBox == null) return;
        int sec = Math.Clamp((int)Math.Round(e.NewValue), 0, 15);
        AutoTransferDelayBox.Text = sec.ToString();

        if (_isInitializing) return;
        _settings.AutoTransferOwnerDelaySeconds = sec;
        _settingsService.Save(_settings);
        SyncLcuAutoTransferSettings();
    }

    private void RefreshChannelMatrixUi()
    {
        if (ChannelMatrixItems == null) return;
        AppChannel currentChannel = AppChannelService.CurrentChannel;
        if (currentChannel == AppChannel.Stable)
        {
            ChannelMatrixItems.ItemsSource = null;
            return;
        }

        bool isDev = currentChannel == AppChannel.Dev;
        ChannelMatrixDevBadge.Visibility = isDev ? Visibility.Visible : Visibility.Collapsed;
        ChannelMatrixDescText.Text = LocalizationService.Get(isDev ? "Str_ChannelMatrixDesc" : "Str_ChannelMatrixDescBeta");
        MatrixDevHeaderCol.Width = isDev ? new GridLength(96) : new GridLength(0);
        MatrixDevHeaderCell.Visibility = isDev ? Visibility.Visible : Visibility.Collapsed;

        Brush enabledBrush = TryFindResource("AccentTeal") as Brush
            ?? new SolidColorBrush(Color.FromRgb(45, 212, 191));
        Brush disabledBrush = TryFindResource("TextSecondary") as Brush
            ?? new SolidColorBrush(Color.FromRgb(148, 163, 184));

        var rows = new List<ChannelMatrixRowView>();
        foreach (FeatureMatrixEntry entry in FeatureFlags.GetVisibleFeatureMatrix(currentChannel))
        {
            bool onStable = AppChannel.Stable >= entry.MinimumChannel;
            bool onBeta = AppChannel.Beta >= entry.MinimumChannel;
            bool onDev = AppChannel.Dev >= entry.MinimumChannel;

            string cond = !string.IsNullOrEmpty(entry.ConditionResourceKey)
                ? LocalizationService.Get(entry.ConditionResourceKey)
                : string.Empty;

            rows.Add(new ChannelMatrixRowView
            {
                FeatureName = LocalizationService.Get(entry.NameResourceKey),
                ConditionText = cond,
                ConditionVisibility = string.IsNullOrEmpty(cond) ? Visibility.Collapsed : Visibility.Visible,
                StableMark = onStable ? "✓" : "—",
                BetaMark = onBeta ? "✓" : "—",
                DevMark = onDev ? "✓" : "—",
                StableBrush = onStable ? enabledBrush : disabledBrush,
                BetaBrush = onBeta ? enabledBrush : disabledBrush,
                DevBrush = onDev ? enabledBrush : disabledBrush,
                DevColumnWidth = isDev ? new GridLength(96) : new GridLength(0),
                DevColumnVisibility = isDev ? Visibility.Visible : Visibility.Collapsed
            });
        }

        ChannelMatrixItems.ItemsSource = rows;
    }

    private void ApplyFriendHotkeyServices()
    {
        if (_quickChatService == null) return;

        bool isChineseUi = LocalizationService.IsCurrentLanguageChinese;
        bool zhuyinAllowed = FeatureFlags.IsEnabled(FeatureFlagKeys.ZhuyinTradSimpToggle) && isChineseUi;
        bool autoSimpAllowed = FeatureFlags.IsEnabled(FeatureFlagKeys.QuickChatAutoSimplified) && isChineseUi;

        _quickChatService.ChineseConvertMode = autoSimpAllowed
            ? _settings.GetEffectiveQuickChatConvertMode()
            : QuickChatChineseConvertMode.Off;

        _quickChatService.ApplyRandomQuotePoolConfiguration(
            _settings.QuickChatEnabled,
            FeatureFlags.IsEnabled(FeatureFlagKeys.RandomQuotePool),
            _settings.QuickChatRandomPoolEnabled,
            _settings.QuickChatRandomPoolKey,
            _settings.QuickChatRandomPoolChannel,
            _settings.QuickChatRandomAvoidRepeat,
            _settings.QuickChatRandomQuotes);

        _quickChatService.ApplyMultiSearchHotkey(
            FeatureFlags.IsEnabled(FeatureFlagKeys.LobbyMultiSearch),
            _settings.MultiSearchHotkey,
            () => _ = ExecuteLobbyMultiSearchAsync());

        _zhuyinService?.ApplyConfiguration(
            zhuyinAllowed,
            _settings.ZhuyinToggleEnabled,
            _settings.ZhuyinToggleHotkey,
            _settings.ZhuyinToggleOnlyInLol);

        _bathroomBreakService?.ApplyConfiguration(
            _settings.BathroomBreakEnabled,
            _settings.BathroomBreakReconnectSeconds,
            _settings.BathroomBreakHotkey);
    }

    private void ToggleBathroomBreakByHotkey()
    {
        bool next = !_settings.BathroomBreakEnabled;
        BathroomBreakToggle.IsChecked = next;
        string stateLabel = LocalizationService.Get(next ? "Str_On" : "Str_Off");
        AppendLog(new LogEntry(LogCategory.Info, LocalizationService.Format("Log_BathroomBreakToggled", stateLabel)));
    }

    private void OnBathroomBreakConfigChanged(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        CommitBathroomBreakSettings();
    }

    private void OnBathroomBreakHotkeyChanged()
    {
        if (_isInitializing) return;
        CommitBathroomBreakSettings();
    }

    private void OnBathroomBreakSecondsLostFocus(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        CommitBathroomBreakSettings();
    }

    private void OnBathroomBreakSecondsKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == System.Windows.Input.Key.Enter)
        {
            CommitBathroomBreakSettings();
            Keyboard.ClearFocus();
        }
    }

    private void OnSaveBathroomBreakClick(object sender, RoutedEventArgs e)
    {
        CommitBathroomBreakSettings();
    }

    private void OnRunBathroomBreakNowClick(object sender, RoutedEventArgs e)
    {
        int seconds = _settings.BathroomBreakReconnectSeconds;
        if (int.TryParse(BathroomBreakSecondsBox.Text?.Trim(), out int parsed))
        {
            seconds = Math.Clamp(
                parsed,
                BathroomBreakService.MinReconnectSeconds,
                BathroomBreakService.MaxReconnectSeconds);
        }
        _bathroomBreakService.TriggerManual(_lcuService.CurrentPhase, seconds);
    }

    private void UpdateBathroomBreakCountdownUi(int? remainingSeconds)
    {
        if (BathroomBreakRunNowButton == null) return;
        if (remainingSeconds.HasValue && remainingSeconds.Value > 0)
        {
            BathroomBreakRunNowButton.IsEnabled = false;
            BathroomBreakRunNowButton.Content = LocalizationService.Format("Str_BathroomBreakCountingDown", remainingSeconds.Value);
        }
        else
        {
            BathroomBreakRunNowButton.IsEnabled = true;
            BathroomBreakRunNowButton.Content = LocalizationService.Get("Str_BathroomBreakRunNow");
        }
    }

    private void CommitBathroomBreakSettings()
    {
        _settings.BathroomBreakEnabled = BathroomBreakToggle.IsChecked ?? false;
        if (int.TryParse(BathroomBreakSecondsBox.Text?.Trim(), out int sec))
        {
            _settings.BathroomBreakReconnectSeconds = Math.Clamp(
                sec,
                BathroomBreakService.MinReconnectSeconds,
                BathroomBreakService.MaxReconnectSeconds);
        }
        BathroomBreakSecondsBox.Text = _settings.BathroomBreakReconnectSeconds.ToString();
        _settings.BathroomBreakHotkey = string.IsNullOrWhiteSpace(BathroomBreakHotkeyRecorder.HotkeyText)
            ? "None"
            : BathroomBreakHotkeyRecorder.HotkeyText;

        _settingsService.Save(_settings);
        _bathroomBreakService?.ApplyConfiguration(
            _settings.BathroomBreakEnabled,
            _settings.BathroomBreakReconnectSeconds,
            _settings.BathroomBreakHotkey);
        RefreshSidebarSummary();
    }

    private void RefreshZhuyinStateUi()
    {
        if (ZhuyinCurrentStateText == null) return;
        if (ZhuyinTraditionalSimplifiedService.TryGetCurrentState(out bool isSimp))
        {
            UpdateZhuyinStateUi(isSimp);
        }
        else
        {
            ZhuyinCurrentStateText.Text = LocalizationService.Get("Str_ZhuyinModeUnknown");
        }
    }

    private void UpdateZhuyinStateUi(bool isSimplified)
    {
        if (ZhuyinCurrentStateText == null) return;
        ZhuyinCurrentStateText.Text = LocalizationService.Get(
            isSimplified ? "Str_ZhuyinModeSimplified" : "Str_ZhuyinModeTraditional");
    }

    private void OnQuickChatConvertModeChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing) return;
        string tag = (QuickChatConvertModeComboBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "Off";
        QuickChatChineseConvertMode mode = Enum.TryParse<QuickChatChineseConvertMode>(tag, out var parsed)
            ? parsed
            : QuickChatChineseConvertMode.Off;

        _settings.QuickChatConvertMode = mode;
        _settings.QuickChatAutoConvertSimplified = mode == QuickChatChineseConvertMode.ToSimplified;
        _settingsService.Save(_settings);
        ApplyFriendHotkeyServices();
    }

    private void OnZhuyinConfigChanged(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;

        _settings.ZhuyinToggleEnabled = ZhuyinToggleSwitch.IsChecked ?? false;
        _settings.ZhuyinToggleHotkey = ZhuyinTraditionalSimplifiedService.NormalizeHotkey(ZhuyinHotkeyRecorder.HotkeyText);
        _settings.ZhuyinToggleOnlyInLol = ZhuyinOnlyInLolToggle.IsChecked ?? true;

        _settingsService.Save(_settings);
        ApplyFriendHotkeyServices();
    }

    private void OnZhuyinHotkeyChanged()
    {
        if (_isInitializing) return;

        _settings.ZhuyinToggleHotkey = ZhuyinTraditionalSimplifiedService.NormalizeHotkey(ZhuyinHotkeyRecorder.HotkeyText);
        _settingsService.Save(_settings);
        ApplyFriendHotkeyServices();
    }

    private void OnZhuyinToggleNowClick(object sender, RoutedEventArgs e)
    {
        _zhuyinService.ToggleNow(bypassForegroundCheck: true);
    }

    private void RefreshRandomQuotesUi()
    {
        if (RandomQuotesListBox == null) return;
        RandomQuotesListBox.ItemsSource = _settings.QuickChatRandomQuotes.ToList();
    }

    private void OnRandomPoolConfigChanged(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;

        _settings.QuickChatRandomPoolEnabled = RandomPoolToggle.IsChecked ?? false;
        _settings.QuickChatRandomPoolKey = RandomPoolHotkeyRecorder.HotkeyText;
        string chTag = (RandomPoolChannelComboBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "Team";
        _settings.QuickChatRandomPoolChannel = string.Equals(chTag, "All", StringComparison.OrdinalIgnoreCase)
            ? QuickChatChannel.All
            : QuickChatChannel.Team;
        _settings.QuickChatRandomAvoidRepeat = RandomPoolAvoidRepeatCheck.IsChecked ?? true;

        _settingsService.Save(_settings);
        ApplyFriendHotkeyServices();
    }

    private void OnAddRandomQuoteClick(object sender, RoutedEventArgs e)
    {
        string text = (RandomQuoteInputBox.Text ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(text)) return;

        if (!_settings.QuickChatRandomQuotes.Any(q => string.Equals(q, text, StringComparison.OrdinalIgnoreCase)))
        {
            _settings.QuickChatRandomQuotes.Add(text);
            _settingsService.Save(_settings);
            RefreshRandomQuotesUi();
            ApplyFriendHotkeyServices();
        }
        RandomQuoteInputBox.Text = string.Empty;
    }

    private void OnDeleteRandomQuoteClick(object sender, RoutedEventArgs e)
    {
        if (RandomQuotesListBox.SelectedItem is not string selected) return;
        _settings.QuickChatRandomQuotes.Remove(selected);
        _settingsService.Save(_settings);
        RefreshRandomQuotesUi();
        ApplyFriendHotkeyServices();
    }

    private void OnMultiSearchConfigChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing) return;

        _settings.MultiSearchProvider = (MultiSearchProviderComboBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "OPGG";
        _settings.MultiSearchRegion = (MultiSearchRegionComboBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "auto";
        _settings.MultiSearchHotkey = MultiSearchHotkeyComboBox.SelectedItem as string ?? "None";

        _settingsService.Save(_settings);
        ApplyFriendHotkeyServices();
    }

    private void OnMultiSearchNowClick(object sender, RoutedEventArgs e)
    {
        _ = ExecuteLobbyMultiSearchAsync();
    }

    private async Task ExecuteLobbyMultiSearchAsync()
    {
        if (!FeatureFlags.IsEnabled(FeatureFlagKeys.LobbyMultiSearch))
            return;

        (bool ok, string? lcuRegion, List<string> summoners, string? errKey) =
            await _lcuService.FetchLobbyTeammatesAsync();

        if (!ok || summoners.Count == 0)
        {
            AppendLog(new LogEntry(LogCategory.Warn, LocalizationService.Get(errKey ?? "Log_MultiSearchNoPlayers")));
            return;
        }

        string region = string.Equals(_settings.MultiSearchRegion, "auto", StringComparison.OrdinalIgnoreCase)
            ? (lcuRegion ?? "TW2")
            : _settings.MultiSearchRegion;

        string url = MultiSearchService.BuildUrl(_settings.MultiSearchProvider, region, summoners);
        UpdateCheckService.OpenUrlInBrowser(url);
        AppendLog(new LogEntry(
            LogCategory.Lcu,
            LocalizationService.Format("Log_MultiSearchOpened", _settings.MultiSearchProvider, summoners.Count)));
    }

    private void OnVersionLabelMouseDown(object sender, MouseButtonEventArgs e)
    {
        DateTime now = DateTime.UtcNow;
        if ((now - _lastVersionClickUtc).TotalSeconds > 2.5)
        {
            _versionClickCount = 0;
        }

        _lastVersionClickUtc = now;
        _versionClickCount++;

        if (_versionClickCount >= 5)
        {
            _versionClickCount = 0;
            var dialog = new ChannelUnlockDialog { Owner = this };
            if (dialog.ShowDialog() == true)
            {
                _settings.UpdateChannel = AppChannelService.ChannelName;
                AppChannel highest = AppChannelService.GetHighestTier(
                    AppChannelService.ParseChannelOrStable(_settings.UnlockedChannelTier),
                    AppChannelService.CurrentChannel);
                _settings.UnlockedChannelTier = AppChannelService.ChannelToString(highest);
                _settings.UnlockedChannelToken = AppChannelService.CreateProtectedChannelToken(highest, AppChannelService.CurrentChannel);
                _settingsService.Save(_settings);

                RefreshChannelUi();
                AppendLog(new LogEntry(
                    LogCategory.Info,
                    LocalizationService.Format("Log_ChannelSwitchedPreRelease", AppChannelService.ChannelName)));
                _ = CheckForUpdatesOnStartupAsync(delayMs: 300);
            }
        }
    }

    private void OnChannelSwitchComboChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing || ChannelSwitchComboBox?.SelectedItem is not ComboBoxItem item) return;

        AppChannel highestUnlocked = AppChannelService.GetHighestTier(
            AppChannelService.ParseChannelOrStable(_settings.UnlockedChannelTier),
            AppChannelService.CurrentChannel);

        AppChannel requested = AppChannelService.ParseChannelOrStable(item.Tag?.ToString());
        if (requested > highestUnlocked)
        {
            requested = highestUnlocked;
        }

        if (requested == AppChannelService.CurrentChannel)
            return;

        AppChannelService.SetChannel(requested);
        _settings.UpdateChannel = AppChannelService.ChannelToString(requested);
        _settings.UnlockedChannelToken = AppChannelService.CreateProtectedChannelToken(highestUnlocked, requested);

        if (requested == AppChannel.Stable)
        {
            _settings.CachedRemoteEnabledFeatures.Clear();
            FeatureFlags.ApplyRemoteEnabledFeatures(null);
        }

        _settingsService.Save(_settings);

        _pendingUpdate = null;
        UpdateBanner.Visibility = Visibility.Collapsed;

        RefreshChannelUi();
        if (requested == AppChannel.Stable)
        {
            AppendLog(new LogEntry(LogCategory.Info, LocalizationService.Get("Log_ChannelSwitchedStable")));
        }
        else
        {
            AppendLog(new LogEntry(
                LogCategory.Info,
                LocalizationService.Format("Log_ChannelSwitchedPreRelease", AppChannelService.ChannelName)));
            _ = CheckForUpdatesOnStartupAsync(delayMs: 300);
        }
    }

    private void OnFriendAutoUpdateChanged(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        _settings.AutoUpdateOnStartupForPreRelease = FriendAutoUpdateToggle.IsChecked ?? false;
        _settingsService.Save(_settings);
    }

    private void SyncRemoteFeatureFlags(UpdateCheckResult result)
    {
        FeatureFlags.ApplyRemoteEnabledFeatures(result.EnabledFeatures);

        var nextList = result.EnabledFeatures?.ToList() ?? new List<string>();
        bool listChanged = _settings.CachedRemoteEnabledFeatures.Count != nextList.Count ||
                           !_settings.CachedRemoteEnabledFeatures.SequenceEqual(nextList, StringComparer.OrdinalIgnoreCase);

        if (listChanged)
        {
            _settings.CachedRemoteEnabledFeatures = nextList;
            _settingsService.Save(_settings);
        }
    }

    private async Task HideUpdateStatusAfterDelayAsync()
    {
        await Task.Delay(4000);
        UpdateStatusText.Visibility = Visibility.Collapsed;
    }

    private void RefreshUpdateBannerText()
    {
        if (_pendingUpdate == null) return;
        UpdateBannerText.Text = LocalizationService.Format(
            "Str_UpdateAvailable",
            _pendingUpdate.LatestVersion,
            _pendingUpdate.CurrentVersion);
    }

    private void OnAutoUpdateClick(object sender, RoutedEventArgs e)
    {
        if (_pendingUpdate == null) return;

        UpdatePromptDialog dialog = new(_updateCheckService, _pendingUpdate, AppendLog) { Owner = this };
        dialog.ShowDialog();
        if (dialog.ShouldExitApp)
        {
            _settings.LastAppliedUpdateVersion = (_pendingUpdate.LatestVersion ?? string.Empty).Trim().TrimStart('v', 'V');
            _settingsService.Save(_settings);
            ExitApplication();
        }
    }

    private void OnUpdateReleaseNotesClick(object sender, RoutedEventArgs e)
    {
        if (_pendingUpdate == null) return;
        UpdateCheckService.OpenUrlInBrowser(_pendingUpdate.ReleaseUrl);
    }

    private void OnUpdateSkipClick(object sender, RoutedEventArgs e)
    {
        if (_pendingUpdate != null)
        {
            _settings.SkippedUpdateVersion = _pendingUpdate.LatestVersion;
            _settingsService.Save(_settings);
        }
        UpdateBanner.Visibility = Visibility.Collapsed;
    }

    private void OnUpdateLaterClick(object sender, RoutedEventArgs e)
    {
        UpdateBanner.Visibility = Visibility.Collapsed;
    }

    private void OnStartWithWindowsChanged(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;

        bool enabled = StartWithWindowsToggle.IsChecked ?? false;
        if (AutoLaunchService.ApplyStartWithWindows(enabled, _isAdminMode, out string? error))
        {
            _settings.StartWithWindowsEnabled = enabled;
            _settingsService.Save(_settings);
            AppendLog(new LogEntry(
                LogCategory.Info,
                LocalizationService.Format("Log_StartWithWindowsUpdated", LocalizationService.Get(enabled ? "Str_On" : "Str_Off"))));
        }
        else
        {
            _isInitializing = true;
            StartWithWindowsToggle.IsChecked = !enabled;
            _isInitializing = false;
            AppendLog(new LogEntry(
                LogCategory.Warn,
                LocalizationService.Format("Log_StartWithWindowsFailed", error ?? "Unknown error")));
        }
    }

    private void OnAutoLaunchChanged(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;

        bool enabled = AutoLaunchLolToggle.IsChecked ?? false;
        if (AutoLaunchService.ApplyAutoLaunchWithLol(enabled, _isAdminMode, out string? error))
        {
            _settings.AutoLaunchWithLolEnabled = enabled;
            _settingsService.Save(_settings);
            AppendLog(new LogEntry(
                LogCategory.Info,
                LocalizationService.Format("Log_AutoLaunchUpdated", LocalizationService.Get(enabled ? "Str_On" : "Str_Off"))));
        }
        else
        {
            _isInitializing = true;
            AutoLaunchLolToggle.IsChecked = !enabled;
            _isInitializing = false;
            AppendLog(new LogEntry(
                LogCategory.Warn,
                LocalizationService.Format("Log_AutoLaunchFailed", error ?? "Unknown error")));
        }
    }

    private void OnOpenFeedbackClick(object sender, RoutedEventArgs e)
    {
        string diagnostics = DiagnosticsService.BuildDiagnosticsReport(
            _settings,
            _isAdminMode,
            _lolDetected,
            _lcuConnected,
            _lcuPhase,
            _logs);
        FeedbackDialog dialog = new(diagnostics, _isAdminMode) { Owner = this };
        dialog.ShowDialog();
    }

    private void RefreshProfilesUi()
    {
        _isSyncingProfileCombo = true;
        try
        {
            HeaderProfileComboBox.Items.Clear();
            SystemProfileComboBox.Items.Clear();

            int selectedIdx = 0;
            for (int i = 0; i < _settings.Profiles.Count; i++)
            {
                NamedProfile p = _settings.Profiles[i];
                HeaderProfileComboBox.Items.Add(new ComboBoxItem { Content = p.Name, Tag = p.Id });
                SystemProfileComboBox.Items.Add(new ComboBoxItem { Content = p.Name, Tag = p.Id });
                if (string.Equals(p.Id, _settings.ActiveProfileId, StringComparison.Ordinal))
                {
                    selectedIdx = i;
                }
            }

            if (_settings.Profiles.Count > 0)
            {
                HeaderProfileComboBox.SelectedIndex = selectedIdx;
                SystemProfileComboBox.SelectedIndex = selectedIdx;
            }

            DeleteProfileButton.IsEnabled = _settings.Profiles.Count > 1;
        }
        finally
        {
            _isSyncingProfileCombo = false;
        }
    }

    private void OnHeaderProfileSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing || _isSyncingProfileCombo) return;
        if (HeaderProfileComboBox.SelectedItem is ComboBoxItem item && item.Tag is string profileId)
        {
            SwitchToProfile(profileId);
        }
    }

    private void OnSystemProfileSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing || _isSyncingProfileCombo) return;
        if (SystemProfileComboBox.SelectedItem is ComboBoxItem item && item.Tag is string profileId)
        {
            SwitchToProfile(profileId);
        }
    }

    private void SwitchToProfile(string profileId)
    {
        if (!SettingsService.SwitchActiveProfile(_settings, profileId))
            return;

        _settingsService.Save(_settings);
        ApplyCurrentSettingsToUiAndServices(applyThemeAndLanguage: true);
        RefreshProfilesUi();

        string activeName = _settings.Profiles
            .FirstOrDefault(p => string.Equals(p.Id, _settings.ActiveProfileId, StringComparison.Ordinal))?.Name ?? profileId;
        AppendLog(new LogEntry(LogCategory.Info, LocalizationService.Format("Str_ProfileSwitchedLog", activeName)));
    }

    private string? PromptForProfileName(string title, string promptText, string initialValue)
    {
        var promptWin = new Window
        {
            Title = title,
            Width = 420,
            Height = 190,
            ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ShowInTaskbar = false,
            Owner = this,
            Background = (Brush)FindResource("BgWindow"),
            Foreground = (Brush)FindResource("TextPrimary"),
            FontFamily = FontFamily
        };
        promptWin.SourceInitialized += (_, _) => ThemeService.ApplyWindowChrome(promptWin);

        var root = new Grid { Margin = new Thickness(18) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var label = new TextBlock
        {
            Text = promptText,
            FontSize = 12.5,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 10)
        };
        Grid.SetRow(label, 0);
        root.Children.Add(label);

        var textBox = new TextBox
        {
            Text = initialValue,
            Height = 32,
            Style = (Style)FindResource("DarkTextBoxStyle")
        };
        Grid.SetRow(textBox, 1);
        root.Children.Add(textBox);

        var btnPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 14, 0, 0)
        };
        var cancelBtn = new Button
        {
            Content = LocalizationService.Get("Str_Cancel"),
            Style = (Style)FindResource("SecondaryButtonStyle"),
            MinWidth = 84,
            Margin = new Thickness(0, 0, 8, 0),
            IsCancel = true
        };
        cancelBtn.Click += (_, _) => { promptWin.DialogResult = false; promptWin.Close(); };

        var okBtn = new Button
        {
            Content = LocalizationService.Get("Str_Confirm"),
            Style = (Style)FindResource("PrimaryButtonStyle"),
            MinWidth = 96,
            IsDefault = true
        };
        okBtn.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(textBox.Text)) return;
            promptWin.DialogResult = true;
            promptWin.Close();
        };

        btnPanel.Children.Add(cancelBtn);
        btnPanel.Children.Add(okBtn);
        Grid.SetRow(btnPanel, 3);
        root.Children.Add(btnPanel);

        promptWin.Content = root;
        promptWin.Loaded += (_, _) =>
        {
            textBox.Focus();
            textBox.SelectAll();
        };

        return promptWin.ShowDialog() == true ? textBox.Text.Trim() : null;
    }

    private void OnNewProfileClick(object sender, RoutedEventArgs e)
    {
        string? name = PromptForProfileName(
            LocalizationService.Get("Str_ProfileNewPromptTitle"),
            LocalizationService.Get("Str_ProfileNewPromptDesc"),
            SettingsService.MakeUniqueProfileName(_settings, LocalizationService.Get("Str_DefaultProfileName")));
        if (string.IsNullOrWhiteSpace(name)) return;

        NamedProfile created = SettingsService.CreateProfile(_settings, name, copyCurrentSettings: false);
        _settingsService.Save(_settings);
        ApplyCurrentSettingsToUiAndServices(applyThemeAndLanguage: true);
        RefreshProfilesUi();
        AppendLog(new LogEntry(LogCategory.Info, LocalizationService.Format("Str_ProfileSwitchedLog", created.Name)));
    }

    private void OnDuplicateProfileClick(object sender, RoutedEventArgs e)
    {
        NamedProfile? active = _settings.Profiles
            .FirstOrDefault(p => string.Equals(p.Id, _settings.ActiveProfileId, StringComparison.Ordinal));
        string seed = active != null ? $"{active.Name} Copy" : LocalizationService.Get("Str_DefaultProfileName");
        string? name = PromptForProfileName(
            LocalizationService.Get("Str_ProfileDuplicatePromptTitle"),
            LocalizationService.Get("Str_ProfileNewPromptDesc"),
            SettingsService.MakeUniqueProfileName(_settings, seed));
        if (string.IsNullOrWhiteSpace(name) || active == null) return;

        NamedProfile? copy = SettingsService.DuplicateProfile(_settings, active.Id, name);
        if (copy == null) return;

        _settingsService.Save(_settings);
        ApplyCurrentSettingsToUiAndServices(applyThemeAndLanguage: true);
        RefreshProfilesUi();
        AppendLog(new LogEntry(LogCategory.Info, LocalizationService.Format("Str_ProfileSwitchedLog", copy.Name)));
    }

    private void OnRenameProfileClick(object sender, RoutedEventArgs e)
    {
        NamedProfile? active = _settings.Profiles
            .FirstOrDefault(p => string.Equals(p.Id, _settings.ActiveProfileId, StringComparison.Ordinal));
        if (active == null) return;

        string? name = PromptForProfileName(
            LocalizationService.Get("Str_ProfileRenamePromptTitle"),
            LocalizationService.Get("Str_ProfileNewPromptDesc"),
            active.Name);
        if (string.IsNullOrWhiteSpace(name)) return;

        if (SettingsService.RenameProfile(_settings, active.Id, name))
        {
            _settingsService.Save(_settings);
            RefreshProfilesUi();
        }
    }

    private void OnDeleteProfileClick(object sender, RoutedEventArgs e)
    {
        if (_settings.Profiles.Count <= 1)
        {
            MessageBox.Show(
                this,
                LocalizationService.Get("Str_ProfileDeleteLastWarn"),
                LocalizationService.Get("Str_ProfileDeleteConfirmTitle"),
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        NamedProfile? active = _settings.Profiles
            .FirstOrDefault(p => string.Equals(p.Id, _settings.ActiveProfileId, StringComparison.Ordinal));
        if (active == null) return;

        MessageBoxResult confirm = MessageBox.Show(
            this,
            LocalizationService.Format("Str_ProfileDeleteConfirmBody", active.Name),
            LocalizationService.Get("Str_ProfileDeleteConfirmTitle"),
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (confirm != MessageBoxResult.Yes) return;

        if (SettingsService.DeleteProfile(_settings, active.Id))
        {
            _settingsService.Save(_settings);
            ApplyCurrentSettingsToUiAndServices(applyThemeAndLanguage: true);
            RefreshProfilesUi();
        }
    }

    private void OnExportProfileClick(object sender, RoutedEventArgs e)
    {
        SettingsService.SyncActiveProfileSnapshot(_settings);
        MultiProfileTransferDialog dialog = MultiProfileTransferDialog.CreateExportDialog(_settings);
        dialog.Owner = this;

        bool? result = dialog.ShowDialog();
        if (dialog.OpenLegacyModuleExportRequested)
        {
            OpenExportDialog(ConfigModules.All);
            return;
        }

        if (result == true && !string.IsNullOrEmpty(dialog.ExportedFilePath))
        {
            string fileName = Path.GetFileName(dialog.ExportedFilePath);
            string profileNames = string.Join(", ", dialog.SelectedExportProfiles.Select(p => p.Name));
            AppendLog(new LogEntry(
                LogCategory.Info,
                LocalizationService.Format("Str_ProfileMultiExportSuccess", dialog.SelectedExportProfiles.Count, fileName)));

            MessageBox.Show(
                this,
                LocalizationService.Format("Str_TransferExportSuccessBody", fileName, profileNames),
                LocalizationService.Get("Str_TransferExportSuccessTitle"),
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
    }

    private void OpenExportDialog(ConfigModules initialSelection)
    {
        ProfileTransferDialog dialog = ProfileTransferDialog.CreateExportDialog(_settings, initialSelection, _gameDataService);
        dialog.Owner = this;

        if (dialog.ShowDialog() == true && !string.IsNullOrEmpty(dialog.ExportedFilePath))
        {
            string fileName = Path.GetFileName(dialog.ExportedFilePath);
            string moduleNames = FormatModuleList(dialog.SelectedModules);
            AppendLog(new LogEntry(
                LogCategory.Info,
                LocalizationService.Format("Log_ProfileExported", fileName, moduleNames)));

            MessageBox.Show(
                this,
                LocalizationService.Format("Str_TransferExportSuccessBody", fileName, moduleNames),
                LocalizationService.Get("Str_TransferExportSuccessTitle"),
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
    }

    private void OnImportProfileClick(object sender, RoutedEventArgs e)
    {
        var openDialog = new OpenFileDialog
        {
            Title = LocalizationService.Get("Str_TransferImportTitle"),
            Filter = "JSON Profile (*.json)|*.json|All files (*.*)|*.*",
            DefaultExt = ".json"
        };

        if (openDialog.ShowDialog(this) != true)
            return;

        if (SettingsService.TryLoadMultiProfileBundle(openDialog.FileName, out MultiProfileTransferBundle? multiBundle) &&
            multiBundle != null)
        {
            string multiFileName = Path.GetFileName(openDialog.FileName);
            MultiProfileTransferDialog multiDialog = MultiProfileTransferDialog.CreateImportDialog(_settings, multiBundle, multiFileName);
            multiDialog.Owner = this;
            if (multiDialog.ShowDialog() == true && multiDialog.SelectedImportProfiles.Count > 0)
            {
                ApplyImportedNamedProfiles(multiDialog.SelectedImportProfiles, multiDialog.ConflictMode, multiFileName);
            }
            return;
        }

        if (!ConfigTransferService.TryLoadFromFile(
                openDialog.FileName,
                out ConfigTransferBundle? bundle,
                out ConfigModules availableModules,
                out string? error) || bundle == null)
        {
            string errMsg = error ?? "Unknown error";
            AppendLog(new LogEntry(
                LogCategory.Warn,
                LocalizationService.Format("Log_ProfileImportFailed", errMsg)));

            MessageBox.Show(
                this,
                LocalizationService.Format("Str_TransferImportInvalidBody", errMsg),
                LocalizationService.Get("Str_TransferErrorTitle"),
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        string fileName = Path.GetFileName(openDialog.FileName);
        ProfileTransferDialog dialog = ProfileTransferDialog.CreateImportDialog(
            _settings,
            bundle,
            availableModules,
            fileName,
            _gameDataService);
        dialog.Owner = this;

        if (dialog.ShowDialog() == true && dialog.SelectedModules != ConfigModules.None)
        {
            ApplyImportedProfile(bundle, dialog.Selection, dialog.ConflictStrategy, fileName);
        }
    }

    private void ApplyImportedNamedProfiles(
        IReadOnlyList<ExportedNamedProfile> selectedProfiles,
        ProfileImportConflictMode conflictMode,
        string sourceFileName)
    {
        bool activeProfileOverwritten = false;
        var importedNames = new List<string>();

        foreach (ExportedNamedProfile src in selectedProfiles)
        {
            NamedProfile? existing = _settings.Profiles.FirstOrDefault(p =>
                string.Equals(p.Name.Trim(), src.Name.Trim(), StringComparison.OrdinalIgnoreCase));

            if (existing != null && conflictMode == ProfileImportConflictMode.Overwrite)
            {
                existing.SettingsSnapshotJson = src.SettingsSnapshotJson;
                existing.UpdatedAtUtc = DateTime.UtcNow;
                importedNames.Add(existing.Name);
                if (string.Equals(existing.Id, _settings.ActiveProfileId, StringComparison.Ordinal))
                {
                    SettingsService.ApplyProfileSnapshotJson(_settings, existing.SettingsSnapshotJson);
                    activeProfileOverwritten = true;
                }
            }
            else
            {
                string finalName = SettingsService.MakeUniqueProfileName(_settings, src.Name);
                var added = new NamedProfile
                {
                    Id = Guid.NewGuid().ToString("N"),
                    Name = finalName,
                    UpdatedAtUtc = DateTime.UtcNow,
                    SettingsSnapshotJson = src.SettingsSnapshotJson
                };
                _settings.Profiles.Add(added);
                importedNames.Add(added.Name);
            }
        }

        _settingsService.Save(_settings);
        if (activeProfileOverwritten)
        {
            ApplyCurrentSettingsToUiAndServices(applyThemeAndLanguage: true);
        }
        RefreshProfilesUi();

        string msg = LocalizationService.Format(
            "Str_ProfileMultiImportSuccess",
            importedNames.Count,
            sourceFileName,
            string.Join(", ", importedNames));
        AppendLog(new LogEntry(LogCategory.Info, msg));
        MessageBox.Show(
            this,
            msg,
            LocalizationService.Get("Str_TransferImportSuccessTitle"),
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    private void ApplyImportedProfile(
        ConfigTransferBundle bundle,
        ConfigTransferSelection selection,
        ListConflictStrategy strategy,
        string sourceFileName)
    {
        ConfigImportSummary summary = ConfigTransferService.ApplyImport(
            _settings,
            bundle,
            selection,
            strategy);

        _settingsService.Save(_settings);
        ApplyCurrentSettingsToUiAndServices(summary.AppliedModules.HasFlag(ConfigModules.AppearanceSystem));

        string moduleNames = FormatModuleList(summary.AppliedModules);
        string strategyLabel = LocalizationService.Get(
            strategy == ListConflictStrategy.Merge
                ? "Str_TransferConflictMergeShort"
                : "Str_TransferConflictOverwriteShort");

        AppendLog(new LogEntry(
            LogCategory.Info,
            LocalizationService.Format("Log_ProfileImported", sourceFileName, moduleNames, strategyLabel)));

        MessageBox.Show(
            this,
            LocalizationService.Format("Str_TransferImportSuccessBody", sourceFileName, moduleNames, strategyLabel),
            LocalizationService.Get("Str_TransferImportSuccessTitle"),
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    private void ApplyCurrentSettingsToUiAndServices(bool applyThemeAndLanguage)
    {
        if (applyThemeAndLanguage)
        {
            string normalizedTheme = ThemeService.ResolveThemeForCurrentChannel(_settings.Theme);
            _settings.Theme = normalizedTheme;
            ThemeService.ApplyTheme(normalizedTheme);
            string normalizedLang = LocalizationService.NormalizeLanguage(_settings.Language);
            _settings.Language = normalizedLang;
            LocalizationService.ApplyLanguage(normalizedLang);

            if (!AutoLaunchService.ApplyAutoLaunchWithLol(
                    _settings.AutoLaunchWithLolEnabled,
                    _isAdminMode,
                    out string? autoLaunchErr))
            {
                _settings.AutoLaunchWithLolEnabled = AutoLaunchService.IsAutoLaunchWithLolRegistered(_isAdminMode);
                AppendLog(new LogEntry(
                    LogCategory.Warn,
                    LocalizationService.Format("Log_AutoLaunchFailed", autoLaunchErr ?? "Unknown error")));
            }
        }

        _isInitializing = true;
        SelectThemeInCombo(_settings.Theme);
        SelectLanguageInCombo(_settings.Language ?? LocalizationService.CurrentLanguage);
        FocusGuardToggle.IsChecked = _settings.FocusGuardEnabled;
        SrBlockReadyCheckToggle.IsChecked = _settings.SrBlockReadyCheckPopup;
        SrBlockIntentToggle.IsChecked = !_settings.GetEffectiveSrAllowIntentPopup();
        SrBlockBanToggle.IsChecked = !_settings.GetEffectiveSrAllowBanPopup();
        SrBlockPickToggle.IsChecked = !_settings.GetEffectiveSrAllowPickPopup();
        SrBlockOtherBgToggle.IsChecked = _settings.SrBlockOtherBackgroundPopup;
        AramBlockReadyCheckToggle.IsChecked = _settings.AramBlockReadyCheckPopup;
        AramBlockChampSelectToggle.IsChecked = !_settings.AramAllowChampSelectPopup;
        AramBlockOtherBgToggle.IsChecked = _settings.AramBlockOtherBackgroundPopup;
        BlockLoadingScreenToggle.IsChecked = _settings.BlockGameLoadingScreenPopup;
        BlockPostGamePopupToggle.IsChecked = _settings.BlockPostGamePopup;
        ChampSelectLocalChatNotifyToggle.IsChecked = _settings.ChampSelectLocalChatNotifyEnabled;
        AutoAcceptToggle.IsChecked = _settings.AutoAcceptEnabled;
        DelaySlider.Value = Math.Clamp(_settings.AutoAcceptDelaySeconds, 0.0, 5.0);
        DelayValueBox.Text = $"{DelaySlider.Value:0.0}";
        PostGameToggle.IsChecked = _settings.PostGameExemptionEnabled;
        PostGameDurationSlider.Value = Math.Clamp(_settings.PostGameExemptionDurationSeconds, 5, 120);
        PostGameDurationBox.Text = _settings.PostGameExemptionDurationSeconds.ToString();
        AutoPlayAgainToggle.IsChecked = _settings.AutoPlayAgainEnabled;
        AutoRequeueToggle.IsChecked = _settings.AutoRequeueEnabled;
        AutoTransferOwnerToggle.IsChecked = _settings.AutoTransferOwnerEnabled;
        AutoTransferTargetBox.Text = _settings.AutoTransferOwnerTargetName ?? string.Empty;
        AutoTransferFallbackCheck.IsChecked = _settings.AutoTransferOwnerFallbackFirst;
        AutoTransferAfterGameCheck.IsChecked = _settings.AutoTransferOwnerOnlyAfterGame;
        _settings.AutoTransferOwnerDelaySeconds = Math.Clamp(_settings.AutoTransferOwnerDelaySeconds, 0, 15);
        AutoTransferDelaySlider.Value = _settings.AutoTransferOwnerDelaySeconds;
        AutoTransferDelayBox.Text = _settings.AutoTransferOwnerDelaySeconds.ToString();
        AramSniperToggle.IsChecked = _settings.AramBenchSniperEnabled;
        AutoHoverToggle.IsChecked = _settings.AutoHoverEnabled;
        SelectComboBoxByTag(AutoHoverModeComboBox, _settings.AutoHoverMode.ToString());
        AutoLockInToggle.IsChecked = _settings.AutoLockInEnabled;
        _settings.AutoLockInRemainingSeconds = Math.Clamp(_settings.AutoLockInRemainingSeconds, 1, 15);
        AutoLockInSlider.Value = _settings.AutoLockInRemainingSeconds;
        AutoLockInValueBox.Text = _settings.AutoLockInRemainingSeconds.ToString();
        AutoBanToggle.IsChecked = _settings.AutoBanEnabled;
        AutoBanConfirmToggle.IsChecked = _settings.AutoBanConfirmEnabled;
        _settings.AutoBanConfirmRemainingSeconds = Math.Clamp(_settings.AutoBanConfirmRemainingSeconds, 1, 15);
        AutoBanSlider.Value = _settings.AutoBanConfirmRemainingSeconds;
        AutoBanValueBox.Text = _settings.AutoBanConfirmRemainingSeconds.ToString();
        AramAutoSpellsToggle.IsChecked = _settings.AramAutoSummonerSpellsEnabled;
        AramDefaultSpellToggle.IsChecked = _settings.AramDefaultSpellEnabled;
        AutoSpellsToggle.IsChecked = _settings.AutoSummonerSpellsEnabled;
        QuickChatToggle.IsChecked = _settings.QuickChatEnabled;
        RandomPoolToggle.IsChecked = _settings.QuickChatRandomPoolEnabled;
        RandomPoolHotkeyRecorder.SetHotkey(
            string.IsNullOrWhiteSpace(_settings.QuickChatRandomPoolKey) ? "F8" : _settings.QuickChatRandomPoolKey);
        RandomPoolChannelComboBox.SelectedIndex = _settings.QuickChatRandomPoolChannel == QuickChatChannel.All ? 1 : 0;
        RandomPoolAvoidRepeatCheck.IsChecked = _settings.QuickChatRandomAvoidRepeat;
        SelectComboBoxByTag(QuickChatConvertModeComboBox, _settings.GetEffectiveQuickChatConvertMode().ToString());
        ZhuyinToggleSwitch.IsChecked = _settings.ZhuyinToggleEnabled;
        ZhuyinHotkeyRecorder.SetHotkey(ZhuyinTraditionalSimplifiedService.NormalizeHotkey(_settings.ZhuyinToggleHotkey));
        ZhuyinOnlyInLolToggle.IsChecked = _settings.ZhuyinToggleOnlyInLol;
        SelectComboBoxByTag(MultiSearchProviderComboBox, _settings.MultiSearchProvider);
        SelectComboBoxByTag(MultiSearchRegionComboBox, _settings.MultiSearchRegion);
        MultiSearchHotkeyComboBox.SelectedItem = string.IsNullOrWhiteSpace(_settings.MultiSearchHotkey)
            ? "None"
            : _settings.MultiSearchHotkey;
        MinimizeToTrayToggle.IsChecked = _settings.MinimizeToTrayOnClose;
        AutoApplyOnChangeToggle.IsChecked = _settings.AutoApplyOnSettingChange;
        AutoLaunchLolToggle.IsChecked = _settings.AutoLaunchWithLolEnabled;
        _isInitializing = false;

        _focusGuard.IsEnabled = _settings.FocusGuardEnabled;
        _focusGuard.BlockLoadingScreenPopup = _settings.BlockGameLoadingScreenPopup;
        _lcuService.AutoAcceptEnabled = _settings.AutoAcceptEnabled;
        _lcuService.AutoAcceptDelaySeconds = _settings.AutoAcceptDelaySeconds;
        _lcuService.AutoPlayAgainEnabled = _settings.AutoPlayAgainEnabled;
        _lcuService.AutoRequeueEnabled = _settings.AutoRequeueEnabled;
        SyncLcuAutoTransferSettings();
        ChampSelectAutoChatToggle.IsChecked = _settings.ChampSelectAutoChatEnabled;
        ChampSelectAutoChatMessageBox.Text = _settings.ChampSelectAutoChatMessage ?? string.Empty;
        ChampSelectAutoChatDelayBox.Text = Math.Clamp(_settings.ChampSelectAutoChatDelayMs, 300, 10000).ToString();
        AutoHonorToggle.IsChecked = _settings.AutoHonorEnabled;
        SelectComboBoxByTag(AutoHonorStrategyComboBox, _settings.AutoHonorStrategy.ToString());
        SelectComboBoxByTag(AutoHonorMaxCountComboBox, Math.Clamp(_settings.AutoHonorMaxCount, 0, 4).ToString());
        AutoHonorTargetBox.Text = _settings.AutoHonorTargetNames ?? string.Empty;
        AutoReportToggle.IsChecked = _settings.AutoReportEnabled;
        AutoReportIncludeAlliesCheck.IsChecked = _settings.AutoReportIncludeAllies;
        AutoReportIncludeEnemiesCheck.IsChecked = _settings.AutoReportIncludeEnemies;
        AutoReportTargetBox.Text = _settings.AutoReportTargetNames ?? string.Empty;
        AutoReportAllEnemiesToggle.IsChecked = _settings.AutoReportAllEnemies;
        AutoReportSimplifiedIdToggle.IsChecked = _settings.AutoReportSimplifiedIdEnabled;
        SelectComboBoxByTag(AutoReportSimplifiedIdCategoryComboBox, string.IsNullOrWhiteSpace(_settings.AutoReportSimplifiedIdCategory) ? "RANDOM" : _settings.AutoReportSimplifiedIdCategory);
        AutoReportSimplifiedIdCommentBox.Text = _settings.AutoReportSimplifiedIdComment ?? "中國人";
        SelectComboBoxByTag(AutoReportScopeComboBox, _settings.GetEffectiveAutoReportScope().ToString());
        SelectComboBoxByTag(AutoReportCategoryComboBox, _settings.AutoReportCategory);
        AutoReportCommentBox.Text = _settings.AutoReportComment ?? string.Empty;
        SelectComboBoxByTag(AutoTransferFallbackStrategyComboBox, _settings.AutoTransferOwnerFallbackStrategy.ToString());
        BathroomBreakToggle.IsChecked = _settings.BathroomBreakEnabled;
        _settings.BathroomBreakReconnectSeconds = Math.Clamp(
            _settings.BathroomBreakReconnectSeconds,
            BathroomBreakService.MinReconnectSeconds,
            BathroomBreakService.MaxReconnectSeconds);
        BathroomBreakSecondsBox.Text = _settings.BathroomBreakReconnectSeconds.ToString();
        BathroomBreakHotkeyRecorder.SetHotkey(string.IsNullOrWhiteSpace(_settings.BathroomBreakHotkey) ? "F6" : _settings.BathroomBreakHotkey);
        SyncLcuHonorReportSettings();
        RefreshAutoReportChampionsUi();
        RefreshBlacklistUi();
        _champSelectService.UpdateSettings(_settings);
        if (_lcuService.CurrentPhase.Equals("ChampSelect", StringComparison.OrdinalIgnoreCase))
        {
            _champSelectService.ForceReevaluateNow();
            _ = _lcuService.TriggerImmediateChampSelectPollAsync();
        }
        _quickChatService.ApplyConfiguration(_settings.QuickChatEnabled, _settings.QuickChatRules);
        ApplyFriendHotkeyServices();
        RefreshChannelUi();
        _trayService.UpdateMenuState(_settings.FocusGuardEnabled, _settings.AutoAcceptEnabled);
        _trayService.RefreshLocalization();

        ApplyPrivilegeBadge();
        RefreshConnectionStatusTexts();
        RefreshSidebarSummary();
        RefreshAramWishlistUi();
        RefreshAutoBanUi();
        RefreshAutoHoverUi();
        RefreshSpellRulesUi();
        RefreshAramSpellRulesUi();
        RefreshSpellToggleReminders();
        RefreshChampSyncStatusUi();
        RefreshGameDataPickers();
        RefreshQuickChatRulesUi();
        if (QuickChatRulesListBox.Items.Count > 0)
        {
            QuickChatRulesListBox.SelectedIndex = 0;
        }
        RefreshRandomQuotesUi();
        UpdateSelectedSpellChampionPreview();
        UpdatePostGameCountdownUi();
        RefreshUpdateBannerText();
        UpdateRepeatStatusUi(_quickChatService.IsRepeating, _quickChatService.ActiveRepeatRule);
    }

    private static string FormatModuleList(ConfigModules modules)
    {
        var names = new List<string>();
        if (modules.HasFlag(ConfigModules.FocusQueue))
            names.Add(LocalizationService.Get("Str_TransferModFocusTitle"));
        if (modules.HasFlag(ConfigModules.AramWishlist))
            names.Add(LocalizationService.Get("Str_TransferModAramTitle"));
        if (modules.HasFlag(ConfigModules.SummonersRiftPickBan))
            names.Add(LocalizationService.Get("Str_TransferModSrTitle"));
        if (modules.HasFlag(ConfigModules.SpellRules))
            names.Add(LocalizationService.Get("Str_TransferModSpellsTitle"));
        if (modules.HasFlag(ConfigModules.QuickChat))
            names.Add(LocalizationService.Get("Str_TransferModQuickChatTitle"));
        if (modules.HasFlag(ConfigModules.ImeToggle))
            names.Add(LocalizationService.Get("Str_TransferModImeTitle"));
        if (modules.HasFlag(ConfigModules.HonorReport))
        {
            bool honorReportUnlocked = FeatureFlags.IsEnabled(FeatureFlagKeys.PostGameHonorReport);
            names.Add(LocalizationService.Get(honorReportUnlocked ? "Str_NavHonorReport" : "Str_NavAutoHonor"));
        }
        if (modules.HasFlag(ConfigModules.OtherFeatures))
            names.Add(LocalizationService.Get("Str_TransferModOtherTitle"));
        if (modules.HasFlag(ConfigModules.AppearanceSystem))
            names.Add(LocalizationService.Get("Str_TransferModSystemTitle"));

        return string.Join(", ", names);
    }

    public void RestoreWindowFromExternalWake()
    {
        RestoreFromTray();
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
            _trayService.ShowBalloon("LoL AFK2Ready", LocalizationService.Get("Tray_BalloonBody"));
            return;
        }

        _postGameCountdownTimer.Stop();
        try
        {
            _repeatOverlayWindow?.Close();
            _repeatOverlayWindow = null;
        }
        catch
        {
            // Ignore overlay close errors
        }
        _bathroomBreakService.Dispose();
        _zhuyinService.Dispose();
        _quickChatService.Dispose();
        _focusGuard.Dispose();
        _gameMonitor.Dispose();
        _lcuService.Dispose();
        _trayService.Dispose();

        base.OnClosing(e);
        Application.Current.Shutdown();
    }
}
