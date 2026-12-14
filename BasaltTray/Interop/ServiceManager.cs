using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;

namespace BasaltTray.Interop;

/// <summary>Registration and control of services in the service control manager.</summary>
public partial class ServiceManager
{
    private const uint ManagerConnect = 0x0001;
    private const uint ManagerCreateService = 0x0002;
    private const uint ServiceChangeConfig = 0x0002;
    private const uint ServiceQueryStatus = 0x0004;
    private const uint ServiceStart = 0x0010;
    private const uint ServiceStop = 0x0020;
    private const uint ServiceInterrogate = 0x0080;
    private const uint DeleteAccess = 0x10000;
    private const uint ReadControl = 0x20000;
    private const uint WriteDac = 0x40000;
    private const uint UserControlRights =
        ServiceQueryStatus | ServiceStart | ServiceStop | ServiceInterrogate | ReadControl;
    private const uint OwnProcess = 0x10;
    private const uint AutoStart = 2;
    private const uint DemandStart = 3;
    private const uint ErrorNormal = 1;
    private const uint NoChange = 0xFFFFFFFF;
    private const uint DaclInformation = 4;
    private const uint RequiredPrivilegesInformation = 6;
    private const uint StopControl = 1;
    private const int InsufficientBuffer = 122;
    private static readonly TimeSpan StopPollInterval = TimeSpan.FromMilliseconds(200);

    public void Create(string name, string displayName, string commandLine, string account, bool autoStart)
    {
        using var manager = OpenManager(ManagerConnect | ManagerCreateService);
        using var service = CreateServiceW(manager, name, displayName, ServiceQueryStatus, OwnProcess,
            autoStart ? AutoStart : DemandStart, ErrorNormal, commandLine, null, IntPtr.Zero, null, account, null);
        if (service.IsInvalid)
            throw new Win32Exception();
    }

    /// <summary>Makes the service start with Windows, or only on request.</summary>
    public void SetAutoStart(string name, bool autoStart)
    {
        using var service = Open(name, ServiceChangeConfig);
        if (!ChangeServiceConfigW(service, NoChange, autoStart ? AutoStart : DemandStart, NoChange, null, null,
                IntPtr.Zero, null, null, null, null))
            throw new Win32Exception();
    }

    /// <summary>
    /// Limits the token of the service process to the listed privileges. The limit applies from the next start
    /// of the service.
    /// </summary>
    public unsafe void RequirePrivileges(string name, IEnumerable<string> privileges)
    {
        using var service = Open(name, ServiceChangeConfig);
        // The list holds each name with its terminating zero and ends with one more zero.
        var list = string.Concat(privileges.Select(privilege => privilege + '\0')) + '\0';
        fixed (char* listPointer = list)
        {
            // SERVICE_REQUIRED_PRIVILEGES_INFOW consists of one pointer to the list.
            var information = listPointer;
            if (!ChangeServiceConfig2W(service, RequiredPrivilegesInformation, &information))
                throw new Win32Exception();
        }
    }

    public void Delete(string name)
    {
        using var service = Open(name, DeleteAccess);
        if (!DeleteService(service))
            throw new Win32Exception();
    }

    /// <summary>Lets the user query, start and stop the service without elevation.</summary>
    public void AllowControl(string name, SecurityIdentifier user)
    {
        using var service = Open(name, ReadControl | WriteDac);
        QueryServiceObjectSecurity(service, DaclInformation, null, 0, out var size);
        if (Marshal.GetLastPInvokeError() != InsufficientBuffer)
            throw new Win32Exception();
        var buffer = new byte[size];
        if (!QueryServiceObjectSecurity(service, DaclInformation, buffer, size, out _))
            throw new Win32Exception();
        var descriptor = new RawSecurityDescriptor(buffer, 0);
        var acl = descriptor.DiscretionaryAcl
                  ?? throw new InvalidOperationException($"Access list of service '{name}' is missing.");
        acl.InsertAce(acl.Count,
            new CommonAce(AceFlags.None, AceQualifier.AccessAllowed, (int)UserControlRights, user, false, null));
        var updated = new byte[descriptor.BinaryLength];
        descriptor.GetBinaryForm(updated, 0);
        if (!SetServiceObjectSecurity(service, DaclInformation, updated))
            throw new Win32Exception();
    }

    public ServiceState QueryState(string name)
    {
        using var service = Open(name, ServiceQueryStatus);
        if (!QueryServiceStatus(service, out var status))
            throw new Win32Exception();
        return status.CurrentState;
    }

    public void Start(string name)
    {
        using var service = Open(name, ServiceStart);
        if (!StartServiceW(service, 0, IntPtr.Zero))
            throw new Win32Exception();
    }

    public void Stop(string name)
    {
        using var service = Open(name, ServiceStop);
        if (!ControlService(service, StopControl, out _))
            throw new Win32Exception();
    }

    /// <summary>Stops the service and returns once it reports the stopped state.</summary>
    /// <exception cref="TimeoutException">The service is still running after <paramref name="timeout"/>.</exception>
    public void StopAndWait(string name, TimeSpan timeout)
    {
        var state = QueryState(name);
        if (state == ServiceState.Stopped)
            return;
        if (state != ServiceState.StopPending)
            Stop(name);
        var elapsed = Stopwatch.StartNew();
        while (QueryState(name) != ServiceState.Stopped)
        {
            if (elapsed.Elapsed > timeout)
                throw new TimeoutException($"Service '{name}' exceeds the stop timeout of {timeout.TotalSeconds:0} s.");
            Thread.Sleep(StopPollInterval);
        }
    }

    private static ServiceHandle OpenManager(uint access)
    {
        var manager = OpenSCManagerW(null, null, access);
        return manager.IsInvalid ? throw new Win32Exception() : manager;
    }

    private static ServiceHandle Open(string name, uint access)
    {
        using var manager = OpenManager(ManagerConnect);
        var service = OpenServiceW(manager, name, access);
        return service.IsInvalid ? throw new Win32Exception() : service;
    }

    [LibraryImport("advapi32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial ServiceHandle OpenSCManagerW(string? machine, string? database, uint access);

    [LibraryImport("advapi32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial ServiceHandle OpenServiceW(ServiceHandle manager, string name, uint access);

    [LibraryImport("advapi32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial ServiceHandle CreateServiceW(ServiceHandle manager, string name, string displayName,
        uint access, uint serviceType, uint startType, uint errorControl, string commandLine, string? loadOrderGroup,
        IntPtr tagId, string? dependencies, string account, string? password);

    [LibraryImport("advapi32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ChangeServiceConfigW(ServiceHandle service, uint serviceType, uint startType,
        uint errorControl, string? commandLine, string? loadOrderGroup, IntPtr tagId, string? dependencies,
        string? account, string? password, string? displayName);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static unsafe partial bool ChangeServiceConfig2W(ServiceHandle service, uint informationLevel,
        char** information);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DeleteService(ServiceHandle service);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool QueryServiceObjectSecurity(ServiceHandle service, uint information,
        byte[]? descriptor, int size, out int needed);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetServiceObjectSecurity(ServiceHandle service, uint information, byte[] descriptor);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool QueryServiceStatus(ServiceHandle service, out ServiceStatus status);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool StartServiceW(ServiceHandle service, uint argumentCount, IntPtr arguments);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ControlService(ServiceHandle service, uint control, out ServiceStatus status);
}
