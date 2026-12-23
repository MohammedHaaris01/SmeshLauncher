using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using MinecraftServerLauncher.Models;
using MinecraftServerLauncher.Services;

namespace MinecraftServerLauncher.Views;

public partial class NewServerDialog : Window
{
    private readonly ServerJarDownloadService _downloader = new();
    private readonly string _defaultRoot;
    private CancellationTokenSource? _cts;
    private bool _loadingVersions;

    public ServerProfile? CreatedProfile { get; private set; }

    public NewServerDialog(string defaultServersRoot)
    {
        InitializeComponent();
        _defaultRoot = defaultServersRoot;
        FolderBox.Text = ProfileStore.GetUniqueServerFolder(_defaultRoot, "Survival Server");
        NameBox.TextChanged += (_, _) =>
        {
            if (IsLoaded && !string.IsNullOrWhiteSpace(NameBox.Text))
                FolderBox.Text = ProfileStore.GetUniqueServerFolder(_defaultRoot, NameBox.Text.Trim());
        };
        Loaded += async (_, _) => await LoadVersionsForSelectedAsync();
    }

    private ServerSoftware GetSelectedSoftware()
    {
        if (SoftwareBox.SelectedItem is ComboBoxItem item && item.Tag is string tag &&
            Enum.TryParse<ServerSoftware>(tag, out var sw))
        {
            return sw;
        }
        return ServerSoftware.Paper;
    }

    private async void SoftwareBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded) return;
        await LoadVersionsForSelectedAsync();
    }

    private async Task LoadVersionsForSelectedAsync()
    {
        if (_loadingVersions) return;
        _loadingVersions = true;
        try
        {
            VersionBox.ItemsSource = null;
            VersionBox.IsEnabled = false;
            CreateBtn.IsEnabled = false;

            var sw = GetSelectedSoftware();
            var versions = await _downloader.GetVersionsAsync(sw);
            VersionBox.ItemsSource = versions;
            if (versions.Count > 0)
                VersionBox.SelectedIndex = 0;
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Could not fetch versions list:\n{ex.Message}\n\nCheck your internet connection.",
                "Version Fetch Failed", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            VersionBox.IsEnabled = true;
            CreateBtn.IsEnabled = VersionBox.SelectedItem != null;
            _loadingVersions = false;
        }
    }

    private void BrowseFolder_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog
        {
            Title = "Choose Server Folder",
            InitialDirectory = Directory.Exists(_defaultRoot) ? _defaultRoot : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
        };
        if (dlg.ShowDialog() == true)
            FolderBox.Text = dlg.FolderName;
    }

    private async void Create_Click(object sender, RoutedEventArgs e)
    {
        var name = NameBox.Text.Trim();
        var folder = FolderBox.Text.Trim();
        var version = VersionBox.SelectedItem as string;

        if (string.IsNullOrWhiteSpace(name))
        {
            MessageBox.Show("Please enter a server name.", "Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (string.IsNullOrWhiteSpace(folder))
        {
            MessageBox.Show("Please choose a server folder.", "Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (string.IsNullOrWhiteSpace(version))
        {
            MessageBox.Show("Please select a Minecraft version.", "Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!int.TryParse(MinRamBox.Text, out var minRam) || minRam < 512) minRam = 2048;
        if (!int.TryParse(MaxRamBox.Text, out var maxRam) || maxRam < minRam) maxRam = Math.Max(minRam, 4096);

        var software = GetSelectedSoftware();
        CreateBtn.IsEnabled = false;
        SoftwareBox.IsEnabled = false;
        VersionBox.IsEnabled = false;
        ProgressPanel.Visibility = Visibility.Visible;
        _cts = new CancellationTokenSource();

        try
        {
            var progress = new Progress<DownloadProgress>(p =>
            {
                DownloadBar.Value = p.Percent;
                StatusText.Text = p.StatusText;
            });

            var jarPath = await _downloader.DownloadServerJarAsync(software, version, folder, progress, _cts.Token);

            if (EulaCheck.IsChecked == true)
                ServerPropertiesService.AcceptEula(folder);

            var meta = JavaDetectorService.InspectServerJar(jarPath);
            CreatedProfile = new ServerProfile
            {
                Name = name,
                ServerDirectory = folder,
                JarFileName = Path.GetFileName(jarPath),
                Software = software,
                MinecraftVersion = meta.MinecraftVersion != "Unknown" ? meta.MinecraftVersion : version,
                RequiredJavaVersion = meta.RequiredJavaVersion,
                MinMemoryMb = minRam,
                MaxMemoryMb = maxRam,
                UseAikarFlags = AikarCheck.IsChecked == true,
                NoGui = true
            };

            DialogResult = true;
            Close();
        }
        catch (OperationCanceledException)
        {
            StatusText.Text = "Cancelled.";
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to download server jar:\n{ex.Message}", "Download Failed",
                MessageBoxButton.OK, MessageBoxImage.Error);
            ProgressPanel.Visibility = Visibility.Collapsed;
        }
        finally
        {
            CreateBtn.IsEnabled = true;
            SoftwareBox.IsEnabled = true;
            VersionBox.IsEnabled = true;
            _cts?.Dispose();
            _cts = null;
        }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        _cts?.Cancel();
        DialogResult = false;
        Close();
    }
}
