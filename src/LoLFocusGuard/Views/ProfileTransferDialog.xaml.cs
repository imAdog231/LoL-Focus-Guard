using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media;
using LoLFocusGuard.Models;
using LoLFocusGuard.Services;
using Microsoft.Win32;

namespace LoLFocusGuard.Views;

public partial class ProfileTransferDialog : Window
{
    private enum TransferNodeKind
    {
        FocusGuard,
        FocusPopupPolicies,
        AutoAccept,
        PostGameAndPlayAgain,
        FocusAutoTransferOwner,
        AutoHonorSettings,
        AutoReportSettings,
        AutoReportBlacklist,
        AramBenchToggle,
        AramChampion,
        AramSpellAutoToggle,
        AramDefaultSpellRule,
        AramSpellRule,
        AutoBanToggle,
        AutoBanChampion,
        AutoHoverAndLock,
        AutoHoverChampion,
        SpellAutoToggle,
        SpellRule,
        MultiSearchSettings,
        QuickChatMainToggle,
        QuickChatRule,
        RandomQuote,
        ZhuyinSettings,
        ChampSelectAutoChatSettings,
        BathroomBreakSettings,
        Theme,
        Language,
        SystemBehavior
    }

    private sealed class TransferNodeItem : INotifyPropertyChanged
    {
        private bool _isChecked;
        private bool _suppressNotify;

        public TransferNodeKind Kind { get; init; }
        public string Title { get; init; } = string.Empty;
        public string Subtitle { get; init; } = string.Empty;
        public int ChampionId { get; init; }
        public SpellRuleMode SpellMode { get; init; }
        public string StringKey { get; init; } = string.Empty;
        public bool IsEnabled { get; init; } = true;
        public TransferGroupItem? Parent { get; set; }

        public bool IsChecked
        {
            get => _isChecked;
            set
            {
                if (_isChecked == value) return;
                _isChecked = value;
                OnPropertyChanged();
                if (!_suppressNotify)
                {
                    Parent?.NotifyChildCheckChanged();
                }
            }
        }

