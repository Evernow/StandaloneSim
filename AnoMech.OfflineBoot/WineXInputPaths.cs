using System;

namespace AnoMech.OfflineBoot;

// SDL leaves a HID device whose path carries "&IG_" to its XInput reader, since an XInput device's HID
// reports aren't the controller's own, but it looks for the marker in upper case and Wine writes its
// paths in lower case. Wine reads a Valve controller through the host's SDL and offers it as such an
// XInput device under the controller's own ids, so SDL's Valve drivers took it and misread every report.
// Only Valve devices are changed; the marker is only recased, so the path still names the same device.
internal static class WineXInputPaths
{
    private const string Valve = "vid_28de";
    private const string Marker = "&IG_";

    // A list of paths, each ended by a NUL and the whole by a second one. Returns the paths changed.
    public static int Mark(Span<char> list, Action<string>? changed = null)
    {
        var count = 0;
        var start = 0;
        while (start < list.Length && list[start] != '\0')
        {
            var length = list[start..].IndexOf('\0');
            if (length < 0) length = list.Length - start;
            var path = list.Slice(start, length);
            var at = path.IndexOf(Marker, StringComparison.OrdinalIgnoreCase);
            if (at >= 0 && path.Contains(Valve, StringComparison.OrdinalIgnoreCase) && !path[at..].StartsWith(Marker, StringComparison.Ordinal))
            {
                Marker.CopyTo(path[at..]);
                count++;
                changed?.Invoke(path.ToString());
            }
            start += length + 1;
        }
        return count;
    }
}
