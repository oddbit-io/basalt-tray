using BasaltTray.Interop;

namespace BasaltTray.Service;

/// <summary>Runs the server as the body of the service: starts it, waits, and stops it on request.</summary>
public class ServiceRunner
{
    private const int UnexpectedExitCode = 1;
    private static readonly TimeSpan StopReportMargin = TimeSpan.FromSeconds(5);

    public void Run(BasaltInstallation installation) =>
        ServiceControlSession.Run(ServiceIdentity.Name, session => Serve(session, installation));

    private static int Serve(ServiceControlSession session, BasaltInstallation installation)
    {
        using var server = new ServerProcess(installation);
        session.ReportRunning();
        try
        {
            var exitCode = server.WaitForExitAsync(session.StopRequested).GetAwaiter().GetResult();
            // A server that ends by itself is a failure of the service, whatever code it returns.
            return exitCode == 0 ? UnexpectedExitCode : exitCode;
        }
        catch (OperationCanceledException) when (session.StopRequested.IsCancellationRequested)
        {
            session.ReportStopping(ServerProcess.StopTimeout + StopReportMargin);
            server.Stop();
            return 0;
        }
    }
}
