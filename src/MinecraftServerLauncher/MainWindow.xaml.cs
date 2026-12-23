using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using MinecraftServerLauncher.Models;
using MinecraftServerLauncher.Services;
using MinecraftServerLauncher.ViewModels;
using MinecraftServerLauncher.Views;

namespace MinecraftServerLauncher;

public partial class MainWindow : Window
{
    private readonly MainViewModel _vm;
    private readonly TrayIconService _tray;
    private ScrollViewer? _consoleScrollViewer;
    private bool _scrollQueued;
    private bool _forceExit;

    public MainWindow()
    {
        InitializeComponent();
        _vm = new MainViewModel();
        DataContext = _vm;

        _tray = new TrayIconService(RestoreFromTray, StopAllAndExit);

        _vm.SelectedConsoleAppended += OnSelectedConsoleAppended;
        _vm.PropertyChanged += Vm_PropertyChanged;

        SourceInitialized += MainWindow_SourceInitialized;
        Loaded += MainWindow_Loaded;
    }

    private void RestoreFromTray()
    {
        _tray.Hide();
        ShowInTaskbar = true;
        Show();
        if (WindowState == WindowState.Minimized)
            WindowState = WindowState.Normal;
        Activate();
        _vm.SetLowPowerMode(false);
    }

    private void StopAllAndExit()
    {
        _forceExit = true;
        _vm.StopAllServersGracefully();
        _tray.Dispose();
        Close();
        Application.Current.Shutdown();
    }

    // Properly constrain maximized borderless window to the monitor work area (never covers taskbar!)
    private void MainWindow_SourceInitialized(object? sender, EventArgs e)
    {
        var handle = new WindowInteropHelper(this).Handle;
        HwndSource.FromHwnd(handle)?.AddHook(WindowProc);
    }

