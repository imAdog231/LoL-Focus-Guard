using System;
using System.Drawing;
using System.Windows.Forms;
using LoLFocusGuard.Helpers;

namespace LoLFocusGuard.Services;

public sealed class TrayService : IDisposable
{
    private readonly NotifyIcon _notifyIcon;
    private readonly ToolStripMenuItem _showItem;
    private readonly ToolStripMenuItem _focusGuardItem;
    private readonly ToolStripMenuItem _autoAcceptItem;
    private readonly ToolStripMenuItem _exitItem;
    private readonly Icon _icon;
    private readonly bool _isAdminMode;
    private bool _disposed;

    public event Action? ShowWindowRequested;
    public event Action? ToggleFocusGuardRequested;
    public event Action? ToggleAutoAcceptRequested;
    public event Action? ExitRequested;

    public TrayService(bool isAdminMode)
    {
        _isAdminMode = isAdminMode;
        _icon = IconGenerator.CreateTrayIcon();

        ContextMenuStrip menu = new()
        {
            BackColor = Color.FromArgb(22, 28, 36),
            ForeColor = Color.FromArgb(230, 237, 243),
            ShowImageMargin = true
        };

        _showItem = new ToolStripMenuItem(LocalizationService.Get("Tray_ShowWindow"));
        _showItem.Click += (_, _) => ShowWindowRequested?.Invoke();

        _focusGuardItem = new ToolStripMenuItem(LocalizationService.Get("Tray_FocusGuard"))
        {
            CheckOnClick = false
        };
        _focusGuardItem.Click += (_, _) => ToggleFocusGuardRequested?.Invoke();

        _autoAcceptItem = new ToolStripMenuItem(LocalizationService.Get("Tray_AutoAccept"))
        {
            CheckOnClick = false
        };
        _autoAcceptItem.Click += (_, _) => ToggleAutoAcceptRequested?.Invoke();

        _exitItem = new ToolStripMenuItem(LocalizationService.Get("Tray_Exit"));
        _exitItem.Click += (_, _) => ExitRequested?.Invoke();

        menu.Items.Add(_showItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(_focusGuardItem);
        menu.Items.Add(_autoAcceptItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(_exitItem);

        _notifyIcon = new NotifyIcon
        {
            Icon = _icon,
            Text = GetTrayTooltip(),
            ContextMenuStrip = menu,
            Visible = true
        };

        _notifyIcon.DoubleClick += (_, _) => ShowWindowRequested?.Invoke();
    }

    private string GetTrayTooltip()
    {
        string mode = LocalizationService.Get(_isAdminMode ? "Str_ModeAdmin" : "Str_ModeStandard");
        string full = $"LoL Focus Guard ({mode})";
        return full.Length > 63 ? full[..63] : full;
    }

    public void RefreshLocalization()
    {
        _showItem.Text = LocalizationService.Get("Tray_ShowWindow");
        _focusGuardItem.Text = LocalizationService.Get("Tray_FocusGuard");
        _autoAcceptItem.Text = LocalizationService.Get("Tray_AutoAccept");
        _exitItem.Text = LocalizationService.Get("Tray_Exit");
        _notifyIcon.Text = GetTrayTooltip();
    }

    public void UpdateMenuState(bool focusGuardEnabled, bool autoAcceptEnabled)
    {
        _focusGuardItem.Checked = focusGuardEnabled;
        _autoAcceptItem.Checked = autoAcceptEnabled;
    }

    public void ShowBalloon(string title, string text)
    {
        _notifyIcon.ShowBalloonTip(2000, title, text, ToolTipIcon.Info);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _icon.Dispose();
    }
}
