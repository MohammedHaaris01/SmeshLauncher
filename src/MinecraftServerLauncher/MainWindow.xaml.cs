using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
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
    private ScrollViewer? _consoleScrollViewer;
    private bool _scrollQueued;

    public MainWindow()
    {
        InitializeComponent();
        _vm = new MainViewModel();
        DataContext = _vm;

        _vm.SelectedConsoleAppended += OnSelectedConsoleAppended;
        _vm.PropertyChanged += Vm_PropertyChanged;
    }

    private void Vm_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.SelectedServer))
        {
            QueueScrollToBottom();
        }
    }

    private void OnSelectedConsoleAppended()
    {
        if (_vm.AutoScrollConsole)
            QueueScrollToBottom();
    }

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
                // Ignore transient layout state while virtualizing console
            }
        });
    }

    private static T? FindVisualChild<T>(DependencyObject parent) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T match)
                return match;
            var nested = FindVisualChild<T>(child);
            if (nested != null)
                return nested;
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
        var dlg = new NewServerDialog(_vm.Settings.DefaultServersRoot)
        {
            Owner = this
        };
        if (dlg.ShowDialog() == true && dlg.CreatedProfile != null)
        {
            _vm.AddProfile(dlg.CreatedProfile);
        }
    }

    private void ImportJar_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Title = "Import Existing Minecraft Server JAR",
            Filter = "Java Archive (*.jar)|*.jar"
        };
        if (dlg.ShowDialog() != true)
            return;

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

    private void RemoveProfileBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_vm.DeleteProfileCommand.CanExecute(null))
            _vm.DeleteProfileCommand.Execute(null);
    }

    private void Window_Closing(object sender, CancelEventArgs e)
    {
        _vm.ShutdownAllCheck(e);
    }
}