        public void SetCheckedSilently(bool value)
        {
            if (_isChecked == value) return;
            _suppressNotify = true;
            _isChecked = value;
            OnPropertyChanged(nameof(IsChecked));
            _suppressNotify = false;
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        private void OnPropertyChanged([CallerMemberName] string? name = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    private sealed class TransferGroupItem : INotifyPropertyChanged
    {
        private bool? _isChecked = true;
        private bool _isExpanded;
        private string _badgeText = string.Empty;
        private bool _suppressChildPropagation;

        public ConfigModules Module { get; init; }
        public string Title { get; init; } = string.Empty;
        public string Description { get; init; } = string.Empty;
        public bool IsEnabled { get; init; } = true;
        public bool IsZeroRulesEmpty { get; init; }
        public Brush TitleBrush { get; init; } = Brushes.White;
        public Brush BadgeBrush { get; init; } = Brushes.Gray;
        public double RowOpacity => IsEnabled ? 1.0 : 0.45;
        public bool CanExpand => IsEnabled && Children.Count > 0;
        public ObservableCollection<TransferNodeItem> Children { get; } = new();
        public Action? SelectionChangedCallback { get; set; }

        public bool IsExpanded
        {
            get => _isExpanded;
            set
            {
                if (!CanExpand) value = false;
                if (_isExpanded == value) return;
                _isExpanded = value;
                OnPropertyChanged();
            }
        }

        public bool? IsChecked
        {
            get => _isChecked;
            set
            {
                if (!IsEnabled) return;
                if (_isChecked == value) return;
                _isChecked = value;
                OnPropertyChanged();

                if (!_suppressChildPropagation && value.HasValue)
                {
                    foreach (TransferNodeItem child in Children)
                    {
                        if (child.IsEnabled)
                        {
                            child.SetCheckedSilently(value.Value);
                        }
                    }
                    RefreshBadge();
                    SelectionChangedCallback?.Invoke();
                }
            }
        }

        public string BadgeText
        {
            get => _badgeText;
            private set
            {
                if (_badgeText == value) return;
                _badgeText = value;
                OnPropertyChanged();
            }
        }

        public void AddChild(TransferNodeItem child, bool initialChecked)
        {
            child.Parent = this;
            child.SetCheckedSilently(initialChecked);
            Children.Add(child);
        }

        public void InitializeState()
        {
            if (!IsEnabled)
            {
                _isChecked = false;
                BadgeText = LocalizationService.Get("Str_TransferNotIncluded");
                OnPropertyChanged(nameof(IsChecked));
                OnPropertyChanged(nameof(CanExpand));
                return;
            }

            NotifyChildCheckChanged(notifyOwner: false);
            OnPropertyChanged(nameof(CanExpand));
        }

        public void NotifyChildCheckChanged(bool notifyOwner = true)
        {
            int total = Children.Count;
            int checkedCount = Children.Count(c => c.IsChecked);

            _suppressChildPropagation = true;
            if (total == 0)
            {
                _isChecked = IsZeroRulesEmpty ? false : _isChecked;
            }
            else if (checkedCount == 0)
            {
                _isChecked = false;
            }
            else if (checkedCount == total)
            {
                _isChecked = true;
            }
            else
            {
                _isChecked = null;
            }
            OnPropertyChanged(nameof(IsChecked));
            _suppressChildPropagation = false;

            RefreshBadge();
            if (notifyOwner)
            {
                SelectionChangedCallback?.Invoke();
            }
        }

        public void RefreshBadge()
        {
            if (!IsEnabled)
            {
                BadgeText = LocalizationService.Get("Str_TransferNotIncluded");
                return;
            }

            int total = Children.Count;
            if (total == 0)
            {
                BadgeText = LocalizationService.Format("Str_TransferCountRules", 0);
                return;
            }

            int checkedCount = Children.Count(c => c.IsChecked);
            BadgeText = LocalizationService.Format("Str_TransferSelectedRatio", checkedCount, total);
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        private void OnPropertyChanged([CallerMemberName] string? name = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    private readonly bool _isImportMode;
    private readonly AppSettings _currentSettings;
    private readonly ConfigTransferBundle? _importBundle;
    private readonly ConfigModules _availableModules;
    private readonly GameDataService? _gameData;
    private readonly ObservableCollection<TransferGroupItem> _groups = new();

    public ConfigModules SelectedModules { get; private set; }
    public ConfigTransferSelection Selection { get; private set; } = new();
    public ListConflictStrategy ConflictStrategy =>
        MergeRadio.IsChecked == true ? ListConflictStrategy.Merge : ListConflictStrategy.Overwrite;
    public string? ExportedFilePath { get; private set; }

    private ProfileTransferDialog(
        bool isImportMode,
        AppSettings currentSettings,
        ConfigModules initialSelection,
        ConfigTransferBundle? importBundle,
        ConfigModules availableModules,
        string? sourceFileName,
        GameDataService? gameData)
    {
        InitializeComponent();
        SourceInitialized += (_, _) => ThemeService.ApplyWindowChrome(this);

        _isImportMode = isImportMode;
        _currentSettings = currentSettings ?? throw new ArgumentNullException(nameof(currentSettings));
        _importBundle = importBundle;
        _availableModules = availableModules;
        _gameData = gameData;

        GroupsItemsControl.ItemsSource = _groups;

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
        ConfigModules initialSelection = ConfigModules.All,
        GameDataService? gameData = null)
    {
        return new ProfileTransferDialog(
            isImportMode: false,
            currentSettings: currentSettings,
            initialSelection: initialSelection,
            importBundle: null,
            availableModules: ConfigModules.All,
            sourceFileName: null,
            gameData: gameData);
    }

    public static ProfileTransferDialog CreateImportDialog(
        AppSettings currentSettings,
        ConfigTransferBundle bundle,
        ConfigModules availableModules,
        string sourceFileName,
        GameDataService? gameData = null)
    {
        return new ProfileTransferDialog(
            isImportMode: true,
            currentSettings: currentSettings,
            initialSelection: availableModules,
            importBundle: bundle,
            availableModules: availableModules,
            sourceFileName: sourceFileName,
            gameData: gameData);
    }

    private Brush ResolveBrush(string key, Color fallback)
    {
        return TryFindResource(key) as Brush ?? new SolidColorBrush(fallback);
    }

    private void ConfigureExportMode(ConfigModules initialSelection)
    {
        Title = LocalizationService.Get("Str_TransferExportTitle");
        DialogTitleText.Text = LocalizationService.Get("Str_TransferExportTitle");
        DialogSubtitleText.Text = LocalizationService.Get("Str_TransferExportSubtitle");
        ConfirmButton.Content = LocalizationService.Get("Str_TransferExportAction");

        SourceInfoBorder.Visibility = Visibility.Collapsed;
        ConflictPanel.Visibility = Visibility.Collapsed;

        BuildExportTree(initialSelection);
    }

    private void ConfigureImportMode(string sourceFileName)
    {
        Title = LocalizationService.Get("Str_TransferImportTitle");
        DialogTitleText.Text = LocalizationService.Get("Str_TransferImportTitle");
        DialogSubtitleText.Text = LocalizationService.Get("Str_TransferImportSubtitle");
        ConfirmButton.Content = LocalizationService.Get("Str_TransferImportAction");

        SourceInfoBorder.Visibility = Visibility.Visible;
        ConflictPanel.Visibility = Visibility.Visible;
        MergeRadio.IsChecked = true;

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

        BuildImportTree();
    }

    private void BuildExportTree(ConfigModules initialSelection)
    {
        _groups.Clear();

        Brush normalTitle = ResolveBrush("TextPrimary", Colors.White);
        Brush expTitle = ResolveBrush("ExpStatusOff", Colors.Gold);
        Brush tealBadge = ResolveBrush("AccentTeal", Colors.Teal);
        Brush mutedBadge = ResolveBrush("TextSecondary", Colors.Gray);

        // 1. Focus & Queue
        bool fqChecked = initialSelection.HasFlag(ConfigModules.FocusQueue);
        var gFocus = CreateGroup(ConfigModules.FocusQueue, "Str_TransferModFocusTitle", "Str_TransferModFocusDesc", true, normalTitle, tealBadge);
        gFocus.AddChild(new TransferNodeItem
        {
            Kind = TransferNodeKind.FocusGuard,
            Title = LocalizationService.Get("Str_TransferSubFocusGuard"),
            Subtitle = _currentSettings.FocusGuardEnabled ? "ON" : "OFF"
        }, fqChecked);
        gFocus.AddChild(new TransferNodeItem
        {
            Kind = TransferNodeKind.FocusPopupPolicies,
            Title = LocalizationService.Get("Str_TransferSubPopupPolicies")
        }, fqChecked);
        gFocus.AddChild(new TransferNodeItem
        {
            Kind = TransferNodeKind.AutoAccept,
            Title = LocalizationService.Get("Str_TransferSubAutoAccept"),
            Subtitle = _currentSettings.AutoAcceptEnabled ? $"{_currentSettings.AutoAcceptDelaySeconds:0.0}s" : "OFF"
        }, fqChecked);
        gFocus.AddChild(new TransferNodeItem
        {
            Kind = TransferNodeKind.PostGameAndPlayAgain,
            Title = LocalizationService.Get("Str_TransferSubPostGame"),
            Subtitle = _currentSettings.PostGameExemptionEnabled ? $"{_currentSettings.PostGameExemptionDurationSeconds}s" : "OFF"
        }, fqChecked);
        if (FeatureFlags.IsEnabled(FeatureFlagKeys.AutoTransferLobbyOwner))
        {
            gFocus.AddChild(new TransferNodeItem
            {
                Kind = TransferNodeKind.FocusAutoTransferOwner,
                Title = LocalizationService.Get("Str_AutoTransferOwnerTitle"),
                Subtitle = _currentSettings.AutoTransferOwnerEnabled ? $"{_currentSettings.AutoTransferOwnerDelaySeconds}s" : "OFF"
            }, fqChecked);
        }
        gFocus.InitializeState();
        _groups.Add(gFocus);

        // 2. ARAM Selection & Spells
        bool aramChecked = initialSelection.HasFlag(ConfigModules.AramWishlist);
        List<int> aramIds = (_currentSettings.AramWishlistChampionIds ?? new List<int>()).Where(id => id > 0).Distinct().ToList();
        List<ChampionSpellRule> aramSpellRules = _currentSettings.AramChampionSpellRules ?? new List<ChampionSpellRule>();
        var gAram = CreateGroup(ConfigModules.AramWishlist, "Str_TransferModAramTitle", "Str_TransferModAramDesc", true, normalTitle, (aramIds.Count + aramSpellRules.Count) > 0 ? tealBadge : mutedBadge);
        gAram.AddChild(new TransferNodeItem
        {
            Kind = TransferNodeKind.AramBenchToggle,
            Title = LocalizationService.Get("Str_AramSniperTitle"),
            Subtitle = _currentSettings.AramBenchSniperEnabled ? "ON" : "OFF"
        }, aramChecked);
        for (int i = 0; i < aramIds.Count; i++)
        {
            int cid = aramIds[i];
            gAram.AddChild(new TransferNodeItem
            {
                Kind = TransferNodeKind.AramChampion,
                ChampionId = cid,
                Title = $"#{i + 1} {ResolveChampionName(cid)}"
            }, aramChecked);
        }
        gAram.AddChild(new TransferNodeItem
        {
            Kind = TransferNodeKind.AramSpellAutoToggle,
            Title = LocalizationService.Get("Str_AramSpellsTitle"),
            Subtitle = _currentSettings.AramAutoSummonerSpellsEnabled ? "ON" : "OFF"
        }, aramChecked);
        gAram.AddChild(new TransferNodeItem
        {
            Kind = TransferNodeKind.AramDefaultSpellRule,
            Title = LocalizationService.Get("Str_AramDefaultSpellTitle"),
            Subtitle = _currentSettings.AramDefaultSpellEnabled
                ? $"{ResolveSpellName(_currentSettings.AramDefaultSpell1Id)} + {ResolveSpellName(_currentSettings.AramDefaultSpell2Id)}"
                : "OFF"
        }, aramChecked);
        foreach (ChampionSpellRule r in aramSpellRules)
        {
            string champName = !string.IsNullOrWhiteSpace(r.ChampionName) ? r.ChampionName : ResolveChampionName(r.ChampionId);
            string s1 = ResolveSpellName(r.Spell1Id);
            string s2 = ResolveSpellName(r.Spell2Id);
            gAram.AddChild(new TransferNodeItem
            {
                Kind = TransferNodeKind.AramSpellRule,
                ChampionId = r.ChampionId,
                SpellMode = SpellRuleMode.AramOnly,
                Title = $"{champName} · {s1} + {s2}"
            }, aramChecked);
        }
        gAram.InitializeState();
        _groups.Add(gAram);

        // 2b. Summoner's Rift Pick, Ban & Spells
        bool srChecked = initialSelection.HasFlag(ConfigModules.SummonersRiftPickBan);
        List<int> banIds = (_currentSettings.AutoBanChampionIds ?? new List<int>()).Where(id => id > 0).Distinct().Take(3).ToList();
        List<int> hoverIds = (_currentSettings.AutoHoverChampionIds ?? new List<int>()).Where(id => id > 0).Distinct().Take(3).ToList();
        List<ChampionSpellRule> srSpellRules = _currentSettings.ChampionSpellRules ?? new List<ChampionSpellRule>();
        var gSr = CreateGroup(ConfigModules.SummonersRiftPickBan, "Str_TransferModSrTitle", "Str_TransferModSrDesc", true, normalTitle, (banIds.Count + hoverIds.Count + srSpellRules.Count) > 0 ? tealBadge : mutedBadge);
        gSr.AddChild(new TransferNodeItem
        {
            Kind = TransferNodeKind.AutoBanToggle,
            Title = LocalizationService.Get("Str_AutoBanTitle"),
            Subtitle = _currentSettings.AutoBanEnabled ? $"{_currentSettings.AutoBanConfirmRemainingSeconds}s" : "OFF"
        }, srChecked);
        for (int i = 0; i < banIds.Count; i++)
        {
            int cid = banIds[i];
            gSr.AddChild(new TransferNodeItem
            {
                Kind = TransferNodeKind.AutoBanChampion,
                ChampionId = cid,
                Title = $"Ban #{i + 1} {ResolveChampionName(cid)}"
            }, srChecked);
        }
        gSr.AddChild(new TransferNodeItem
        {
            Kind = TransferNodeKind.AutoHoverAndLock,
            Title = LocalizationService.Get("Str_AutoHoverTitle"),
            Subtitle = _currentSettings.AutoHoverEnabled ? (_currentSettings.AutoLockInEnabled ? $"{_currentSettings.AutoLockInRemainingSeconds}s" : "Hover") : "OFF"
        }, srChecked);
        for (int i = 0; i < hoverIds.Count; i++)
        {
            int cid = hoverIds[i];
            gSr.AddChild(new TransferNodeItem
            {
                Kind = TransferNodeKind.AutoHoverChampion,
                ChampionId = cid,
                Title = $"Pick #{i + 1} {ResolveChampionName(cid)}"
            }, srChecked);
        }
        gSr.AddChild(new TransferNodeItem
        {
            Kind = TransferNodeKind.SpellAutoToggle,
            Title = LocalizationService.Get("Str_SrSpellsTitle"),
            Subtitle = _currentSettings.AutoSummonerSpellsEnabled ? "ON" : "OFF"
        }, srChecked);
        foreach (ChampionSpellRule r in srSpellRules)
        {
            string champName = !string.IsNullOrWhiteSpace(r.ChampionName) ? r.ChampionName : ResolveChampionName(r.ChampionId);
            string s1 = ResolveSpellName(r.Spell1Id);
            string s2 = ResolveSpellName(r.Spell2Id);
            gSr.AddChild(new TransferNodeItem
            {
                Kind = TransferNodeKind.SpellRule,
                ChampionId = r.ChampionId,
                SpellMode = r.Mode,
                Title = $"{champName} · {s1} + {s2}"
            }, srChecked);
        }
        gSr.AddChild(new TransferNodeItem
        {
            Kind = TransferNodeKind.MultiSearchSettings,
            Title = LocalizationService.Get("Str_MultiSearchTitle"),
            Subtitle = $"{_currentSettings.MultiSearchProvider} / {_currentSettings.MultiSearchRegion}"
        }, srChecked);
        gSr.InitializeState();
        _groups.Add(gSr);

        // 3b. Traditional/Simplified IME Toggle (Windows Default IME Only)
        if (FeatureFlags.IsEnabled(FeatureFlagKeys.ZhuyinTradSimpToggle) &&
            (LocalizationService.IsCurrentLanguageChinese || _currentSettings.ZhuyinToggleEnabled))
        {
            bool imeChecked = initialSelection.HasFlag(ConfigModules.ImeToggle);
            var gIme = CreateGroup(ConfigModules.ImeToggle, "Str_TransferModImeTitle", "Str_TransferModImeDesc", true, normalTitle, tealBadge);
            gIme.AddChild(new TransferNodeItem
            {
                Kind = TransferNodeKind.ZhuyinSettings,
                Title = LocalizationService.Get("Str_ZhuyinToggleTitle"),
                Subtitle = $"{(_currentSettings.ZhuyinToggleEnabled ? "ON" : "OFF")} · {_currentSettings.ZhuyinToggleHotkey}"
            }, imeChecked);
            gIme.InitializeState();
            _groups.Add(gIme);
        }

        // 3c. Honor & Report (Auto Honor on all channels; Auto Report & Blacklist on beta/dev)
        bool honorReportUnlocked = FeatureFlags.IsEnabled(FeatureFlagKeys.PostGameHonorReport);
        bool honorChecked = initialSelection.HasFlag(ConfigModules.HonorReport);
        var gHonor = CreateGroup(
            ConfigModules.HonorReport,
            honorReportUnlocked ? "Str_NavHonorReport" : "Str_NavAutoHonor",
            honorReportUnlocked ? "Str_TransferModHonorReportDesc" : "Str_TransferModAutoHonorDesc",
            true,
            normalTitle,
            tealBadge);
        gHonor.AddChild(new TransferNodeItem
        {
            Kind = TransferNodeKind.AutoHonorSettings,
            Title = LocalizationService.Get("Str_AutoHonorTitle"),
            Subtitle = _currentSettings.AutoHonorEnabled ? "ON" : "OFF"
        }, honorChecked);
        if (honorReportUnlocked)
        {
            gHonor.AddChild(new TransferNodeItem
            {
                Kind = TransferNodeKind.AutoReportSettings,
                Title = LocalizationService.Get("Str_TransferSubAutoReport"),
                Subtitle = (_currentSettings.AutoReportEnabled || _currentSettings.AutoReportSimplifiedIdEnabled) ? "ON" : "OFF"
            }, honorChecked);
            int blacklistCount = (_currentSettings.AutoReportBlacklist ?? new List<BlacklistEntry>()).Count;
            gHonor.AddChild(new TransferNodeItem
            {
                Kind = TransferNodeKind.AutoReportBlacklist,
                Title = LocalizationService.Get("Str_BlacklistListLabel"),
                Subtitle = LocalizationService.Format("Str_TransferBlacklistCount", blacklistCount)
            }, honorChecked);
        }
        gHonor.InitializeState();
        _groups.Add(gHonor);

        // 4. Quick Chat & Experimental
        bool qcChecked = initialSelection.HasFlag(ConfigModules.QuickChat);
        List<QuickChatRule> qcRules = _currentSettings.QuickChatRules ?? new List<QuickChatRule>();
        List<string> quotes = (_currentSettings.QuickChatRandomQuotes ?? new List<string>()).Where(q => !string.IsNullOrWhiteSpace(q)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        bool hasAnyQcItems = qcRules.Count > 0 ||
                             quotes.Count > 0 ||
                             FeatureFlags.IsEnabled(FeatureFlagKeys.ChampSelectAutoChat);
        var gQc = CreateGroup(ConfigModules.QuickChat, "Str_TransferModQuickChatTitle", "Str_TransferModQuickChatDesc", true, expTitle, hasAnyQcItems ? expTitle : mutedBadge, isZeroRulesEmpty: !hasAnyQcItems);
        if (hasAnyQcItems)
        {
            gQc.AddChild(new TransferNodeItem
            {
                Kind = TransferNodeKind.QuickChatMainToggle,
                Title = LocalizationService.Get("Str_QuickChatTitle"),
                Subtitle = _currentSettings.QuickChatEnabled ? "ON" : "OFF"
            }, qcChecked);
            foreach (QuickChatRule r in qcRules)
            {
                gQc.AddChild(new TransferNodeItem
                {
                    Kind = TransferNodeKind.QuickChatRule,
                    StringKey = r.KeyName,
                    Title = $"[{r.KeyName}] {r.Message}",
                    Subtitle = r.Channel.ToString()
                }, qcChecked);
            }
            foreach (string q in quotes)
            {
                gQc.AddChild(new TransferNodeItem
                {
                    Kind = TransferNodeKind.RandomQuote,
                    StringKey = q,
                    Title = $"🎲 {q}"
                }, qcChecked);
            }
            if (FeatureFlags.IsEnabled(FeatureFlagKeys.ChampSelectAutoChat))
            {
                gQc.AddChild(new TransferNodeItem
                {
                    Kind = TransferNodeKind.ChampSelectAutoChatSettings,
                    Title = LocalizationService.Get("Str_ChampSelectAutoChatTitle"),
                    Subtitle = _currentSettings.ChampSelectAutoChatEnabled ? "ON" : "OFF"
                }, qcChecked);
            }
        }
        gQc.InitializeState();
        _groups.Add(gQc);

        // 4b. Other Features (Bathroom Break)
        bool otherChecked = initialSelection.HasFlag(ConfigModules.OtherFeatures);
        var gOther = CreateGroup(ConfigModules.OtherFeatures, "Str_TransferModOtherTitle", "Str_TransferModOtherDesc", true, normalTitle, tealBadge);
        string bbHotkeyDisplay = string.IsNullOrWhiteSpace(_currentSettings.BathroomBreakHotkey)
            ? LocalizationService.Get("Str_None")
            : _currentSettings.BathroomBreakHotkey;
        gOther.AddChild(new TransferNodeItem
        {
            Kind = TransferNodeKind.BathroomBreakSettings,
            Title = LocalizationService.Get("Str_BathroomBreakTitle"),
            Subtitle = $"{(_currentSettings.BathroomBreakEnabled ? "ON" : "OFF")} · {_currentSettings.BathroomBreakReconnectSeconds}s · {bbHotkeyDisplay}"
        }, otherChecked);
        gOther.InitializeState();
        _groups.Add(gOther);

        // 5. Appearance & System
        bool sysChecked = initialSelection.HasFlag(ConfigModules.AppearanceSystem);
        var gSys = CreateGroup(ConfigModules.AppearanceSystem, "Str_TransferModSystemTitle", "Str_TransferModSystemDesc", true, normalTitle, tealBadge);
        gSys.AddChild(new TransferNodeItem
        {
            Kind = TransferNodeKind.Theme,
            Title = LocalizationService.Get("Str_ThemeLabel"),
            Subtitle = ResolveThemeDisplayName(_currentSettings.Theme)
        }, sysChecked);
        gSys.AddChild(new TransferNodeItem
        {
            Kind = TransferNodeKind.Language,
            Title = LocalizationService.Get("Str_LanguageLabel"),
            Subtitle = LocalizationService.NormalizeLanguage(_currentSettings.Language)
        }, sysChecked);
        gSys.AddChild(new TransferNodeItem
        {
            Kind = TransferNodeKind.SystemBehavior,
            Title = LocalizationService.Get("Str_TransferSubSystemBehavior")
        }, sysChecked);
        gSys.InitializeState();
        _groups.Add(gSys);
    }

    private void BuildImportTree()
    {
        _groups.Clear();
        if (_importBundle == null) return;

        Brush normalTitle = ResolveBrush("TextPrimary", Colors.White);
        Brush expTitle = ResolveBrush("ExpStatusOff", Colors.Gold);
        Brush tealBadge = ResolveBrush("AccentTeal", Colors.Teal);
        Brush mutedBadge = ResolveBrush("TextSecondary", Colors.Gray);

        // 1. Focus & Queue
        FocusQueueSection? fq = _importBundle.FocusQueue;
        bool fqAvail = _availableModules.HasFlag(ConfigModules.FocusQueue) && fq != null;
        var gFocus = CreateGroup(ConfigModules.FocusQueue, "Str_TransferModFocusTitle", "Str_TransferModFocusDesc", fqAvail, normalTitle, fqAvail ? tealBadge : mutedBadge);
        if (fqAvail && fq != null)
        {
            if (fq.FocusGuardEnabled.HasValue)
                gFocus.AddChild(new TransferNodeItem { Kind = TransferNodeKind.FocusGuard, Title = LocalizationService.Get("Str_TransferSubFocusGuard"), Subtitle = fq.FocusGuardEnabled.Value ? "ON" : "OFF" }, true);
            if (fq.SrBlockReadyCheckPopup.HasValue || fq.SrAllowChampSelectPopup.HasValue ||
                fq.SrAllowChampSelectIntentPopup.HasValue || fq.SrAllowChampSelectBanPopup.HasValue || fq.SrAllowChampSelectPickPopup.HasValue ||
                fq.SrBlockOtherBackgroundPopup.HasValue ||
                fq.AramBlockReadyCheckPopup.HasValue || fq.AramAllowChampSelectPopup.HasValue || fq.AramBlockOtherBackgroundPopup.HasValue ||
                fq.BlockGameLoadingScreenPopup.HasValue || fq.BlockPostGamePopup.HasValue)
                gFocus.AddChild(new TransferNodeItem { Kind = TransferNodeKind.FocusPopupPolicies, Title = LocalizationService.Get("Str_TransferSubPopupPolicies") }, true);
            if (fq.AutoAcceptEnabled.HasValue || fq.AutoAcceptDelaySeconds.HasValue)
                gFocus.AddChild(new TransferNodeItem { Kind = TransferNodeKind.AutoAccept, Title = LocalizationService.Get("Str_TransferSubAutoAccept"), Subtitle = fq.AutoAcceptEnabled == true ? $"{fq.AutoAcceptDelaySeconds ?? 1.0:0.0}s" : "OFF" }, true);
            if (fq.PostGameExemptionEnabled.HasValue || fq.AutoPlayAgainEnabled.HasValue || fq.AutoRequeueEnabled.HasValue)
                gFocus.AddChild(new TransferNodeItem { Kind = TransferNodeKind.PostGameAndPlayAgain, Title = LocalizationService.Get("Str_TransferSubPostGame") }, true);
            if (fq.AutoTransferOwnerEnabled.HasValue || fq.AutoTransferOwnerTargetName != null || fq.AutoTransferOwnerDelaySeconds.HasValue)
                gFocus.AddChild(new TransferNodeItem { Kind = TransferNodeKind.FocusAutoTransferOwner, Title = LocalizationService.Get("Str_AutoTransferOwnerTitle") }, true);
        }
        gFocus.InitializeState();
        _groups.Add(gFocus);

        // 2. ARAM Selection & Spells
        AramWishlistSection? aram = _importBundle.AramWishlist;
        bool aramAvail = _availableModules.HasFlag(ConfigModules.AramWishlist) && aram != null;
        var gAram = CreateGroup(ConfigModules.AramWishlist, "Str_TransferModAramTitle", "Str_TransferModAramDesc", aramAvail, normalTitle, aramAvail ? tealBadge : mutedBadge);
        if (aramAvail && aram != null)
        {
            if (aram.AramBenchSniperEnabled.HasValue)
                gAram.AddChild(new TransferNodeItem { Kind = TransferNodeKind.AramBenchToggle, Title = LocalizationService.Get("Str_AramSniperTitle"), Subtitle = aram.AramBenchSniperEnabled.Value ? "ON" : "OFF" }, true);
            List<int> ids = (aram.AramWishlistChampionIds ?? new List<int>()).Where(id => id > 0).Distinct().ToList();
            for (int i = 0; i < ids.Count; i++)
            {
                int cid = ids[i];
                gAram.AddChild(new TransferNodeItem { Kind = TransferNodeKind.AramChampion, ChampionId = cid, Title = $"#{i + 1} {ResolveChampionName(cid)}" }, true);
            }
            if (aram.AramAutoSummonerSpellsEnabled.HasValue)
                gAram.AddChild(new TransferNodeItem { Kind = TransferNodeKind.AramSpellAutoToggle, Title = LocalizationService.Get("Str_AramSpellsTitle"), Subtitle = aram.AramAutoSummonerSpellsEnabled.Value ? "ON" : "OFF" }, true);
            if (aram.AramDefaultSpellEnabled.HasValue || aram.AramDefaultSpell1Id.HasValue || aram.AramDefaultSpell2Id.HasValue)
            {
                string sub = aram.AramDefaultSpellEnabled == false
                    ? "OFF"
                    : $"{ResolveSpellName(aram.AramDefaultSpell1Id ?? 4)} + {ResolveSpellName(aram.AramDefaultSpell2Id ?? 32)}";
                gAram.AddChild(new TransferNodeItem { Kind = TransferNodeKind.AramDefaultSpellRule, Title = LocalizationService.Get("Str_AramDefaultSpellTitle"), Subtitle = sub }, true);
            }
            if (aram.AramChampionSpellRules != null)
            {
                foreach (ChampionSpellRule r in aram.AramChampionSpellRules)
                {
                    string champName = !string.IsNullOrWhiteSpace(r.ChampionName) ? r.ChampionName : ResolveChampionName(r.ChampionId);
                    gAram.AddChild(new TransferNodeItem
                    {
                        Kind = TransferNodeKind.AramSpellRule,
                        ChampionId = r.ChampionId,
                        SpellMode = SpellRuleMode.AramOnly,
                        Title = $"{champName} · {ResolveSpellName(r.Spell1Id)} + {ResolveSpellName(r.Spell2Id)}"
                    }, true);
                }
            }
        }
        gAram.InitializeState();
        _groups.Add(gAram);

        // 2b. Summoner's Rift Pick, Ban & Spells
        SummonersRiftSection? sr = _importBundle.SummonersRift;
        bool srAvail = _availableModules.HasFlag(ConfigModules.SummonersRiftPickBan) && sr != null;
        var gSr = CreateGroup(ConfigModules.SummonersRiftPickBan, "Str_TransferModSrTitle", "Str_TransferModSrDesc", srAvail, normalTitle, srAvail ? tealBadge : mutedBadge);
        if (srAvail && sr != null)
        {
            if (sr.AutoBanEnabled.HasValue || sr.AutoBanConfirmEnabled.HasValue || sr.AutoBanConfirmRemainingSeconds.HasValue)
                gSr.AddChild(new TransferNodeItem { Kind = TransferNodeKind.AutoBanToggle, Title = LocalizationService.Get("Str_AutoBanTitle"), Subtitle = sr.AutoBanEnabled == true ? "ON" : "OFF" }, true);
            List<int> banIds = (sr.AutoBanChampionIds ?? new List<int>()).Where(id => id > 0).Distinct().Take(3).ToList();
            for (int i = 0; i < banIds.Count; i++)
            {
                int cid = banIds[i];
                gSr.AddChild(new TransferNodeItem { Kind = TransferNodeKind.AutoBanChampion, ChampionId = cid, Title = $"Ban #{i + 1} {ResolveChampionName(cid)}" }, true);
            }
            if (sr.AutoHoverEnabled.HasValue || sr.AutoHoverMode.HasValue || sr.AutoLockInEnabled.HasValue || sr.AutoLockInRemainingSeconds.HasValue)
                gSr.AddChild(new TransferNodeItem { Kind = TransferNodeKind.AutoHoverAndLock, Title = LocalizationService.Get("Str_AutoHoverTitle"), Subtitle = sr.AutoHoverEnabled == true ? "ON" : "OFF" }, true);
            List<int> hoverIds = (sr.AutoHoverChampionIds ?? new List<int>()).Where(id => id > 0).Distinct().Take(3).ToList();
            for (int i = 0; i < hoverIds.Count; i++)
            {
                int cid = hoverIds[i];
                gSr.AddChild(new TransferNodeItem { Kind = TransferNodeKind.AutoHoverChampion, ChampionId = cid, Title = $"Pick #{i + 1} {ResolveChampionName(cid)}" }, true);
            }
            if (sr.AutoSummonerSpellsEnabled.HasValue)
                gSr.AddChild(new TransferNodeItem { Kind = TransferNodeKind.SpellAutoToggle, Title = LocalizationService.Get("Str_SrSpellsTitle"), Subtitle = sr.AutoSummonerSpellsEnabled.Value ? "ON" : "OFF" }, true);
            if (sr.ChampionSpellRules != null)
            {
                foreach (ChampionSpellRule r in sr.ChampionSpellRules)
                {
                    string champName = !string.IsNullOrWhiteSpace(r.ChampionName) ? r.ChampionName : ResolveChampionName(r.ChampionId);
                    gSr.AddChild(new TransferNodeItem
                    {
                        Kind = TransferNodeKind.SpellRule,
                        ChampionId = r.ChampionId,
                        SpellMode = r.Mode,
                        Title = $"{champName} · {ResolveSpellName(r.Spell1Id)} + {ResolveSpellName(r.Spell2Id)}"
                    }, true);
                }
            }
            if (!string.IsNullOrWhiteSpace(sr.MultiSearchProvider) || !string.IsNullOrWhiteSpace(sr.MultiSearchRegion) || !string.IsNullOrWhiteSpace(sr.MultiSearchHotkey))
                gSr.AddChild(new TransferNodeItem { Kind = TransferNodeKind.MultiSearchSettings, Title = LocalizationService.Get("Str_MultiSearchTitle"), Subtitle = $"{sr.MultiSearchProvider ?? "OPGG"} / {sr.MultiSearchRegion ?? "auto"}" }, true);
        }
        gSr.InitializeState();
        _groups.Add(gSr);

        // 3b. Traditional/Simplified IME Toggle (Windows Default IME Only)
        ImeToggleSection? ime = _importBundle.ImeToggle;
        bool imeAvail = _availableModules.HasFlag(ConfigModules.ImeToggle) && ime != null;
        var gIme = CreateGroup(ConfigModules.ImeToggle, "Str_TransferModImeTitle", "Str_TransferModImeDesc", imeAvail, normalTitle, imeAvail ? tealBadge : mutedBadge);
        if (imeAvail && ime != null)
        {
            gIme.AddChild(new TransferNodeItem
            {
                Kind = TransferNodeKind.ZhuyinSettings,
                Title = LocalizationService.Get("Str_ZhuyinToggleTitle"),
                Subtitle = ime.ZhuyinToggleHotkey ?? string.Empty
            }, true);
        }
        gIme.InitializeState();
        _groups.Add(gIme);

        // 3c. Honor & Report
        bool honorReportUnlocked = FeatureFlags.IsEnabled(FeatureFlagKeys.PostGameHonorReport);
        HonorReportSection? hr = _importBundle.HonorReport;
        bool hasHonor = ConfigTransferService.HasHonorData(hr);
        bool hasReport = honorReportUnlocked && ConfigTransferService.HasReportData(hr);
        bool hasBlacklist = honorReportUnlocked && hr?.AutoReportBlacklist != null;
        bool hrAvail = _availableModules.HasFlag(ConfigModules.HonorReport) && hr != null && (hasHonor || hasReport || hasBlacklist);
        var gHonor = CreateGroup(
            ConfigModules.HonorReport,
            honorReportUnlocked ? "Str_NavHonorReport" : "Str_NavAutoHonor",
            honorReportUnlocked ? "Str_TransferModHonorReportDesc" : "Str_TransferModAutoHonorDesc",
            hrAvail,
            normalTitle,
            hrAvail ? tealBadge : mutedBadge);
        if (hrAvail && hr != null)
        {
            if (hasHonor)
            {
                gHonor.AddChild(new TransferNodeItem
                {
                    Kind = TransferNodeKind.AutoHonorSettings,
                    Title = LocalizationService.Get("Str_AutoHonorTitle"),
                    Subtitle = hr.AutoHonorEnabled == true ? "ON" : (hr.AutoHonorEnabled == false ? "OFF" : "-")
                }, true);
            }
            if (hasReport)
            {
                gHonor.AddChild(new TransferNodeItem
                {
                    Kind = TransferNodeKind.AutoReportSettings,
                    Title = LocalizationService.Get("Str_TransferSubAutoReport"),
                    Subtitle = (hr.AutoReportEnabled == true || hr.AutoReportSimplifiedIdEnabled == true)
                        ? "ON"
                        : ((hr.AutoReportEnabled == false && hr.AutoReportSimplifiedIdEnabled != true) ? "OFF" : "-")
                }, true);
            }
            if (hasBlacklist && hr.AutoReportBlacklist != null)
            {
                gHonor.AddChild(new TransferNodeItem
                {
                    Kind = TransferNodeKind.AutoReportBlacklist,
                    Title = LocalizationService.Get("Str_BlacklistListLabel"),
                    Subtitle = LocalizationService.Format("Str_TransferBlacklistCount", hr.AutoReportBlacklist.Count)
                }, true);
            }
        }
        gHonor.InitializeState();
        _groups.Add(gHonor);

        // 4. Quick Chat & Experimental
        QuickChatSection? qc = _importBundle.QuickChat;
        bool qcAvail = _availableModules.HasFlag(ConfigModules.QuickChat) && qc != null;
        var gQc = CreateGroup(ConfigModules.QuickChat, "Str_TransferModQuickChatTitle", "Str_TransferModQuickChatDesc", qcAvail, expTitle, qcAvail ? expTitle : mutedBadge);
        if (qcAvail && qc != null)
        {
            if (qc.QuickChatEnabled.HasValue || qc.QuickChatRandomPoolEnabled.HasValue || qc.QuickChatAutoConvertSimplified.HasValue)
                gQc.AddChild(new TransferNodeItem { Kind = TransferNodeKind.QuickChatMainToggle, Title = LocalizationService.Get("Str_QuickChatTitle") }, true);
            if (qc.QuickChatRules != null)
            {
                foreach (QuickChatRule r in qc.QuickChatRules)
                {
                    gQc.AddChild(new TransferNodeItem
                    {
                        Kind = TransferNodeKind.QuickChatRule,
                        StringKey = r.KeyName,
                        Title = $"[{r.KeyName}] {r.Message}",
                        Subtitle = r.Channel.ToString()
                    }, true);
                }
            }
            if (qc.QuickChatRandomQuotes != null)
            {
                foreach (string q in qc.QuickChatRandomQuotes.Where(s => !string.IsNullOrWhiteSpace(s)).Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    gQc.AddChild(new TransferNodeItem { Kind = TransferNodeKind.RandomQuote, StringKey = q.Trim(), Title = $"🎲 {q.Trim()}" }, true);
                }
            }
            if (qc.ChampSelectAutoChatEnabled.HasValue || qc.ChampSelectAutoChatMessage != null || qc.ChampSelectAutoChatDelayMs.HasValue)
                gQc.AddChild(new TransferNodeItem { Kind = TransferNodeKind.ChampSelectAutoChatSettings, Title = LocalizationService.Get("Str_ChampSelectAutoChatTitle") }, true);
        }
        gQc.InitializeState();
        _groups.Add(gQc);

        // 4b. Other Features (Bathroom Break)
        OtherFeaturesSection? other = _importBundle.OtherFeatures;
        bool otherAvail = _availableModules.HasFlag(ConfigModules.OtherFeatures) && other != null;
        var gOther = CreateGroup(ConfigModules.OtherFeatures, "Str_TransferModOtherTitle", "Str_TransferModOtherDesc", otherAvail, normalTitle, otherAvail ? tealBadge : mutedBadge);
        if (otherAvail && other != null)
        {
            string stateText = other.BathroomBreakEnabled == true ? "ON" : (other.BathroomBreakEnabled == false ? "OFF" : "-");
            string secText = other.BathroomBreakReconnectSeconds.HasValue ? $"{other.BathroomBreakReconnectSeconds.Value}s" : "-";
            string hkText = !string.IsNullOrWhiteSpace(other.BathroomBreakHotkey) ? other.BathroomBreakHotkey : "-";
            gOther.AddChild(new TransferNodeItem
            {
                Kind = TransferNodeKind.BathroomBreakSettings,
                Title = LocalizationService.Get("Str_BathroomBreakTitle"),
                Subtitle = $"{stateText} · {secText} · {hkText}"
            }, true);
        }
        gOther.InitializeState();
        _groups.Add(gOther);

        // 5. Appearance & System
        AppearanceSystemSection? sys = _importBundle.AppearanceSystem;
        bool sysAvail = _availableModules.HasFlag(ConfigModules.AppearanceSystem) && sys != null;
        var gSys = CreateGroup(ConfigModules.AppearanceSystem, "Str_TransferModSystemTitle", "Str_TransferModSystemDesc", sysAvail, normalTitle, sysAvail ? tealBadge : mutedBadge);
        if (sysAvail && sys != null)
        {
            if (!string.IsNullOrWhiteSpace(sys.Theme))
                gSys.AddChild(new TransferNodeItem { Kind = TransferNodeKind.Theme, Title = LocalizationService.Get("Str_ThemeLabel"), Subtitle = ResolveThemeDisplayName(sys.Theme) }, true);
            if (!string.IsNullOrWhiteSpace(sys.Language))
                gSys.AddChild(new TransferNodeItem { Kind = TransferNodeKind.Language, Title = LocalizationService.Get("Str_LanguageLabel"), Subtitle = LocalizationService.NormalizeLanguage(sys.Language) }, true);
            if (sys.AutoLaunchWithLolEnabled.HasValue || sys.MinimizeToTrayOnClose.HasValue)
                gSys.AddChild(new TransferNodeItem { Kind = TransferNodeKind.SystemBehavior, Title = LocalizationService.Get("Str_TransferSubSystemBehavior") }, true);
        }
        gSys.InitializeState();
        _groups.Add(gSys);
    }

    private TransferGroupItem CreateGroup(
        ConfigModules module,
        string titleKey,
        string descKey,
        bool isEnabled,
        Brush titleBrush,
        Brush badgeBrush,
        bool isZeroRulesEmpty = false)
    {
        return new TransferGroupItem
        {
            Module = module,
            Title = LocalizationService.Get(titleKey),
            Description = LocalizationService.Get(descKey),
            IsEnabled = isEnabled,
            IsZeroRulesEmpty = isZeroRulesEmpty,
            TitleBrush = titleBrush,
            BadgeBrush = badgeBrush,
            SelectionChangedCallback = UpdateConfirmButtonState
        };
    }

    private string ResolveChampionName(int championId)
    {
        string? name = _gameData?.GetChampionName(championId);
        return !string.IsNullOrWhiteSpace(name) ? name : $"#{championId}";
    }

    private string ResolveSpellName(int spellId)
    {
        string? name = _gameData?.GetSpellName(spellId);
        return !string.IsNullOrWhiteSpace(name) ? name : $"#{spellId}";
    }

    private static string ResolveThemeDisplayName(string? themeName)
    {
        string normalized = ThemeService.NormalizeTheme(themeName);
        string key = $"Str_Theme{normalized}";
        string localized = LocalizationService.Get(key);
        return string.IsNullOrWhiteSpace(localized) || string.Equals(localized, key, StringComparison.Ordinal)
            ? normalized
            : localized;
    }

    private ConfigTransferSelection BuildSelection()
    {
        var sel = new ConfigTransferSelection();
        foreach (TransferGroupItem group in _groups)
        {
            if (!group.IsEnabled) continue;
            foreach (TransferNodeItem child in group.Children)
            {
                if (!child.IsEnabled || !child.IsChecked) continue;
                switch (child.Kind)
                {
                    case TransferNodeKind.FocusGuard:
                        sel.FocusGuard = true;
                        break;
                    case TransferNodeKind.FocusPopupPolicies:
                        sel.FocusPopupPolicies = true;
                        break;
                    case TransferNodeKind.AutoAccept:
                        sel.AutoAccept = true;
                        break;
                    case TransferNodeKind.PostGameAndPlayAgain:
                        sel.PostGameAndPlayAgain = true;
                        break;
                    case TransferNodeKind.FocusAutoTransferOwner:
                        sel.FocusAutoTransferOwner = true;
                        break;
                    case TransferNodeKind.AutoHonorSettings:
                        sel.AutoHonorSettings = true;
                        break;
                    case TransferNodeKind.AutoReportSettings:
                        sel.AutoReportSettings = true;
                        break;
                    case TransferNodeKind.AutoReportBlacklist:
                        sel.AutoReportBlacklist = true;
                        break;
                    case TransferNodeKind.AramBenchToggle:
                        sel.AramBenchEnabledFlag = true;
                        break;
                    case TransferNodeKind.AramChampion:
                        sel.SelectedAramChampionIds.Add(child.ChampionId);
                        break;
                    case TransferNodeKind.AramSpellAutoToggle:
                        sel.AramAutoSummonerSpellsFlag = true;
                        break;
                    case TransferNodeKind.AramDefaultSpellRule:
                        sel.AramDefaultSpellFlag = true;
                        break;
                    case TransferNodeKind.AramSpellRule:
                        sel.SelectedAramSpellRuleChampionIds.Add(child.ChampionId);
                        break;
                    case TransferNodeKind.AutoBanToggle:
                        sel.AutoBanFlag = true;
                        break;
                    case TransferNodeKind.AutoBanChampion:
                        sel.SelectedAutoBanChampionIds.Add(child.ChampionId);
                        break;
                    case TransferNodeKind.AutoHoverAndLock:
                        sel.AutoHoverAndLock = true;
                        break;
                    case TransferNodeKind.AutoHoverChampion:
                        sel.SelectedAutoHoverChampionIds.Add(child.ChampionId);
                        break;
                    case TransferNodeKind.SpellAutoToggle:
                        sel.AutoSummonerSpellsFlag = true;
                        break;
                    case TransferNodeKind.SpellRule:
                        sel.SelectedSpellRules.Add((child.ChampionId, child.SpellMode));
                        break;
                    case TransferNodeKind.MultiSearchSettings:
                        sel.MultiSearchSettings = true;
                        break;
                    case TransferNodeKind.QuickChatMainToggle:
                        sel.QuickChatMainFlag = true;
                        break;
                    case TransferNodeKind.QuickChatRule:
                        sel.SelectedQuickChatRuleKeys.Add(child.StringKey);
                        break;
                    case TransferNodeKind.RandomQuote:
                        sel.SelectedRandomQuotes.Add(child.StringKey);
                        break;
                    case TransferNodeKind.ZhuyinSettings:
                        sel.ZhuyinToggleSettings = true;
                        break;
                    case TransferNodeKind.ChampSelectAutoChatSettings:
                        sel.ChampSelectAutoChatSettings = true;
                        break;
                    case TransferNodeKind.BathroomBreakSettings:
                        sel.BathroomBreakSettings = true;
                        break;
                    case TransferNodeKind.Theme:
                        sel.Theme = true;
                        break;
                    case TransferNodeKind.Language:
                        sel.Language = true;
                        break;
                    case TransferNodeKind.SystemBehavior:
                        sel.SystemBehavior = true;
                        break;
                }
            }
        }
        return sel;
    }

    private void UpdateConfirmButtonState()
    {
        if (ConfirmButton == null) return;
        ConfigTransferSelection sel = BuildSelection();
        bool anySelected = sel.ToModulesMask() != ConfigModules.None;
        ConfirmButton.IsEnabled = anySelected;
        ConfirmButton.Opacity = anySelected ? 1.0 : 0.45;
    }

    private void OnSelectAllClick(object sender, RoutedEventArgs e)
    {
        foreach (TransferGroupItem group in _groups)
        {
            if (group.IsEnabled && group.Children.Count > 0)
            {
                group.IsChecked = true;
            }
        }
        UpdateConfirmButtonState();
    }

    private void OnDeselectAllClick(object sender, RoutedEventArgs e)
    {
        foreach (TransferGroupItem group in _groups)
        {
            if (group.IsEnabled)
            {
                group.IsChecked = false;
            }
        }
        UpdateConfirmButtonState();
    }

    private void OnExpandAllClick(object sender, RoutedEventArgs e)
    {
        foreach (TransferGroupItem group in _groups)
        {
            if (group.CanExpand) group.IsExpanded = true;
        }
    }

    private void OnCollapseAllClick(object sender, RoutedEventArgs e)
    {
        foreach (TransferGroupItem group in _groups)
        {
            group.IsExpanded = false;
        }
    }

    private void OnConfirmClick(object sender, RoutedEventArgs e)
    {
        ConfigTransferSelection selection = BuildSelection();
        ConfigModules modules = selection.ToModulesMask();
        if (modules == ConfigModules.None) return;

        if (_isImportMode)
        {
            Selection = selection;
            SelectedModules = modules;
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
                selection,
                UpdateCheckService.GetCurrentVersionString());

            Selection = selection;
            SelectedModules = modules;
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