    private IntPtr WindowProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        const int WM_GETMINMAXINFO = 0x0024;
        if (msg == WM_GETMINMAXINFO)
        {
            WmGetMinMaxInfo(hwnd, lParam);
            handled = true;
        }
        return IntPtr.Zero;
    }

    private static void WmGetMinMaxInfo(IntPtr hwnd, IntPtr lParam)
    {
        var mmi = Marshal.PtrToStructure<MINMAXINFO>(lParam);
        const int MONITOR_DEFAULTTONEAREST = 0x00000002;
        var monitor = MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);

        if (monitor != IntPtr.Zero)
        {
            var monitorInfo = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
            if (GetMonitorInfo(monitor, ref monitorInfo))
            {
                var rcWorkArea = monitorInfo.rcWork;
                var rcMonitorArea = monitorInfo.rcMonitor;
                mmi.ptMaxPosition.x = Math.Abs(rcWorkArea.left - rcMonitorArea.left);
                mmi.ptMaxPosition.y = Math.Abs(rcWorkArea.top - rcMonitorArea.top);
                mmi.ptMaxSize.x = Math.Abs(rcWorkArea.right - rcWorkArea.left);
                mmi.ptMaxSize.y = Math.Abs(rcWorkArea.bottom - rcWorkArea.top);
            }
        }

        Marshal.StructureToPtr(mmi, lParam, true);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int x; public int y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MINMAXINFO
    {
        public POINT ptReserved;
        public POINT ptMaxSize;
        public POINT ptMaxPosition;
        public POINT ptMinTrackSize;
        public POINT ptMaxTrackSize;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int left; public int top; public int right; public int bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr handle, int flags);

    [DllImport("user32.dll")]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        if (_vm.NeedsOnboarding)
            ShowOnboarding();
    }

    private void ShowOnboarding()
    {
        var wizard = new OnboardingWindow(_vm.Settings.DefaultServersRoot) { Owner = this };
        wizard.ShowDialog();
        _vm.CompleteOnboarding(wizard.ChosenWorkspaceRoot, wizard.CreatedProfile);
    }

    private void OpenWizard_Click(object sender, RoutedEventArgs e) => ShowOnboarding();

    private void NavTab_Checked(object sender, RoutedEventArgs e)
    {
        if (_vm == null || sender is not RadioButton rb || rb.Tag is not string section)
            return;
        _vm.ActiveSection = section;
    }

    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void ThemeButton_Click(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu
        {
            PlacementTarget = ThemeBtn,
            Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom
        };

        foreach (var theme in _vm.AvailableThemes)
        {
            bool active = theme.Id.Equals(_vm.SelectedThemeId, StringComparison.OrdinalIgnoreCase);
            var swatch = new System.Windows.Shapes.Ellipse
            {
                Width = 12,
                Height = 12,
                Fill = theme.SwatchBrush,
                Stroke = active ? Brushes.White : Brushes.Transparent,
                StrokeThickness = 1.5
            };

            var item = new MenuItem
            {
                Header = active ? $"{theme.DisplayName}  ✓" : theme.DisplayName,
                Icon = swatch
            };
            var themeId = theme.Id;
            item.Click += (_, _) => _vm.SelectedThemeId = themeId;
            menu.Items.Add(item);
        }

        menu.IsOpen = true;
    }

    private void MaximizeRestore_Click(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void Window_StateChanged(object sender, EventArgs e)
    {
        bool maximized = WindowState == WindowState.Maximized;
        MaxRestoreBtn.Content = maximized ? "\uE923" : "\uE922";
        OuterFrame.BorderThickness = maximized ? new Thickness(0) : new Thickness(1);
        _vm.SetLowPowerMode(WindowState == WindowState.Minimized);
    }

    private void Vm_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.SelectedServer))
            QueueScrollToBottom();
    }

    private void OnSelectedConsoleAppended() => QueueScrollToBottom();

    private void QueueScrollToBottom()
    {
        if (_scrollQueued) return;
        _scrollQueued = true;

        Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
        {
            _scrollQueued = false;
            try
            {
                _consoleScrollViewer ??= FindVisualChild<ScrollViewer>(ConsoleListBox);
                _consoleScrollViewer?.ScrollToEnd();
            }
            catch
            {
                // Ignore transient layout state while virtualizing
            }
        });
    }

    private static T? FindVisualChild<T>(DependencyObject parent) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T match) return match;
            var nested = FindVisualChild<T>(child);
            if (nested != null) return nested;
        }
        return null;
    }

    private void CommandInputBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            if (_vm.SendConsoleCommand.CanExecute(null))
                _vm.SendConsoleCommand.Execute(null);
            e.Handled = true;
        }
        else if (e.Key == Key.Up)
        {
            _vm.NavigateHistory(-1);
            CommandInputBox.CaretIndex = CommandInputBox.Text.Length;
            e.Handled = true;
        }
        else if (e.Key == Key.Down)
        {
            _vm.NavigateHistory(1);
            CommandInputBox.CaretIndex = CommandInputBox.Text.Length;
            e.Handled = true;
        }
    }

    private void NewServer_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new NewServerDialog(_vm.Settings.DefaultServersRoot) { Owner = this };
        if (dlg.ShowDialog() == true && dlg.CreatedProfile != null)
            _vm.AddProfile(dlg.CreatedProfile);
    }

    private void ImportJar_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Title = "Import Existing Minecraft Server JAR",
            Filter = "Java Archive (*.jar)|*.jar"
        };
        if (dlg.ShowDialog() != true) return;

        var jarPath = dlg.FileName;
        var dir = Path.GetDirectoryName(jarPath) ?? Environment.CurrentDirectory;
        var fileName = Path.GetFileName(jarPath);
        var meta = JavaDetectorService.InspectServerJar(jarPath);

        var profile = new ServerProfile
        {
            Name = meta.Software == ServerSoftware.Custom
                ? Path.GetFileNameWithoutExtension(jarPath)
                : $"{meta.Software} {meta.MinecraftVersion}",
            ServerDirectory = dir,
            JarFileName = fileName,
            Software = meta.Software,
            MinecraftVersion = meta.MinecraftVersion,
            RequiredJavaVersion = meta.RequiredJavaVersion
        };

        _vm.AddProfile(profile);
    }

    private void Window_Closing(object sender, CancelEventArgs e)
    {
        if (_forceExit)
        {
            _tray.Dispose();
            return;
        }

        if (_vm.MinimizeToTrayWhenRunning)
        {
            e.Cancel = true;
            var tooltip = _vm.HasAnyRunningServer
                ? $"SmeshLauncher — {_vm.SelectedServer?.Name ?? "Server"} running"
                : "SmeshLauncher";

            Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
            {
                Hide();
                ShowInTaskbar = false;
                _vm.SetLowPowerMode(true);
                _tray.Show(tooltip, showBalloon: true);
            });
            return;
        }

        _vm.ShutdownAllCheck(e);
        if (!e.Cancel)
            _tray.Dispose();
    }
}
