using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace AnoMech.OfflineApp;

// Up from the moment the app starts until the loading screen or a dialog takes its place, so a
// launch never looks like nothing happened.
internal static class Splash
{
    private static Window? window;

    public static void Show()
    {
        if (window != null) return;
        try
        {
            Gui.Start();
        }
        // No desktop to show it on.
        catch (Exception e)
        {
            Console.Error.WriteLine($"{AppFolder.Name}: no start-up window ({e.Message})");
            return;
        }
        window = new Window
        {
            Title = AppFolder.Name,
            Width = 480,
            Height = 160,
            WindowDecorations = WindowDecorations.None,
            CanResize = false,
            ShowInTaskbar = false,
            // A window that doesn't take focus can open under the one the app was started from (KDE).
            ShowActivated = true,
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
            Background = new SolidColorBrush(Color.FromRgb(14, 14, 16)),
            Content = new StackPanel
            {
                Spacing = 16,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                Children =
                {
                    new TextBlock
                    {
                        Text = $"Starting {AppFolder.Name}",
                        FontSize = 20 * 96.0 / 72,
                        FontWeight = FontWeight.SemiBold,
                        Foreground = Brushes.White,
                        HorizontalAlignment = HorizontalAlignment.Center,
                    },
                    new ProgressBar
                    {
                        IsIndeterminate = true,
                        Width = 288,
                        Height = 6,
                        MinHeight = 6,
                        Foreground = new SolidColorBrush(Color.FromRgb(214, 178, 94)),
                        Background = new SolidColorBrush(Color.FromRgb(48, 48, 54)),
                    },
                },
            },
        };
        Gui.ShowNow(window);
    }

    public static void Close()
    {
        var showing = window;
        window = null;
        showing?.Close();
    }
}
