using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;

namespace AnoMech.OfflineApp;

// The update prompt's collapsible "What's new": one list for a single release, or a group per
// release, newest open, when the player skipped some.
internal static class UpdateChanges
{
    private const double ListHeight = 260;

    // Null when no release in the offer says what it changed.
    public static Control? View(UpdateOffer offer, Version current)
    {
        if (offer.Since.All(r => r.Changes.Count == 0)) return null;
        Control content;
        string header;
        if (offer.Since.Count == 1)
        {
            header = $"What's new in {ReleaseFeed.Show(offer.Newest.Version)}";
            content = List(offer.Newest.Changes);
        }
        else
        {
            header = $"What's new since {ReleaseFeed.Show(current)} ({offer.Since.Count} updates)";
            var groups = new StackPanel { Spacing = 4 };
            for (var i = 0; i < offer.Since.Count; i++)
            {
                var release = offer.Since[i];
                groups.Children.Add(new Expander
                {
                    Header = ReleaseFeed.Show(release.Version),
                    IsExpanded = i == 0,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    Content = List(release.Changes),
                });
            }
            content = groups;
        }
        return new Expander
        {
            Header = header,
            IsExpanded = true,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Content = new ScrollViewer
            {
                MaxHeight = ListHeight,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = content,
            },
        };
    }

    private static Control List(IReadOnlyList<string> changes)
    {
        var list = new StackPanel { Spacing = 4 };
        if (changes.Count == 0)
            list.Children.Add(new TextBlock { Text = "No notes for this version.", Opacity = 0.6 });
        foreach (var change in changes)
        {
            var bullet = new TextBlock { Text = "•", Margin = new Thickness(0, 0, 8, 0) };
            var text = new TextBlock { Text = change, TextWrapping = TextWrapping.Wrap };
            Grid.SetColumn(text, 1);
            list.Children.Add(new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), Children = { bullet, text } });
        }
        return list;
    }
}
