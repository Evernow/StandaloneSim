using AnoMech.Core.UserActions;

namespace AnoMech.Tests;

public class RotationRigTests
{
    private const uint HeavySwing = 31, Maim = 37, StormsEye = 45;
    private const ushort SurgingTempest = 2677;

    [TestCase((byte)70)]
    [TestCase((byte)100)]
    public void ALinearComboFillsTheGaugeAndGrantsItsBuff(byte level)
    {
        using var rig = new RotationRig(JobId.Warrior, level);
        rig.Press(HeavySwing);
        rig.Press(Maim);
        rig.Press(StormsEye);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Gauge.Warrior.BeastGauge, Is.EqualTo(20));
            Assert.That(rig.Player.HasStatus(SurgingTempest), Is.True);
        });
    }

    [Test]
    public void AComboStepOutOfOrderGivesNoBonus()
    {
        using var rig = new RotationRig(JobId.Warrior, 100);
        rig.Press(Maim);
        Assert.That(rig.Gauge.Warrior.BeastGauge, Is.EqualTo(0));
    }
}
