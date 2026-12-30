using System;
using System.Linq;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using Actions = AnoMech.Scenarios.Ass.AssActions;

namespace AnoMech.Scenarios.Ass;

// Whom the boss is on between its casts: it faces them, walks after them once they are out of its reach and
// swings at them. With one tank in the party that is the tank, and once they fall the next in line.
public sealed class ZelessAggro(SimWorld world, Func<SimEnemy?> boss)
{
    private const float WalkSpeed = 9f;
    // From the middle of the boss.
    private const float Reach = 9.5f;
    private const float StillInReach = Reach + 1.5f;
    private const float BetweenSwings = 3.04f;
    private const float FirstSwing = 2.9f;

    private static readonly PartyRole[] InLine = [PartyRole.MainTank, PartyRole.MeleeDpsA, PartyRole.PhysRangedDps, PartyRole.RegenHealer];

    private bool engaged;
    private bool stays;
    private bool swings;
    private float nextSwing;
    private (SimCharacter? Holder, bool Walks) told;

    public SimCharacter? Holder { get; private set; }

    public void Engage()
    {
        engaged = true;
        swings = true;
        nextSwing = FirstSwing;
    }

    // For the leaps: it stays where it lands.
    public void StayPut() => stays = true;

    // From its jump to the centre on.
    public void HoldStill() => (stays, swings) = (true, false);

    public void LetGo() => (stays, swings) = (false, true);

    public void Tick(float delta)
    {
        if (!engaged || boss() is not { IsActive: true, Dead: false, PacketSpawnPending: false } it) return;
        if (Holder is null || !Holder.IsAlive()) Take(it, InLine.Select(role => world.Party.Get(role)).FirstOrDefault(member => member.IsAlive()));
        if (told != (Holder, !stays))
        {
            told = (Holder, !stays);
            it.Follow(stays ? null : Holder, WalkSpeed, Reach - it.HitboxRadius - (Holder?.HitboxRadius ?? 0f));
        }
        if (Holder is not { } holder || !swings || it.IsCasting) return;
        nextSwing -= delta;
        if (nextSwing > 0f || Flat(it, holder) > StillInReach) return;
        nextSwing = BetweenSwings;
        it.Cast(Actions.AutoAttack, holder);
    }

    private void Take(SimEnemy it, SimCharacter? who)
    {
        Holder = who;
        it.ShowsWhoHasIt = true;
        it.SetTarget(who, follow: false);
    }

    private static float Flat(SimCharacter a, SimCharacter b)
        => MathF.Sqrt((a.Position.X - b.Position.X) * (a.Position.X - b.Position.X) + (a.Position.Z - b.Position.Z) * (a.Position.Z - b.Position.Z));
}
