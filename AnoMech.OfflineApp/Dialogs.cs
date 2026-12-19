using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace AnoMech.OfflineApp;

internal static class Dialogs
{
    public static void Error(string title, string text) => Show(Kind.Error, title, text, null, "OK");

    public static void Warning(string title, string text) => Show(Kind.Warning, title, text, null, "OK");

    public static bool Ask(string title, string text) => Show(Kind.Question, title, text, null, "Yes", "No") == 0;

    // The release's changes, if any, under the question.
    public static bool AskUpdate(string title, string text, UpdateOffer offer, Version current) =>
        Show(Kind.Question, title, text, () => UpdateChanges.View(offer, current), "Update", "Later") == 0;

    // The button chosen, or -1 when the box was closed or couldn't be shown. Details are built once the
    // GUI is up, since controls can't be made before.
    private static int Show(Kind kind, string title, string text, Func<Control?>? details, params string[] labels)
    {
        try
        {
            Gui.Start();
        }
        // No desktop to show it on.
        catch (Exception e)
        {
            Console.Error.WriteLine($"{title}: {text} ({e.Message})");
            return -1;
        }
        Splash.Close();
        var box = new MessageBox(kind, title, text, details?.Invoke(), labels);
        Gui.Run(box);
        return box.Chosen;
    }

    private enum Kind { Error, Warning, Question }

    private sealed class MessageBox : Window
    {
        public int Chosen { get; private set; } = -1;

        private const double DetailsWidth = 440;

        public MessageBox(Kind kind, string title, string text, Control? details, string[] labels)
        {
            Title = title;
            CanResize = false;
            SizeToContent = SizeToContent.WidthAndHeight;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            MinWidth = 320;
            MaxWidth = 560;

            var (glyph, colour) = kind switch
            {
                Kind.Error => ("✕", Color.FromRgb(196, 43, 28)),
                Kind.Warning => ("!", Color.FromRgb(214, 150, 0)),
                _ => ("?", Color.FromRgb(0, 103, 192)),
            };
            var icon = new Border
            {
                Width = 32,
                Height = 32,
                CornerRadius = new CornerRadius(16),
                Background = new SolidColorBrush(colour),
                VerticalAlignment = VerticalAlignment.Top,
                Child = new TextBlock
                {
                    Text = glyph,
                    Foreground = Brushes.White,
                    FontWeight = FontWeight.Bold,
                    FontSize = 17,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                },
            };
            var message = new StackPanel
            {
                Spacing = 12,
                VerticalAlignment = details == null ? VerticalAlignment.Center : VerticalAlignment.Top,
                Margin = new Thickness(14, 0, 0, 0),
                Children = { new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap } },
            };
            // A fixed width, so opening or closing a list doesn't resize the box sideways.
            if (details != null)
            {
                details.Width = DetailsWidth;
                message.Children.Add(details);
            }
            Grid.SetColumn(message, 1);

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
            for (var i = 0; i < labels.Length; i++)
            {
                var index = i;
                var button = new Button
                {
                    Content = labels[i],
                    MinWidth = 88,
                    HorizontalContentAlignment = HorizontalAlignment.Center,
                    IsDefault = i == 0,
                    IsCancel = i == labels.Length - 1,
                };
                button.Click += (_, _) =>
                {
                    Chosen = index;
                    Close();
                };
                buttons.Children.Add(button);
            }

            var body = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), Margin = new Thickness(20, 20, 20, 16) };
            body.Children.Add(icon);
            body.Children.Add(message);
            var footer = new Border { Padding = new Thickness(20, 12), Child = buttons };
            DockPanel.SetDock(footer, Dock.Bottom);
            Content = new DockPanel { Children = { footer, body } };
            Opened += (_, _) => (buttons.Children[0] as Button)?.Focus();
        }
    }
}
