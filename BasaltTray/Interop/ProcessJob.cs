using System.ComponentModel;
using System.Runtime.InteropServices;

namespace BasaltTray.Interop;

/// <summary>
/// A job object that holds the current process and every process it starts from then on.
/// The system ends the started processes when the current process exits.
/// </summary>
public partial class ProcessJob
{
    private const int ProcessIdListClass = 3;
    private const int ExtendedLimitClass = 9;
    private const uint KillOnJobClose = 0x2000;
    private const int ProcessIdCapacity = 1024;
    // JOBOBJECT_BASIC_PROCESS_ID_LIST starts with the assigned and the listed counts.
    private const int ListedCountOffset = sizeof(uint);
    private const int ProcessIdsOffset = 2 * sizeof(uint);

    // The handle stays open for the life of the process. Closing it ends every process of the job, the current one included.
    private readonly IntPtr _handle;
    private readonly byte[] _processIdList = new byte[ProcessIdsOffset + ProcessIdCapacity * IntPtr.Size];

    public ProcessJob()
    {
        _handle = CreateJobObjectW(IntPtr.Zero, IntPtr.Zero);
        if (_handle == IntPtr.Zero)
            throw new Win32Exception();
        var limits = new ExtendedLimits { LimitFlags = KillOnJobClose };
        if (!SetInformationJobObject(_handle, ExtendedLimitClass, ref limits, Marshal.SizeOf<ExtendedLimits>()))
            throw new Win32Exception();
        if (!AssignProcessToJobObject(_handle, GetCurrentProcess()))
            throw new Win32Exception();
    }

    /// <summary>The live processes of the job other than the current one.</summary>
    public List<int> ReadStartedProcessIds()
    {
        if (!QueryInformationJobObject(_handle, ProcessIdListClass, _processIdList, _processIdList.Length, IntPtr.Zero))
            throw new Win32Exception();
        var listed = BitConverter.ToInt32(_processIdList, ListedCountOffset);
        var ids = MemoryMarshal.Cast<byte, nuint>(_processIdList.AsSpan(ProcessIdsOffset))[..listed];
        var started = new List<int>(listed);
        foreach (var id in ids)
        {
            if ((int)id != Environment.ProcessId)
                started.Add((int)id);
        }
        return started;
    }

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial IntPtr CreateJobObjectW(IntPtr attributes, IntPtr name);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetInformationJobObject(IntPtr job, int infoClass, ref ExtendedLimits info, int length);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool QueryInformationJobObject(IntPtr job, int infoClass, byte[] info, int length,
        IntPtr returnLength);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AssignProcessToJobObject(IntPtr job, IntPtr process);

    [LibraryImport("kernel32.dll")]
    private static partial IntPtr GetCurrentProcess();
}
