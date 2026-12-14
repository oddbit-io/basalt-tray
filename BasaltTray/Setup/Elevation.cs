using System.Diagnostics;
using System.Security.Principal;

namespace BasaltTray.Setup;

/// <summary>Administrator rights of the current process.</summary>
public static class Elevation
{
    public static bool IsElevated
    {
        get
        {
            using var identity = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
        }
    }

    /// <summary>Runs this program again as administrator and returns its exit code.</summary>
    public static int Run(IEnumerable<string> arguments)
    {
        var start = new ProcessStartInfo(ProgramLocation.ExecutablePath) { UseShellExecute = true, Verb = "runas" };
        foreach (var argument in arguments)
            start.ArgumentList.Add(argument);
        using var process = Process.Start(start)
                            ?? throw new InvalidOperationException("Elevated process is missing.");
        process.WaitForExit();
        return process.ExitCode;
    }
}
