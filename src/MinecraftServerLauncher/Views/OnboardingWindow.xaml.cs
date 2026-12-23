using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using MinecraftServerLauncher.Models;
using MinecraftServerLauncher.Services;

namespace MinecraftServerLauncher.Views;

public partial class OnboardingWindow : Window
{
    private readonly JavaDetectorService _javaDetector = new();
    private readonly JavaInstallerService _javaInstaller = new();
    private readonly ServerJarDownloadService _downloader = new();
    private int _step = 1;
    private bool _versionsLoaded;

    public string ChosenWorkspaceRoot { get; private set; }
    public ServerProfile? CreatedProfile { get; private set; }

    public OnboardingWindow(string initialWorkspaceRoot)
    {
        InitializeComponent();
        ChosenWorkspaceRoot = initialWorkspaceRoot;
        WorkspaceFolderBox.Text = initialWorkspaceRoot;
        WorkspaceFolderBox.TextChanged += (_, _) => UpdateFolderPreview();
        UpdateFolderPreview();

        Loaded += async (_, _) => await ScanJavaAsync();
    }

    private void UpdateFolderPreview()
    {
        var root = WorkspaceFolderBox.Text.Trim();
        FolderPreviewText.Text = string.IsNullOrWhiteSpace(root)
            ? ""
            : $"Example: {Path.Combine(root, "Survival-Server")}\\";
    }

    private async Task ScanJavaAsync()
    {
        JavaStatusText.Text = "Scanning installed Java runtimes...";
        InstallJavaBtn.Visibility = Visibility.Collapsed;

        var list = await _javaDetector.DetectInstallationsAsync();
        var java25 = list.FirstOrDefault(j => j.MajorVersion >= 25);

        if (java25 != null)
        {
            JavaStatusText.Text = $"✓ Ready! Found Java {java25.MajorVersion} ({java25.VersionString}) — {java25.Vendor}";
            JavaStatusText.Foreground = (Brush)FindResource("AccentGreen");
            InstallJavaBtn.Visibility = Visibility.Collapsed;
        }
        else if (list.Count > 0)
        {
            var highest = list.First();
            JavaStatusText.Text = $"Found Java {highest.MajorVersion}, but modern Paper/Vanilla servers (26.x) need Java 25.";
            JavaStatusText.Foreground = (Brush)FindResource("AccentAmber");
            InstallJavaBtn.Visibility = Visibility.Visible;
        }
        else
        {
            JavaStatusText.Text = "No Java runtime found. Click 'Install Java 25' to download Eclipse Temurin automatically.";
            JavaStatusText.Foreground = (Brush)FindResource("AccentAmber");
            InstallJavaBtn.Visibility = Visibility.Visible;
        }
    }

    private async void RecheckJava_Click(object sender, RoutedEventArgs e) => await ScanJavaAsync();

    private async void InstallJava25_Click(object sender, RoutedEventArgs e)
    {
        InstallJavaBtn.IsEnabled = false;
        NextBtn.IsEnabled = false;
        JavaProgressPanel.Visibility = Visibility.Visible;

        try
        {
            var progress = new Progress<DownloadProgress>(p =>
            {
                JavaProgressBar.Value = p.Percent;
                JavaProgressLabel.Text = p.StatusText;
            });
            await _javaInstaller.InstallTemurinAsync(25, progress);
            await ScanJavaAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Could not install Java 25:\n{ex.Message}", "Java Install Failed",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            JavaProgressPanel.Visibility = Visibility.Collapsed;
            InstallJavaBtn.IsEnabled = true;
            NextBtn.IsEnabled = true;
        }
    }

