using System.Collections.Specialized;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Input;
using Microsoft.Win32;
using MinecraftServerLauncher.Models;
using MinecraftServerLauncher.Services;
using MinecraftServerLauncher.ViewModels;
using MinecraftServerLauncher.Views;

namespace MinecraftServerLauncher;

public partial class MainWindow : Window
{
    private readonly MainViewModel _vm;
    private INotifyCollectionChanged? _currentConsoleCollection;

    public MainWindow()
    {
        InitializeComponent();
        _vm = new MainViewModel();
        DataContext = _vm;

        _vm.PropertyChanged += Vm_PropertyChanged;
        HookConsoleCollection(_vm.SelectedServer);
    }

    private void Vm_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.SelectedServer))
        {
            HookConsoleCollection(_vm.SelectedServer);
        }
    }

    private void HookConsoleCollection(ServerProfileItemViewModel? server)
    {
        if (_currentConsoleCollection != null)
            _currentConsoleCollection.CollectionChanged -= ConsoleLines_CollectionChanged;

        _currentConsoleCollection = server?.ConsoleLines;
        if (_currentConsoleCollection != null)
            _currentConsoleCollection.CollectionChanged += ConsoleLines_CollectionChanged;
    }

    private void ConsoleLines_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (!_vm.AutoScrollConsole || e.Action != NotifyCollectionChangedAction.Add)
            return;

        if (ConsoleListBox.Items.Count > 0)
        {
            ConsoleListBox.ScrollIntoView(ConsoleListBox.Items[^1]);
        }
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
