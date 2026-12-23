using System.IO;
using System.Windows;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

namespace MinecraftServerLauncher.Services;

public class TrayIconService : IDisposable
{
    private readonly Forms.NotifyIcon _notifyIcon;
    private readonly Action _onRestore;
    private readonly Action _onStopAndExit;
    private bool _disposed;

    public TrayIconService(Action onRestore, Action onStopAndExit)
    {
        _onRestore = onRestore;
        _onStopAndExit = onStopAndExit;

        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Open SmeshLauncher", null, (_, _) => Application.Current.Dispatcher.Invoke(_onRestore));
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Stop All & Exit", null, (_, _) => Application.Current.Dispatcher.Invoke(_onStopAndExit));

        Drawing.Icon? icon = null;
        try
        {
            var streamInfo = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/app.ico"));
            if (streamInfo != null)
                icon = new Drawing.Icon(streamInfo.Stream);
        }
        catch { }

        _notifyIcon = new Forms.NotifyIcon
        {
            Icon = icon ?? Drawing.SystemIcons.Application,
            Text = "SmeshLauncher",
            ContextMenuStrip = menu,
            Visible = false
        };

        _notifyIcon.DoubleClick += (_, _) => Application.Current.Dispatcher.Invoke(_onRestore);
    }

    public void Show(string tooltip, bool showBalloon = false)
    {
        if (_disposed) return;
        _notifyIcon.Text = tooltip.Length > 63 ? tooltip[..63] : tooltip;
        _notifyIcon.Visible = true;
        if (showBalloon)
        {
            _notifyIcon.ShowBalloonTip(2500, "SmeshLauncher",
                "Server is still running in the background. Double-click to reopen.",
                Forms.ToolTipIcon.Info);
        }
    }

    public void Hide()
    {
        if (_disposed) return;
        _notifyIcon.Visible = false;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
    }
}
