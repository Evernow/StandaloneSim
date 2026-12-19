using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace AnoMech.OfflineBoot;

internal static class WineCheck
{
    // Wine builds that hide their own exports from programs (XIVLauncher's included) still keep the
    // prefix's Wine settings key.
    public static bool Running { get; } =
        NativeLibrary.TryGetExport(NativeLibrary.Load("ntdll.dll"), "wine_get_version", out _)
        || Registry.CurrentUser.OpenSubKey(@"Software\Wine") is { } user && Close(user)
        || Registry.LocalMachine.OpenSubKey(@"Software\Wine") is { } machine && Close(machine);

    private static bool Close(RegistryKey key)
    {
        key.Dispose();
        return true;
    }
}
