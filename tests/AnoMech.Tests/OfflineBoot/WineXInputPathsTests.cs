using AnoMech.OfflineBoot;
using NUnit.Framework;

namespace AnoMech.Tests;

[TestFixture]
public class WineXInputPathsTests
{
    // As Wine listed them for a player's 2026 Steam Controller, 8BitDo and keyboard.
    private const string SteamController = @"\\?\hid#vid_28de&pid_1302&ig_00#1028&03002854de2800000213000004046800&0&0#{4d1e55b2-f16f-11cf-88cb-001111000030}";
    private const string EightBitDo = @"\\?\hid#vid_2dc8&pid_310b&ig_00#276&ab319d24b8&0&0#{4d1e55b2-f16f-11cf-88cb-001111000030}";
    private const string Keyboard = @"\\?\hid#vid_8968&pid_4e54#273&03006a206889&0&1#{4d1e55b2-f16f-11cf-88cb-001111000030}";
    // Wine's hidraw passthrough of a 2015 dongle: the controller's own reports, for SDL's Valve driver.
    private const string RawDongle = @"\\?\hid#vid_28de&pid_1142&mi_02#8&1a2b3c4d&0&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}";

    private static string[] Run(params string[] paths)
    {
        var list = (string.Join("\0", paths) + "\0\0").ToCharArray();
        WineXInputPaths.Mark(list);
        return new string(list).TrimEnd('\0').Split('\0');
    }

    [Test]
    public void ASteamControllerStandInCarriesTheMarkerSdlLooksFor()
    {
        var result = Run(SteamController);
        Assert.That(result[0], Does.Contain("&IG_00#"));
        Assert.That(result[0], Is.EqualTo(SteamController).IgnoreCase, "Only the marker's case changes.");
    }

    [Test]
    public void OtherControllersAndDevicesAreLeftAsWineListsThem()
    {
        Assert.That(Run(EightBitDo, Keyboard), Is.EqualTo(new[] { EightBitDo, Keyboard }));
    }

    [Test]
    public void AValveControllerPassedThroughRawStaysWithSdlsValveDriver()
    {
        Assert.That(Run(RawDongle), Is.EqualTo(new[] { RawDongle }));
    }

    [Test]
    public void EveryStandInInAListIsMarkedAndTheRestKeptInPlace()
    {
        var second = SteamController.Replace("pid_1302", "pid_1102");
        var result = Run(Keyboard, SteamController, EightBitDo, second, RawDongle);
        Assert.That(result, Has.Length.EqualTo(5));
        Assert.That(result[0], Is.EqualTo(Keyboard));
        Assert.That(result[1], Does.Contain("&IG_00#"));
        Assert.That(result[2], Is.EqualTo(EightBitDo));
        Assert.That(result[3], Does.Contain("&IG_00#"));
        Assert.That(result[4], Is.EqualTo(RawDongle));
    }

    [Test]
    public void APathAlreadyMarkedIsNotCountedAgain()
    {
        var list = (SteamController.Replace("&ig_", "&IG_") + "\0\0").ToCharArray();
        Assert.That(WineXInputPaths.Mark(list), Is.Zero);
    }

    [Test]
    public void AnEmptyOrUnendedListIsSafe()
    {
        Assert.That(WineXInputPaths.Mark("\0\0".ToCharArray()), Is.Zero);
        var unended = SteamController.ToCharArray();
        Assert.That(WineXInputPaths.Mark(unended), Is.EqualTo(1));
        Assert.That(new string(unended), Does.Contain("&IG_00#"));
    }
}
