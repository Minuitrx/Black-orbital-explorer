using BlackOrbital.Core;
using global::Windows.Win32;
using global::Windows.Win32.System.SystemInformation;
using Microsoft.Win32;

namespace BlackOrbital.Windows;

/// <summary>Lit les informations du PC dans Windows et le Registre, en lecture seule. Rien n'est envoyé.</summary>
public static unsafe class ComputerProbe
{
    private const string WindowsKey = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion", BiosKey = @"HARDWARE\DESCRIPTION\System\BIOS",
        ProcessorKey = @"HARDWARE\DESCRIPTION\System\CentralProcessor\0", DisplayKey = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";

    public static IReadOnlyList<PlanetItem> Read()
    {
        MEMORYSTATUSEX memory = default;
        memory.dwLength = (uint)sizeof(MEMORYSTATUSEX);
        PInvoke.GlobalMemoryStatusEx(&memory);
        var drive = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory)!);
        var version = Environment.OSVersion.Version;
        // Windows 11 se déclare encore « Windows 10 » dans le Registre : seul son numéro de compilation le distingue.
        var product = Value(WindowsKey, "ProductName");
        if (version.Build >= 22000) product = product.Replace("Windows 10", "Windows 11", StringComparison.Ordinal);
        var (graphics, driver) = Graphics();
        return ComputerAnswers.Describe(new(Environment.MachineName, Environment.UserName, product,
            $"{Value(WindowsKey, "DisplayVersion")} · {version.Build}.{Value(WindowsKey, "UBR")}", TimeSpan.FromMilliseconds(Environment.TickCount64),
            (long)(memory.ullTotalPhys - memory.ullAvailPhys), (long)memory.ullTotalPhys, Value(ProcessorKey, "ProcessorNameString"), graphics, driver,
            $"{Value(BiosKey, "BaseBoardManufacturer")} {Value(BiosKey, "BaseBoardProduct")}".Trim(), $"{Value(BiosKey, "BIOSVersion")} du {Value(BiosKey, "BIOSReleaseDate")}".Trim(),
            drive.Name.TrimEnd('\\'), drive.AvailableFreeSpace, drive.TotalSize));
    }

    /// <summary>La première carte graphique qui n'est pas un écran virtuel.</summary>
    private static (string Name, string Driver) Graphics()
    {
        using var cards = Registry.LocalMachine.OpenSubKey(DisplayKey);
        foreach (var number in cards?.GetSubKeyNames().Where(n => n.All(char.IsAsciiDigit)) ?? [])
        {
            using var card = cards!.OpenSubKey(number);
            if (card?.GetValue("DriverDesc") is string name && card.GetValue("HardwareInformation.qwMemorySize") is not null) return (name, card.GetValue("DriverVersion") as string ?? "");
        }
        return ("", "");
    }

    private static string Value(string path, string name)
    {
        using var key = Registry.LocalMachine.OpenSubKey(path);
        return key?.GetValue(name)?.ToString()?.Trim() ?? "";
    }
}
