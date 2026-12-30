using global::Windows.Win32;
using global::Windows.Win32.System.ProcessStatus;
using global::Windows.Win32.System.Threading;

namespace BlackOrbital.App;

/// <summary>Mesure la mémoire et le temps processeur du lanceur, et de lui seul.</summary>
internal static unsafe class ProcessMeter
{
    public static double PrivateMegabytes()
    {
        PROCESS_MEMORY_COUNTERS_EX counters = default;
        counters.cb = (uint)sizeof(PROCESS_MEMORY_COUNTERS_EX);
        return PInvoke.K32GetProcessMemoryInfo(PInvoke.GetCurrentProcess(), (PROCESS_MEMORY_COUNTERS*)&counters, counters.cb)
            ? counters.PrivateUsage / 1048576.0
            : double.NaN;
    }

    public static double CpuMilliseconds()
    {
        System.Runtime.InteropServices.ComTypes.FILETIME created, exited, kernel, user;
        return PInvoke.GetProcessTimes(PInvoke.GetCurrentProcess(), &created, &exited, &kernel, &user)
            ? (Ticks(kernel) + Ticks(user)) / 10_000.0
            : double.NaN;
    }

    /// <summary>Descripteurs ouverts, objets GDI et objets USER.</summary>
    public static (uint Handles, uint Gdi, uint User) Handles()
    {
        var process = PInvoke.GetCurrentProcess();
        uint handles = 0;
        PInvoke.GetProcessHandleCount(process, &handles);
        return (handles, PInvoke.GetGuiResources(process, GET_GUI_RESOURCES_FLAGS.GR_GDIOBJECTS), PInvoke.GetGuiResources(process, GET_GUI_RESOURCES_FLAGS.GR_USEROBJECTS));
    }

    private static long Ticks(System.Runtime.InteropServices.ComTypes.FILETIME time) =>
        (long)time.dwHighDateTime << 32 | (uint)time.dwLowDateTime;
}
