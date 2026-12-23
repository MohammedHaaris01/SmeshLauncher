using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using MinecraftServerLauncher.Models;

namespace MinecraftServerLauncher.Services;

public class ServerProcessService
{
    private Process? _process;
    private DateTime? _startedAt;
    private bool _stopRequested;
    private TimeSpan _lastCpuTime = TimeSpan.Zero;
    private DateTime _lastCpuSample = DateTime.UtcNow;
    private DateTime _lastSilentTpsPoll = DateTime.MinValue;
    private readonly object _lock = new();

    public string ProfileId { get; }
    public ServerState State { get; private set; } = ServerState.Offline;
    public HashSet<string> OnlinePlayers { get; } = new(StringComparer.OrdinalIgnoreCase);
    public DateTime? StartedAt => _startedAt;
    public int? ProcessId => _process is { HasExited: false } ? _process.Id : null;
    public bool IsRunning => _process is { HasExited: false };

    public event Action<ConsoleLine>? OutputReceived;
    public event Action<ServerState>? StateChanged;
    public event Action? OnlinePlayersChanged;
    public event Action<double, double, double>? TpsUpdated;

    private static readonly Regex JoinRegex = new(@"(?:\]:\s+|\s)([A-Za-z0-9_]{1,16})\s+joined the game", RegexOptions.Compiled);
    private static readonly Regex LoginRegex = new(@"([A-Za-z0-9_]{1,16})\[/[^\]]+\]\s+logged in with entity id", RegexOptions.Compiled);
    private static readonly Regex LeaveRegex = new(@"(?:\]:\s+|\s)([A-Za-z0-9_]{1,16})\s+(?:left the game|lost connection:)", RegexOptions.Compiled);
    private static readonly Regex ListRegex = new(@"players online:\s*(.*)$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex TpsRegex = new(@"TPS from last 1m,\s*5m,\s*15m:\s*\*?([0-9.]+),\s*\*?([0-9.]+),\s*\*?([0-9.]+)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex DoneRegex = new(@"Done\s*\([0-9.,]+s\)!", RegexOptions.Compiled);
    private static readonly Regex StoppingRegex = new(@"Stopping server", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex AnsiRegex = new(@"\x1B\[[0-?]*[ -/]*[@-~]", RegexOptions.Compiled);

    public ServerProcessService(string profileId)
    {
        ProfileId = profileId;
    }

    public bool Start(ServerProfile profile, string javaExecutable)
    {
        lock (_lock)
        {
            if (IsRunning)
                return false;

            if (!File.Exists(javaExecutable))
            {
                EmitSystem($"Java executable not found: {javaExecutable}", ConsoleLineLevel.Error);
                return false;
            }

            if (!File.Exists(profile.JarFullPath))
            {
                EmitSystem($"Server jar not found: {profile.JarFullPath}", ConsoleLineLevel.Error);
                return false;
            }

            Directory.CreateDirectory(profile.ServerDirectory);
            _stopRequested = false;
            OnlinePlayers.Clear();
            OnlinePlayersChanged?.Invoke();

            var javaInfo = new JavaDetectorService().InspectJavaExecutable(javaExecutable);
            var args = AikarFlagsPreset.BuildLaunchArguments(profile, javaInfo?.MajorVersion ?? 25);
            var psi = new ProcessStartInfo
            {
                FileName = javaExecutable,
                Arguments = args,
                WorkingDirectory = profile.ServerDirectory,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                RedirectStandardInput = true,
                CreateNoWindow = true
            };

            try
            {
                EmitSystem($"Starting server: \"{javaExecutable}\" {args}", ConsoleLineLevel.System);

                var process = new Process
                {
                    StartInfo = psi,
                    EnableRaisingEvents = true
                };

                process.OutputDataReceived += (_, e) =>
                {
                    if (e.Data != null) HandleLine(e.Data, isErrorStream: false);
                };
                process.ErrorDataReceived += (_, e) =>
                {
                    if (e.Data != null) HandleLine(e.Data, isErrorStream: true);
                };
                process.Exited += (_, _) => HandleExited(process);

                if (!process.Start())
                {
                    EmitSystem("Failed to start the Java process.", ConsoleLineLevel.Error);
                    return false;
                }

                _process = process;
                _startedAt = DateTime.UtcNow;
                _lastCpuTime = TimeSpan.Zero;
                _lastCpuSample = DateTime.UtcNow;

                process.BeginOutputReadLine();
                process.BeginErrorReadLine();

                SetState(ServerState.Starting);
                return true;
            }
            catch (Exception ex)
            {
                EmitSystem($"Error starting server: {ex.Message}", ConsoleLineLevel.Error);
                SetState(ServerState.Offline);
                return false;
            }
        }
    }

    public bool SendCommand(string command, bool echo = true)
    {
        if (string.IsNullOrWhiteSpace(command))
            return false;

        lock (_lock)
        {
            if (_process == null || _process.HasExited)
                return false;

            try
            {
                var trimmed = command.Trim();
                if (trimmed.Equals("stop", StringComparison.OrdinalIgnoreCase))
                {
                    _stopRequested = true;
                    SetState(ServerState.Stopping);
                }

                _process.StandardInput.WriteLine(trimmed);
                _process.StandardInput.Flush();

                if (echo)
                {
                    OutputReceived?.Invoke(new ConsoleLine
                    {
                        Timestamp = DateTime.Now,
                        Text = $"> {trimmed}",
                        Level = ConsoleLineLevel.Command
                    });
                }

                return true;
            }
            catch (Exception ex)
            {
                EmitSystem($"Failed to send command: {ex.Message}", ConsoleLineLevel.Error);
                return false;
            }
        }
    }

    public void StopGracefully()
    {
        if (!IsRunning) return;
        _stopRequested = true;
        SetState(ServerState.Stopping);
        EmitSystem("Sending graceful stop command...", ConsoleLineLevel.System);
        SendCommand("stop", echo: false);
    }

    public void ForceKill()
    {
        lock (_lock)
        {
            _stopRequested = true;
            if (_process == null || _process.HasExited)
            {
                SetState(ServerState.Offline);
                return;
            }

            try
            {
                EmitSystem("Force killing server process...", ConsoleLineLevel.Warn);
                _process.Kill(entireProcessTree: true);
            }
            catch (Exception ex)
            {
                EmitSystem($"Failed to kill process: {ex.Message}", ConsoleLineLevel.Error);
            }
        }
    }

    public (double MemoryMb, double CpuPercent) SampleMetrics()
    {
        lock (_lock)
        {
            if (_process == null || _process.HasExited)
                return (0, 0);

            try
            {
                _process.Refresh();
                double memMb = _process.WorkingSet64 / (1024.0 * 1024.0);

                var now = DateTime.UtcNow;
                var totalCpu = _process.TotalProcessorTime;
                var elapsedMs = (now - _lastCpuSample).TotalMilliseconds;
                double cpuPct = 0;

                if (elapsedMs > 200)
                {
                    var cpuUsedMs = (totalCpu - _lastCpuTime).TotalMilliseconds;
                    cpuPct = Math.Clamp(cpuUsedMs / (Environment.ProcessorCount * elapsedMs) * 100.0, 0, 100);
                    _lastCpuTime = totalCpu;
                    _lastCpuSample = now;
                }

                return (memMb, cpuPct);
            }
            catch
            {
                return (0, 0);
            }
        }
    }

    public void RequestSilentTps()
    {
        if (State != ServerState.Online) return;
        _lastSilentTpsPoll = DateTime.UtcNow;
        SendCommand("tps", echo: false);
    }

    private void HandleLine(string rawLine, bool isErrorStream)
    {
        var line = AnsiRegex.Replace(rawLine, string.Empty);

        // Parse Paper/Spigot TPS response and hide silent background polls from console
        var tpsMatch = TpsRegex.Match(line);
        if (tpsMatch.Success &&
            double.TryParse(tpsMatch.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture, out var t1) &&
            double.TryParse(tpsMatch.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture, out var t5) &&
            double.TryParse(tpsMatch.Groups[3].Value, System.Globalization.CultureInfo.InvariantCulture, out var t15))
        {
            TpsUpdated?.Invoke(t1, t5, t15);
            if ((DateTime.UtcNow - _lastSilentTpsPoll).TotalSeconds < 4)
                return;
        }

        var level = DetectLevel(line, isErrorStream);

        OutputReceived?.Invoke(new ConsoleLine
        {
            Timestamp = DateTime.Now,
            Text = line,
            Level = level
        });

        // State transitions
        if (State == ServerState.Starting && DoneRegex.IsMatch(line))
        {
            SetState(ServerState.Online);
        }
        else if (State == ServerState.Online && StoppingRegex.IsMatch(line))
        {
            SetState(ServerState.Stopping);
        }

        // Track online players (standard join, Paper entity login, leave, lost connection, /list)
        var joinMatch = JoinRegex.Match(line);
        if (joinMatch.Success)
        {
            lock (OnlinePlayers) OnlinePlayers.Add(joinMatch.Groups[1].Value);
            OnlinePlayersChanged?.Invoke();
            return;
        }

        var loginMatch = LoginRegex.Match(line);
        if (loginMatch.Success)
        {
            lock (OnlinePlayers) OnlinePlayers.Add(loginMatch.Groups[1].Value);
            OnlinePlayersChanged?.Invoke();
            return;
        }

        var leaveMatch = LeaveRegex.Match(line);
        if (leaveMatch.Success)
        {
            lock (OnlinePlayers) OnlinePlayers.Remove(leaveMatch.Groups[1].Value);
            OnlinePlayersChanged?.Invoke();
            return;
        }

        var listMatch = ListRegex.Match(line);
        if (listMatch.Success)
        {
            var namesPart = listMatch.Groups[1].Value.Trim();
            lock (OnlinePlayers)
            {
                OnlinePlayers.Clear();
                if (!string.IsNullOrWhiteSpace(namesPart))
                {
                    foreach (var n in namesPart.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                    {
                        var cleanName = n.Contains(':') ? n.Split(':')[^1].Trim() : n;
                        if (Regex.IsMatch(cleanName, @"^[A-Za-z0-9_]{1,16}$"))
                            OnlinePlayers.Add(cleanName);
                    }
                }
            }
            OnlinePlayersChanged?.Invoke();
        }
    }

    private void HandleExited(Process exitedProcess)
    {
        int exitCode = -1;
        try { exitCode = exitedProcess.ExitCode; } catch { }

        bool wasStopRequested;
        lock (_lock)
        {
            wasStopRequested = _stopRequested;
            if (_process == exitedProcess)
            {
                _process.Dispose();
                _process = null;
            }
            _startedAt = null;
        }

        lock (OnlinePlayers) OnlinePlayers.Clear();
        OnlinePlayersChanged?.Invoke();

        if (!wasStopRequested && exitCode != 0)
        {
            EmitSystem($"Server exited unexpectedly (exit code {exitCode}).", ConsoleLineLevel.Error);
            SetState(ServerState.Crashed);
        }
        else
        {
            EmitSystem($"Server stopped (exit code {exitCode}).", ConsoleLineLevel.System);
            SetState(ServerState.Offline);
        }
    }

    private static ConsoleLineLevel DetectLevel(string line, bool isErrorStream)
    {
        if (isErrorStream ||
            line.Contains("/ERROR]", StringComparison.OrdinalIgnoreCase) ||
            line.Contains("ERROR]", StringComparison.OrdinalIgnoreCase) ||
            line.Contains("FATAL", StringComparison.OrdinalIgnoreCase) ||
            line.Contains("Exception:", StringComparison.OrdinalIgnoreCase) ||
            line.Contains("UnsupportedClassVersionError", StringComparison.OrdinalIgnoreCase))
        {
            return ConsoleLineLevel.Error;
        }

        if (line.Contains("/WARN]", StringComparison.OrdinalIgnoreCase) ||
            line.Contains("WARN]", StringComparison.OrdinalIgnoreCase) ||
            line.Contains("WARNING", StringComparison.OrdinalIgnoreCase))
        {
            return ConsoleLineLevel.Warn;
        }

        if (DoneRegex.IsMatch(line))
        {
            return ConsoleLineLevel.Success;
        }

        return ConsoleLineLevel.Info;
    }

    private void SetState(ServerState newState)
    {
        if (State == newState) return;
        State = newState;
        StateChanged?.Invoke(newState);
    }

    private void EmitSystem(string text, ConsoleLineLevel level)
    {
        OutputReceived?.Invoke(new ConsoleLine
        {
            Timestamp = DateTime.Now,
            Text = text,
            Level = level
        });
    }
}
