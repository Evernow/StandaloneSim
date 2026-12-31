using System.Collections.Generic;

namespace AnoMech.Scenarios.M12s;

public sealed class M12sNaStrat(M12sSettings picked) : M12sStrat(picked)
{
    private protected override (string First, string Second) Names => ("Toxic Friends", "DN");
    private protected override string WhatIsWhat => "DN: Replication 1, Mutating Cells, Blood Mana, Netherworld and Idyllic Dream.\nReplication 2 is Banana Codex, because that's what most NA groups do.";
    public override string Group => "NA";
    private protected override (string First, string Second) Marks => (M12sWaymarks.ToxicFriends, M12sWaymarks.SecondPhase);
    public override M12sPlans AsUsual => new(MortalSlayerPlan.Roles, Replication1Plan.TrueNorth, Replication2Plan.BananaCodex, IdyllicDreamPlan.TrueNorthUptime);
    internal override M12sRegion Region => M12sRegion.Na;
    private protected override IEnumerable<(M12sPart Part, M12sWalks Walks)> WalksFor(M12sPlans plans) => M12sWalkList.Of(plans, Region);
}

public sealed class M12sEuStrat(M12sSettings picked) : M12sStrat(picked)
{
    private protected override (string First, string Second) Names => ("Toxic Friends", "Zenith");
    private protected override string WhatIsWhat => "Zenith: Mutating Cells, Blood Mana and Netherworld.\nThe rest is what most EU groups do: Static for Replication 1, DN for Replication 2 and Caro for Idyllic Dream.";
    public override string Group => "EU";
    private protected override (string First, string Second) Marks => (M12sWaymarks.ToxicFriends, M12sWaymarks.ToxicFriendsSecondPhase);
    public override M12sPlans AsUsual => new(MortalSlayerPlan.Priority, Replication1Plan.Static, Replication2Plan.TrueNorth, IdyllicDreamPlan.CaroUptime) { Region = M12sRegion.Eu, Act1Busters = Act1BusterPlan.BothInvulnerable, Heads = HeadsPlan.RunInMitigated, KickedTankKeepsTheirSide = true };
    internal override M12sRegion Region => M12sRegion.Eu;
    private protected override IEnumerable<(M12sPart Part, M12sWalks Walks)> WalksFor(M12sPlans plans) => M12sWalkList.Of(plans, Region);
}

public sealed class M12sJpStrat(M12sSettings picked) : M12sStrat(picked)
{
    private protected override (string First, string Second) Names => ("Game8", "Nukemaru");
    private protected override string WhatIsWhat => "Nukemaru: Replication 1, Mutating Cells, Blood Mana and Netherworld.\nThe rest is what most JP groups do: Ushiko for Replication 2 and One Ace for Idyllic Dream.";
    public override string Group => "JP";
    private protected override (string First, string Second) Marks => (M12sWaymarks.Game8, M12sWaymarks.Game8SecondPhase);
    public override M12sPlans AsUsual => new(MortalSlayerPlan.Priority, Replication1Plan.Fixed, Replication2Plan.Ushiko, IdyllicDreamPlan.OneAce) { Region = M12sRegion.Jp, Heads = HeadsPlan.StayOutInvulnerable, DarkKnightsGoBeforeGunbreakers = true };
    internal override M12sRegion Region => M12sRegion.Jp;
    private protected override IEnumerable<(M12sPart Part, M12sWalks Walks)> WalksFor(M12sPlans plans) => M12sWalkList.Of(plans, Region);
}

public enum M12sRegion { Na, Eu, Jp }

// What each region's bots do in every part, in the order the fight comes to them.
internal static class M12sWalkList
{
    public static IEnumerable<(M12sPart Part, M12sWalks Walks)> Of(M12sPlans plans, M12sRegion region) =>
    [
        (M12sPart.MortalSlayer, new M12sMortalSlayerWalks(region, second: false)),
        (M12sPart.Act1, new M12sAct1Walks(region)),
        (M12sPart.Act2, new M12sAct2Walks(region)),
        (M12sPart.Act3, new M12sAct3Walks(region)),
        (M12sPart.CurtainCall, new M12sCurtainCallWalks(region)),
        (M12sPart.SecondMortalSlayer, new M12sMortalSlayerWalks(region, second: true)),
        (M12sPart.Slaughtershed, new M12sSlaughtershedWalks(region)),
        (M12sPart.Replication1, new M12sReplication1Walks(region)),
        (M12sPart.Replication2, new M12sReplication2Walks()),
        (M12sPart.MutatingCells, new M12sMutatingCellsWalks(region)),
        (M12sPart.IdyllicDream, new M12sIdyllicDreamWalks(region)),
        (M12sPart.IdyllicTowers, new M12sIdyllicTowersWalks()),
        (M12sPart.ArcadianHell, new M12sArcadianHellWalks(region)),
    ];
}
