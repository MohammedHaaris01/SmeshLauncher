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
        menu.Items.Add("Exit SmeshLauncher", null, (_, _) => Application.Current.Dispatcher.Invoke(_onStopAndExit));

        Drawing.Icon? icon = null;
        try
        {
            if (!string.IsNullOrWhiteSpace(Environment.ProcessPath))
                icon = Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath);
        }
        catch { }

        if (icon == null)
        {
            try
            {
                var streamInfo = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/app.ico"));
                if (streamInfo != null)
                {
                    using var stream = streamInfo.Stream;
                    icon = new Drawing.Icon(stream);
                }
            }
            catch { }
        }

        _notifyIcon = new Forms.NotifyIcon
        {
            Icon = icon ?? Drawing.SystemIcons.Application,
            Text = "SmeshLauncher",
            ContextMenuStrip = menu,
            Visible = false
        };

        _notifyIcon.DoubleClick += (_, _) => Application.Current.Dispatcher.Invoke(_onRestore);
        _notifyIcon.MouseClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left)
                Application.Current.Dispatcher.Invoke(_onRestore);
        };
    }

    public void Show(string tooltip, bool showBalloon = false)
    {
        if (_disposed) return;
        _notifyIcon.Text = tooltip.Length > 63 ? tooltip[..63] : tooltip;
        _notifyIcon.Visible = true;
        if (showBalloon)
        {
            _notifyIcon.ShowBalloonTip(2500, "SmeshLauncher",
                tooltip.Contains("running", StringComparison.OrdinalIgnoreCase)
                    ? "Server is still running in the background. Click the tray icon to reopen."
                    : "Minimized to the system tray. Click the tray icon to reopen.",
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
