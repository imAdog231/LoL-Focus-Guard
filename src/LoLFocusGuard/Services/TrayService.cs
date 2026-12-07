using System;
using System.Drawing;
using System.Windows.Forms;
using LoLFocusGuard.Helpers;

namespace LoLFocusGuard.Services;

public sealed class TrayService : IDisposable
{
    private readonly NotifyIcon _notifyIcon;
    private readonly ToolStripMenuItem _focusGuardItem;
    private readonly ToolStripMenuItem _autoAcceptItem;
    private readonly Icon _icon;
    private bool _disposed;

    public event Action? ShowWindowRequested;
    public event Action? ToggleFocusGuardRequested;
    public event Action? ToggleAutoAcceptRequested;
    public event Action? ExitRequested;

    public TrayService(bool isAdminMode)
    {
        _icon = IconGenerator.CreateTrayIcon();

        ContextMenuStrip menu = new()
        {
            BackColor = Color.FromArgb(22, 28, 36),
            ForeColor = Color.FromArgb(230, 237, 243),
            ShowImageMargin = true
        };

        ToolStripMenuItem showItem = new("Show LoL Focus Guard");
        showItem.Click += (_, _) => ShowWindowRequested?.Invoke();

        _focusGuardItem = new ToolStripMenuItem("Focus Guard")
        {
            CheckOnClick = false
        };
        _focusGuardItem.Click += (_, _) => ToggleFocusGuardRequested?.Invoke();

        _autoAcceptItem = new ToolStripMenuItem("Auto-Accept Match")
        {
            CheckOnClick = false
        };
        _autoAcceptItem.Click += (_, _) => ToggleAutoAcceptRequested?.Invoke();

        ToolStripMenuItem exitItem = new("Exit");
        exitItem.Click += (_, _) => ExitRequested?.Invoke();

        menu.Items.Add(showItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(_focusGuardItem);
        menu.Items.Add(_autoAcceptItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(exitItem);

        _notifyIcon = new NotifyIcon
        {
            Icon = _icon,
            Text = isAdminMode ? "LoL Focus Guard (Admin)" : "LoL Focus Guard (Standard)",
            ContextMenuStrip = menu,
            Visible = true
        };

        _notifyIcon.DoubleClick += (_, _) => ShowWindowRequested?.Invoke();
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
