using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using LoLFocusGuard.Models;
using LoLFocusGuard.Services;

namespace LoLFocusGuard.Controls;

public partial class HotkeyRecorderBox : UserControl
{
    private bool _isRecording;
    private bool _suppressSelectionChanged;
    private IReadOnlyList<string> _quickPickKeys = QuickChatService.SupportedKeys;
    private string _savedKeyText = "F9";
    private HotkeyModifiers _savedModifiers = HotkeyModifiers.None;
    private uint _savedVirtualKey = 0x78;

    public bool AllowNone { get; set; }
    public string DefaultHotkey { get; set; } = "F9";
    public string HotkeyText { get; private set; } = "F9";
    public HotkeyModifiers Modifiers { get; private set; } = HotkeyModifiers.None;
    public uint VirtualKey { get; private set; } = 0x78;

    public event Action? RecordingStarted;
    public event Action? RecordingEnded;
    public event Action? HotkeyChanged;

    public HotkeyRecorderBox()
    {
        InitializeComponent();
        QuickPickListBox.ItemsSource = QuickChatService.SupportedKeys;
        ApplyLocalizedTooltips();
        UpdateDisplay();
        LocalizationService.LanguageChanged += () => Dispatcher.BeginInvoke(() =>
        {
            ApplyLocalizedTooltips();
            UpdateDisplay();
        });
    }

    private void ApplyLocalizedTooltips()
    {
        ToolTip = LocalizationService.Get("Str_HotkeyHybridTooltip");
        ResetButton.ToolTip = LocalizationService.Get("Str_HotkeyResetTooltip");
        QuickPickButton.ToolTip = LocalizationService.Get("Str_HotkeyQuickPickTooltip");
    }

    public void SetQuickPickKeys(IReadOnlyList<string>? keys)
    {
        _quickPickKeys = keys is { Count: > 0 } ? keys : QuickChatService.SupportedKeys;
        QuickPickListBox.ItemsSource = _quickPickKeys;
    }

    public void SetHotkey(string? keyName, HotkeyModifiers modifiers = HotkeyModifiers.None, uint virtualKey = 0)
    {
        if (AllowNone && (string.IsNullOrWhiteSpace(keyName) || keyName.Trim().Equals("None", StringComparison.OrdinalIgnoreCase)) && virtualKey == 0)
        {
            Modifiers = HotkeyModifiers.None;
            VirtualKey = 0;
            HotkeyText = "None";
        }
        else if (virtualKey > 0 && !HotkeyHelper.IsForbiddenHotkey(modifiers, virtualKey))
        {
            Modifiers = modifiers;
            VirtualKey = virtualKey;
            HotkeyText = HotkeyHelper.FormatHotkey(modifiers, virtualKey);
        }
        else if (HotkeyHelper.TryParse(keyName, out HotkeyModifiers parsedMods, out uint parsedVk, out string canonical))
        {
            Modifiers = parsedMods;
            VirtualKey = parsedVk;
            HotkeyText = canonical;
        }
        else if (AllowNone && DefaultHotkey.Trim().Equals("None", StringComparison.OrdinalIgnoreCase))
        {
            Modifiers = HotkeyModifiers.None;
            VirtualKey = 0;
            HotkeyText = "None";
        }
        else if (HotkeyHelper.TryParse(DefaultHotkey, out HotkeyModifiers defMods, out uint defVk, out string defCanonical))
        {
            Modifiers = defMods;
            VirtualKey = defVk;
            HotkeyText = defCanonical;
        }
        else
        {
            Modifiers = HotkeyModifiers.None;
            VirtualKey = 0x78;
            HotkeyText = "F9";
        }

        _savedKeyText = HotkeyText;
        _savedModifiers = Modifiers;
        _savedVirtualKey = VirtualKey;
        UpdateDisplay();
    }

    private void OnRecorderAreaMouseDown(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        QuickPickPopup.IsOpen = false;
        Focus();
        Keyboard.Focus(this);
        if (!_isRecording)
        {
            BeginRecording();
        }
    }

    private void OnQuickPickToggleClick(object sender, RoutedEventArgs e)
    {
        if (_isRecording)
        {
            EndRecording(commit: false);
        }

        _suppressSelectionChanged = true;
        QuickPickListBox.SelectedItem = _quickPickKeys.Contains(HotkeyText)
            ? HotkeyText
            : null;
        _suppressSelectionChanged = false;

        QuickPickPopup.IsOpen = !QuickPickPopup.IsOpen;
    }

