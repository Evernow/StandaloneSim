using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Runtime.CompilerServices;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Umad.P5Kefka;
using static AnoMech.Scenarios.Umad.UmadConstants;

namespace AnoMech.Scenarios.Umad.P5Forsaken;

// Four stacks, each with a puddle where somebody stood as it was called and two more that take the floor
// with them.
internal sealed class UmadP5Forsaken(SimWorld world, UmadP5ForsakenState state, UmadP5KefkaObjects objects, UmadP5ForsakenFloor floor)
{
    public const float CastAt = 1.54f;
    private const float FirstSetAt = 11.49f;
    private const float BetweenSets = 8.16f;
    private const float PuddlesShowAfter = 0.08f;
    private const float LightsAfter = 2f;
    private const float PuddlesLandAfter = 5.05f;
    private const float StackLandsAfter = 5.1f;
    private const float FloorBreaksAfter = 5.65f;
    private const float ForGood = 9999f;
    private const uint StackMarker = 161;
    private const uint Lights = 0x00200010;
    private const byte FirstLight = 0x1D;
    // Real parties stand within this as the puddles are called.
    public const float Together = 5f;

    public static float SetAt(int set) => FirstSetAt + BetweenSets * set;
    public static float PuddlesLandAt(int set) => SetAt(set) + PuddlesLandAfter;
    public static float StackLandsAt(int set) => SetAt(set) + StackLandsAfter;
    public static float FloorBreaksAt(int set) => SetAt(set) + FloorBreaksAfter;

    private SimEnemy? Kefka => objects.Kefka;

    public void Schedule()
    {
        At(CastAt - 0.09f, () => objects.Talk(world, 0x28));
        At(CastAt, () => Kefka?.Cast(UmadActions.ForsakenP5Cast));
        At(FirstSetAt, () => Kefka?.AddStatus(StatusId.DirectionalDisregard, ForGood));
        for (var each = 0; each < UmadP5ForsakenState.Sets; each++)
        {
            var set = each;
            if (set > 0)
            {
                At(SetAt(set) - 0.09f, () => objects.Talk(world, 0x28 + (uint)set));
                At(SetAt(set), () => Kefka?.Cast(UmadActions.ForsakenP5Raidwide));
            }
            At(SetAt(set), () => CallTheSet(set));
            At(SetAt(set) + LightsAfter, () => world.Map.AddEffect(Lights, (byte)(FirstLight + set)));
        }
    }

    private void At(float time, Action action, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        => world.Events.Add(state.StartsAt + time, action, file, line);

    // Retail lets this go whenever the puddle picks somebody else.
    private void WipeUnlessTogether(int set)
    {
        var places = world.Party.ActiveMembers().Where(member => member.IsAlive()).Select(member => member.Position).ToList();
        if (places.Count == 0 || places.All(place => IsWith(MiddleOf(places), place))) return;
        world.Party.WipeAllPlayers(set == 0 ? ActionId.ForsakenP5Cast : ActionId.ForsakenP5Raidwide, "Somebody wasn't with the party when the puddles were called");
    }

    public static bool IsWith(Vector3 party, Vector3 place) => Vector3.Distance(party, place) <= Together;

    // Where most of them are, however far off the others.
    public static Vector3 MiddleOf(IReadOnlyList<Vector3> places)
    {
        return new Vector3(Median(places.Select(place => place.X)), 0f, Median(places.Select(place => place.Z)));

        static float Median(IEnumerable<float> of) => of.Order().ToList() is var all ? (all[(all.Count - 1) / 2] + all[all.Count / 2]) / 2f : 0f;
    }

    private void CallTheSet(int set)
    {
        WipeUnlessTogether(set);
        var marked = FirstAlive(state.StackOrders[set]);
        marked?.AttachLockonVfx(StackMarker);
        var puddle = UmadP5ForsakenFloor.PuddleNearest(FirstAlive(state.PuddleOrders[set])?.Position ?? Vector3.Zero);
        var breaking = floor.PickNext(set, puddle, state.Breaks[set]);

        world.Events.Add(PuddlesShowAfter, () =>
        {
            foreach (var place in breaking) Kefka?.CastFromHelper(UmadActions.ForsakenGround, at: new Placement(place, 0f));
            Kefka?.CastFromHelper(UmadActions.ForsakenPuddle, at: new Placement(puddle, 0f));
        });
        world.Events.Add(StackLandsAfter, () =>
        {
            if ((marked?.IsAlive() == true ? marked : FirstAlive(state.StackOrders[set])) is { } target)
                Kefka?.CastFromHelper(UmadActions.ForsakenBonds, target, at: new Placement(Vector3.Zero, MathF.PI));
        });
        world.Events.Add(FloorBreaksAfter, () => floor.Break(breaking));
    }

    private SimCharacter? FirstAlive(IEnumerable<PartyRole> order)
        => order.Select(role => world.Party.Get(role)).OfType<SimCharacter>().FirstOrDefault(member => member.IsAlive());
}
