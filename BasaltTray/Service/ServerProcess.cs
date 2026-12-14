using System.Diagnostics;
using System.Text;
using BasaltTray.Interop;

namespace BasaltTray.Service;

/// <summary>One run of <c>basalt serve</c>: start, log capture and shutdown of the whole process tree.</summary>
public class ServerProcess : IDisposable
{
    private static readonly TimeSpan InterruptTimeout = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan ForcedInterruptTimeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(200);

    private readonly Lock _logLock = new();
    private readonly ProcessJob _job = new();
    private readonly StreamWriter _log;
    private readonly Process _process;

    public ServerProcess(BasaltInstallation installation)
    {
        var stream = new FileStream(installation.LogPath, FileMode.Create, FileAccess.Write, FileShare.ReadWrite);
        _log = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true };

        var start = new ProcessStartInfo(installation.ExecutablePath)
        {
            WorkingDirectory = installation.Root,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        start.ArgumentList.Add("serve");
        start.ArgumentList.Add("--config");
        start.ArgumentList.Add(installation.ConfigPath);
        if (installation.VenvPythonPath is { } python)
        {
            start.ArgumentList.Add("--python");
            start.ArgumentList.Add(python);
        }
        start.Environment["PYTHONUNBUFFERED"] = "1";
        start.Environment["PYTHONIOENCODING"] = "utf-8";

        _process = new Process { StartInfo = start };
        _process.OutputDataReceived += (_, e) => Write(e.Data);
        _process.ErrorDataReceived += (_, e) => Write(e.Data);

        ConsoleSignal.EnableForChildren();
        _process.Start();
        _process.BeginOutputReadLine();
        _process.BeginErrorReadLine();
    }

    /// <summary>The longest time <see cref="Stop"/> takes.</summary>
    public static TimeSpan StopTimeout => InterruptTimeout + ForcedInterruptTimeout;

    public async Task<int> WaitForExitAsync(CancellationToken cancellationToken)
    {
        await _process.WaitForExitAsync(cancellationToken);
        return _process.ExitCode;
    }

    /// <summary>
    /// Stops the server with Ctrl+C and repeats the signal once to force it.
    /// Processes that outlive both signals end with the current process.
    /// </summary>
    public void Stop()
    {
        foreach (var timeout in new[] { InterruptTimeout, ForcedInterruptTimeout })
        {
            var running = _job.ReadStartedProcessIds();
            if (running.Count == 0)
                return;
            Interrupt(running);
            var elapsed = Stopwatch.StartNew();
            while (_job.ReadStartedProcessIds().Count > 0 && elapsed.Elapsed < timeout)
                Thread.Sleep(PollInterval);
        }
        if (_job.ReadStartedProcessIds().Count > 0)
            Write("[basalt-tray] the server ignored Ctrl+C and is terminated");
    }

    public void Dispose()
    {
        _process.Dispose();
        lock (_logLock)
            _log.Dispose();
        GC.SuppressFinalize(this);
    }

    /// <summary>Signals the console of the server through the first process that is still attached to it.</summary>
    private void Interrupt(List<int> running)
    {
        // The launcher may exit ahead of the processes it started. The job also lists the console host.
        if (running.Contains(_process.Id) && ConsoleSignal.TrySendInterrupt(_process.Id))
            return;
        foreach (var id in running)
        {
            if (ConsoleSignal.TrySendInterrupt(id))
                return;
        }
    }

    private void Write(string? line)
    {
        if (line is null)
            return;
        lock (_logLock)
        {
            if (_log.BaseStream is { CanWrite: true })
                _log.WriteLine(line);
        }
    }
}