    private void OnQuickPickSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressSelectionChanged) return;
        if (QuickPickListBox.SelectedItem is not string chosen) return;

        QuickPickPopup.IsOpen = false;
        SetHotkey(chosen);
        HotkeyChanged?.Invoke();
    }

    private void OnResetHotkeyClick(object sender, RoutedEventArgs e)
    {
        QuickPickPopup.IsOpen = false;
        if (_isRecording)
        {
            if (AllowNone && DefaultHotkey.Trim().Equals("None", StringComparison.OrdinalIgnoreCase))
            {
                EndRecording(commit: false);
                SetHotkey("None");
                HotkeyChanged?.Invoke();
                return;
            }
            if (HotkeyHelper.TryParse(DefaultHotkey, out HotkeyModifiers defMods, out uint defVk, out string defName))
            {
                EndRecording(commit: true, defMods, defVk, defName);
                return;
            }
            EndRecording(commit: false);
        }

        SetHotkey(DefaultHotkey);
        HotkeyChanged?.Invoke();
    }

    private void BeginRecording()
    {
        _isRecording = true;
        _savedKeyText = HotkeyText;
        _savedModifiers = Modifiers;
        _savedVirtualKey = VirtualKey;

        RootBorder.SetResourceReference(Border.BackgroundProperty, "AccentSelectedBg");
        RootBorder.SetResourceReference(Border.BorderBrushProperty, "AccentTeal");
        DisplayText.SetResourceReference(TextBlock.ForegroundProperty, "AccentSelectedText");
        DisplayText.Text = LocalizationService.Get("Str_HotkeyPressKeys");

        RecordingStarted?.Invoke();
    }

    private void EndRecording(bool commit, HotkeyModifiers newMods = HotkeyModifiers.None, uint newVk = 0, string? newText = null)
    {
        if (!_isRecording) return;
        _isRecording = false;

        if (commit && newVk > 0 && !string.IsNullOrEmpty(newText))
        {
            Modifiers = newMods;
            VirtualKey = newVk;
            HotkeyText = newText;
            _savedKeyText = newText;
            _savedModifiers = newMods;
            _savedVirtualKey = newVk;
        }
        else
        {
            HotkeyText = _savedKeyText;
            Modifiers = _savedModifiers;
            VirtualKey = _savedVirtualKey;
        }

        RootBorder.SetResourceReference(Border.BackgroundProperty, "BgInput");
        RootBorder.SetResourceReference(Border.BorderBrushProperty, "BorderSubtle");
        DisplayText.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
        UpdateDisplay();

        RecordingEnded?.Invoke();
        if (commit)
        {
            HotkeyChanged?.Invoke();
        }
    }

    private void UpdateDisplay()
    {
        if (_isRecording) return;
        if (AllowNone && (string.IsNullOrWhiteSpace(HotkeyText) || HotkeyText.Equals("None", StringComparison.OrdinalIgnoreCase)))
        {
            DisplayText.Text = LocalizationService.Get("Str_None");
            return;
        }
        DisplayText.Text = string.IsNullOrWhiteSpace(HotkeyText)
            ? LocalizationService.Get("Str_HotkeyClickToRecord")
            : HotkeyText;
    }

    private static HotkeyModifiers GetCurrentModifiers()
    {
        HotkeyModifiers mods = HotkeyModifiers.None;
        ModifierKeys kb = Keyboard.Modifiers;
        if (kb.HasFlag(ModifierKeys.Control)) mods |= HotkeyModifiers.Control;
        if (kb.HasFlag(ModifierKeys.Alt)) mods |= HotkeyModifiers.Alt;
        if (kb.HasFlag(ModifierKeys.Shift)) mods |= HotkeyModifiers.Shift;
        if (kb.HasFlag(ModifierKeys.Windows) ||
            Keyboard.IsKeyDown(Key.LWin) ||
            Keyboard.IsKeyDown(Key.RWin))
        {
            mods |= HotkeyModifiers.Win;
        }
        return mods;
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (!_isRecording) return;
        e.Handled = true;

        Key key = e.Key == Key.System ? e.SystemKey : e.Key;

        if (key == Key.Escape)
        {
            EndRecording(commit: false);
            return;
        }

        HotkeyModifiers mods = GetCurrentModifiers();

        if (key == Key.Back && mods == HotkeyModifiers.None)
        {
            if (HotkeyHelper.TryParse(DefaultHotkey, out HotkeyModifiers defMods, out uint defVk, out string defName))
            {
                EndRecording(commit: true, defMods, defVk, defName);
            }
            else
            {
                EndRecording(commit: false);
            }
            return;
        }

        if (HotkeyHelper.IsModifierKey(key))
        {
            string preview = HotkeyHelper.FormatModifierPreview(mods);
            DisplayText.SetResourceReference(TextBlock.ForegroundProperty, "AccentSelectedText");
            DisplayText.Text = string.IsNullOrEmpty(preview)
                ? LocalizationService.Get("Str_HotkeyPressKeys")
                : preview;
            return;
        }

        uint vk = (uint)KeyInterop.VirtualKeyFromKey(key);
        if (HotkeyHelper.IsForbiddenHotkey(mods, vk))
        {
            DisplayText.SetResourceReference(TextBlock.ForegroundProperty, "WarnBannerTitle");
            DisplayText.Text = LocalizationService.Get("Str_HotkeyForbidden");
            return;
        }

        string formatted = HotkeyHelper.FormatHotkey(mods, vk);
        EndRecording(commit: true, mods, vk, formatted);
    }

    private void OnPreviewKeyUp(object sender, KeyEventArgs e)
    {
        if (!_isRecording) return;
        e.Handled = true;

        Key key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (HotkeyHelper.IsModifierKey(key))
        {
            HotkeyModifiers mods = GetCurrentModifiers();
            string preview = HotkeyHelper.FormatModifierPreview(mods);
            DisplayText.SetResourceReference(TextBlock.ForegroundProperty, "AccentSelectedText");
            DisplayText.Text = string.IsNullOrEmpty(preview)
                ? LocalizationService.Get("Str_HotkeyPressKeys")
                : preview;
        }
    }

    private void OnLostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (_isRecording)
        {
            EndRecording(commit: false);
        }
    }
}
