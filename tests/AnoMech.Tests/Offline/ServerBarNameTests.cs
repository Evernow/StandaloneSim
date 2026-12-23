using AnoMech.Offline;

namespace AnoMech.Tests;

// The server info bar with the app's own name for the world on it. Other plugins' entries end where
// the world's container starts.
public class ServerBarNameTests
{
    private const float NameWidth = 120f;
    private const float IconWidth = 28f;
    private const float RightEdge = -46f;
    private const float Label = 82f;

    // As the game lays it out for a name that long: the icon at the container's left, the name after it.
    private sealed class Bar
    {
        public float Container { get; private set; }
        public float Name { get; private set; }
        public float Icon { get; private set; }

        public void LayOut(float drawn)
        {
            Container = RightEdge - IconWidth - drawn;
            Name = IconWidth + drawn - NameWidth;
            Icon = 0f;
        }

        public void Draw(ServerBarName name, float? gamesOwn)
        {
            name.Read(Container, Name, Icon);
            if (gamesOwn is { } drawn) name.Measure(NameWidth, drawn);
            (Container, Name) = name.Place(NameWidth, Label);
        }

        public void ShowsTheLabelWhole(string when) => Assert.Multiple(() =>
        {
            Assert.That(Container + Name + NameWidth, Is.EqualTo(RightEdge), $"{when}: the name's right edge");
            Assert.That(Container + Icon + IconWidth, Is.EqualTo(RightEdge - Label), $"{when}: the icon ends where the name starts");
            Assert.That(Container, Is.LessThanOrEqualTo(Container + Icon), $"{when}: other plugins' entries end before the icon");
        });
    }

    [TestCase(35f)]
    [TestCase(70f)]
    public void OtherPluginsEntriesStayClearOfTheAppsLongerName(float gamesOwn)
    {
        var bar = new Bar();
        var name = new ServerBarName();
        bar.LayOut(gamesOwn);
        bar.Draw(name, gamesOwn);
        bar.ShowsTheLabelWhole("at first");
        for (var frame = 0; frame < 5; frame++) bar.Draw(name, null);
        bar.ShowsTheLabelWhole("some frames later");
        bar.LayOut(gamesOwn);
        bar.Draw(name, gamesOwn);
        bar.ShowsTheLabelWhole("after the game wrote its own name back");
        bar.LayOut(Label);
        bar.Draw(name, null);
        bar.ShowsTheLabelWhole("after the game laid the bar out for the app's name");
    }
}
