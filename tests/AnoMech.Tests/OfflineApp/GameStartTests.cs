using System.Diagnostics;
using System.Text;
using AnoMech.OfflineApp;

namespace AnoMech.Tests;

// The game sizes its interface by the screen Windows shows it, and that depends on how it's started:
// the app has to start it the way the player's XIVLauncher does.
public class GameStartTests
{
    // Asks Windows for the screen's full size as the game does while opening its window, and says
    // whether Windows enlarges the picture instead.
    private const string StandIn = """
        $n = Add-Type -PassThru -Name Scaling -MemberDefinition '[DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr c); [DllImport("shcore.dll")] public static extern int GetProcessDpiAwareness(IntPtr p, out int a);'
        [void]$n::SetProcessDpiAwarenessContext([IntPtr](-4))
        $a = -1
        [void]$n::GetProcessDpiAwareness([IntPtr](-1), [ref]$a)
        "enlarged=$($a -eq 0)"
        """;

    private string root = null!;

    [SetUp]
    public void AnXivLauncher()
    {
        root = Directory.CreateTempSubdirectory("game-start").FullName;
        Write("1.0", "game folder", "game", "ffxivgame.ver");
        Write("", "game folder", "game", "ffxiv_dx11.exe");
        Write("""{ "AssemblyVersion": "15.0.0.0", "SupportedGameVer": "1.0", "Track": "release" }""", "addon", "Hooks", "15.0.0.0", "version.json");
        Write("", "dalamudAssets", "1", "asset");
        Write("1", "dalamudAssets", "asset.ver");
        Directory.CreateDirectory(Path.Combine(root, "runtime"));
        File.Copy(Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe"),
                  Path.Combine(root, "addon", "Hooks", "15.0.0.0", "Dalamud.Injector.exe"));
    }

    [TearDown]
    public void Remove() => Directory.Delete(root, recursive: true);

    [TestCase(null, true)]
    [TestCase("Unaware", true)]
    [TestCase("Aware", false)]
    public void WindowsEnlargesTheGameOnlyWhenXivLauncherLetsIt(string? setting, bool enlarged)
    {
        var game = Path.Combine(root, "game folder").Replace(@"\", @"\\");
        var scaling = setting == null ? "" : $", \"DpiAwareness\": \"{setting}\"";
        Write($$"""{ "GamePath": "{{game}}"{{scaling}} }""", "launcherConfigV3.json");

        var start = XivLauncherInstall.FindWindows(root).Start(
            ["-NoProfile", "-NonInteractive", "-EncodedCommand", Convert.ToBase64String(Encoding.Unicode.GetBytes(StandIn))],
            new Dictionary<string, string>());
        using var process = Process.Start(start)!;
        var said = process.StandardOutput.ReadToEnd().Trim();
        process.WaitForExit();

        Assert.That(said, Is.EqualTo($"enlarged={enlarged}"));
    }

    private void Write(string text, params string[] path)
    {
        var file = Path.Combine([root, .. path]);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, text);
    }
}