    private void BrowseWorkspace_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog
        {
            Title = "Choose Servers Workspace Folder",
            InitialDirectory = Directory.Exists(WorkspaceFolderBox.Text)
                ? WorkspaceFolderBox.Text
                : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
        };
        if (dlg.ShowDialog() == true)
            WorkspaceFolderBox.Text = dlg.FolderName;
    }

    private void ModeRadio_Changed(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded) return;
        bool dl = ModeDownloadRadio.IsChecked == true;
        DownloadModeCard.Visibility = dl ? Visibility.Visible : Visibility.Collapsed;
        ImportModeCard.Visibility = dl ? Visibility.Collapsed : Visibility.Visible;
    }

    private async void SoftwareBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || _step != 2) return;
        await LoadVersionsAsync();
    }

    private async Task LoadVersionsAsync()
    {
        try
        {
            VersionBox.ItemsSource = null;
            VersionBox.IsEnabled = false;
            var sw = GetSelectedSoftware();
            var versions = await _downloader.GetVersionsAsync(sw);
            VersionBox.ItemsSource = versions;
            if (versions.Count > 0) VersionBox.SelectedIndex = 0;
            _versionsLoaded = true;
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Could not fetch versions:\n{ex.Message}", "Offline?",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            VersionBox.IsEnabled = true;
        }
    }

    private ServerSoftware GetSelectedSoftware()
    {
        if (SoftwareBox.SelectedItem is ComboBoxItem item && item.Tag is string tag &&
            Enum.TryParse<ServerSoftware>(tag, out var sw))
            return sw;
        return ServerSoftware.Paper;
    }

    private void BrowseImportJar_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Title = "Select Existing Server JAR",
            Filter = "Java Archive (*.jar)|*.jar"
        };
        if (dlg.ShowDialog() != true) return;
        ImportJarBox.Text = dlg.FileName;
        var meta = JavaDetectorService.InspectServerJar(dlg.FileName);
        ImportNameBox.Text = meta.Software == ServerSoftware.Custom
            ? Path.GetFileNameWithoutExtension(dlg.FileName)
            : $"{meta.Software} {meta.MinecraftVersion}";
    }

    private async void Next_Click(object sender, RoutedEventArgs e)
    {
        if (_step == 1)
        {
            var root = WorkspaceFolderBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(root))
            {
                MessageBox.Show("Please pick a workspace folder.", "SmeshLauncher",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            ChosenWorkspaceRoot = root;
            Directory.CreateDirectory(root);
            ShowStep(2);
            if (!_versionsLoaded)
                await LoadVersionsAsync();
        }
        else if (_step == 2)
        {
            ShowStep(3);
        }
        else if (_step == 3)
        {
            await FinishWizardAsync();
        }
    }

    private void Back_Click(object sender, RoutedEventArgs e)
    {
        if (_step > 1) ShowStep(_step - 1);
    }

    private void ShowStep(int step)
    {
        _step = step;
        Step1Panel.Visibility = step == 1 ? Visibility.Visible : Visibility.Collapsed;
        Step2Panel.Visibility = step == 2 ? Visibility.Visible : Visibility.Collapsed;
        Step3Panel.Visibility = step == 3 ? Visibility.Visible : Visibility.Collapsed;

        BackBtn.Visibility = step > 1 ? Visibility.Visible : Visibility.Collapsed;
        NextBtn.Content = step == 3 ? "Finish & Launch ✓" : "Next →";

        UpdateStepBadge(Step1Badge, Step1Label, null, step >= 1, step == 1);
        UpdateStepBadge(Step2Badge, Step2Label, Step2Num, step >= 2, step == 2);
        UpdateStepBadge(Step3Badge, Step3Label, Step3Num, step >= 3, step == 3);
    }

    private void UpdateStepBadge(Border badge, TextBlock label, TextBlock? num, bool reached, bool active)
    {
        badge.Background = reached
            ? (Brush)FindResource("AccentGreen")
            : new SolidColorBrush(Color.FromRgb(37, 44, 59));
        label.Foreground = active
            ? (Brush)FindResource("TextPrimary")
            : (Brush)FindResource("TextMuted");
        if (num != null)
            num.Foreground = reached
                ? new SolidColorBrush(Color.FromRgb(6, 33, 16))
                : (Brush)FindResource("TextMuted");
    }

    private async Task FinishWizardAsync()
    {
        NextBtn.IsEnabled = false;
        BackBtn.IsEnabled = false;

        try
        {
            if (ModeDownloadRadio.IsChecked == true)
            {
                var name = NewServerNameBox.Text.Trim();
                if (string.IsNullOrWhiteSpace(name)) name = "Survival Server";
                var version = VersionBox.SelectedItem as string;
                if (string.IsNullOrWhiteSpace(version))
                {
                    MessageBox.Show("Please go back and select a Minecraft version (or import a jar).",
                        "SmeshLauncher", MessageBoxButton.OK, MessageBoxImage.Warning);
                    ShowStep(2);
                    return;
                }

                if (!int.TryParse(NewServerRamBox.Text, out var maxRam) || maxRam < 1024)
                    maxRam = 4096;

                var serverDir = ProfileStore.GetUniqueServerFolder(ChosenWorkspaceRoot, name);
                ShowStep(2);
                DownloadProgressPanel.Visibility = Visibility.Visible;
                var progress = new Progress<DownloadProgress>(p =>
                {
                    DownloadBar.Value = p.Percent;
                    DownloadStatusText.Text = p.StatusText;
                });

                var sw = GetSelectedSoftware();
                var jarPath = await _downloader.DownloadServerJarAsync(sw, version, serverDir, progress);
                var meta = JavaDetectorService.InspectServerJar(jarPath);

                CreatedProfile = new ServerProfile
                {
                    Name = name,
                    ServerDirectory = serverDir,
                    JarFileName = Path.GetFileName(jarPath),
                    Software = sw,
                    MinecraftVersion = meta.MinecraftVersion != "Unknown" ? meta.MinecraftVersion : version,
                    RequiredJavaVersion = meta.RequiredJavaVersion,
                    MinMemoryMb = Math.Min(maxRam, 2048),
                    MaxMemoryMb = maxRam,
                    UseAikarFlags = true,
                    NoGui = true
                };
            }
            else
            {
                var srcJar = ImportJarBox.Text.Trim();
                if (string.IsNullOrWhiteSpace(srcJar) || !File.Exists(srcJar))
                {
                    MessageBox.Show("Please go back and select a valid server .jar file.",
                        "SmeshLauncher", MessageBoxButton.OK, MessageBoxImage.Warning);
                    ShowStep(2);
                    return;
                }

                var meta = JavaDetectorService.InspectServerJar(srcJar);
                var name = string.IsNullOrWhiteSpace(ImportNameBox.Text)
                    ? Path.GetFileNameWithoutExtension(srcJar)
                    : ImportNameBox.Text.Trim();

                string serverDir;
                string jarFileName = Path.GetFileName(srcJar);

                if (CopyIntoWorkspaceCheck.IsChecked == true)
                {
                    serverDir = ProfileStore.GetUniqueServerFolder(ChosenWorkspaceRoot, name);
                    Directory.CreateDirectory(serverDir);
                    var destJar = Path.Combine(serverDir, jarFileName);
                    File.Copy(srcJar, destJar, overwrite: true);
                }
                else
                {
                    serverDir = Path.GetDirectoryName(srcJar) ?? ChosenWorkspaceRoot;
                }

                CreatedProfile = new ServerProfile
                {
                    Name = name,
                    ServerDirectory = serverDir,
                    JarFileName = jarFileName,
                    Software = meta.Software,
                    MinecraftVersion = meta.MinecraftVersion,
                    RequiredJavaVersion = meta.RequiredJavaVersion,
                    MinMemoryMb = 2048,
                    MaxMemoryMb = 4096,
                    UseAikarFlags = true,
                    NoGui = true
                };
            }

            // Apply Step 3 Quick Settings
            if (EulaToggle.IsChecked == true)
                ServerPropertiesService.AcceptEula(CreatedProfile.ServerDirectory);

            var gm = (QuickGamemodeBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "survival";
            var diff = (QuickDifficultyBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "normal";
            var maxPlayers = int.TryParse(QuickMaxPlayersBox.Text, out var mp) && mp > 0 ? mp.ToString() : "20";

            ServerPropertiesService.Save(CreatedProfile.ServerDirectory, new Dictionary<string, string>
            {
                ["online-mode"] = CrackedToggle.IsChecked == true ? "false" : "true",
                ["gamemode"] = gm,
                ["difficulty"] = diff,
                ["max-players"] = maxPlayers
            });

            DialogResult = true;
            Close();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Setup failed:\n{ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            NextBtn.IsEnabled = true;
            BackBtn.IsEnabled = true;
        }
    }

    private void Skip_Click(object sender, RoutedEventArgs e)
    {
        ChosenWorkspaceRoot = string.IsNullOrWhiteSpace(WorkspaceFolderBox.Text)
            ? ChosenWorkspaceRoot
            : WorkspaceFolderBox.Text.Trim();
        DialogResult = false;
        Close();
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
