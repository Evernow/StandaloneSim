using System;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Health;
using AnoMech.Core.Game;
using AnoMech.Core.Native.Implementations;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Core.UserActions.Jobs;

// Scholar's server state. The fairy itself is a real pet (PartyPets): its row in the client's own
// PetInfo says which is out and opens the client's own gates for its orders, whose statuses land around
// it when it acts (JobActions' Scholar table). Plus the Faerie Gauge, Seraph's timer, Dissipation's dismissal, Fey Union, the Galvanize barriers
// (Recitation, Emergency Tactics), Deployment Tactics, and what Seraphism and Sacred Soil give whoever is in reach.
// Runs between ManaHandler and JobActionHandler: Recitation and Emergency Tactics are read before
// the clears end them.
internal sealed unsafe class ScholarStateHandler : IUserActionHandler
{
    private const uint Adloquium = 185, Succor = 186, Concitation = 37013, Manifestation = 37015, Accession = 37016;
    private const uint SummonSeraph = 16545, Dissipation = 3587;
    private const uint EnergyDrain = 167, Lustrate = 189, SacredSoil = 188, Indomitability = 3583, Excogitation = 7434;
    private const uint Aetherpact = 7437, DissolveUnion = 7869, WhisperingDawn = 16537, FeyIllumination = 16538;
    private const uint FeyBlessing = 16543, DeploymentTactics = 3585;
    // The Pet rows the client's PetInfo holds for the fairies.
    private const byte EosRow = 6, SeraphRow = 15;

    private const ushort Galvanize = 297, Catalyze = 1918, EmergencyTactics = 792, RecitationStatus = 1896;
    private const ushort SeraphismStatus = 3884, SeraphismAura = 3885, FeyUnion = 1223;

    private const ushort SacredSoilAura = 299, DissipationStatus = 791;

    private const float SeraphSeconds = 22f, DismissSeconds = 30.6f, SeraphismRadius = 50f, DeploymentRadius = 30f, FeyUnionRange = 30f;
    private const float AuraSeconds = 5f, SacredSoilRadius = 15f;
    private const uint FeyUnionAction = 7438;
    // The union starts with the fairy's action. It drains on a beat of the server's own, not before UnionFirstDrain.
    private const float UnionDelay = 0.55f, UnionTickSeconds = 3f, UnionFirstDrain = 0.7f;
    private const int FaerieGaugeStep = 10, FaerieGaugeMax = 100, FaerieGaugeLevel = 70, SeraphCountsLevel = 80;
    // ClientStructs' DismissedFairy: the faerie Seraph stands in for or Dissipation sent away (Eos).
    private const byte DismissedEos = 6;

    private static Random rng => PartyHealth.Dice;
    private readonly Aura seraphism = new(), soil = new();
    private Placement soilSpot;
    private float seraphLeft, dismissedLeft, beat, unionAge, unionDue;
    // Whom the fairy is on its way to, and whom it is tethered to.
    private SimCharacter? unionComing, unionTarget, unionFairy;

    public void OnScenarioStart()
    {
        seraphLeft = dismissedLeft = beat = unionAge = unionDue = 0f;
        unionComing = unionTarget = unionFairy = null;
        seraphism.End();
        soil.End();
    }

    public void OnRotationStart()
    {
        if (PlayerJob.Current != JobId.Scholar || Plugin.Game?.Player is not { } player) return;
        seraphLeft = JobGaugeEdit.Snapshot().Scholar.SeraphTimer / 1000f;
        dismissedLeft = seraphLeft <= 0f && player.FindStatus(DissipationStatus) is { } dissipation ? dissipation.RemainingTime : 0f;
        soilSpot = player.Placement();
        EditGauge(g => g->DismissedFairy = seraphLeft > 0f || dismissedLeft > 0f ? DismissedEos : (byte)0);
    }

    public void OnTick(float deltaSeconds)
    {
        if (PlayerJob.Current != JobId.Scholar || Plugin.Game?.Player is not { } player) return;
        seraphism.TickAura(deltaSeconds, player, SeraphismStatus, SeraphismAura, AuraSeconds, SeraphismRadius);
        soil.TickAura(deltaSeconds, player, Natives.PlayerActionState.Level >= JobActions.SacredSoilUpgrade ? JobActions.SacredSoilRegenStatus : JobActions.SacredSoilStatus,
            SacredSoilAura, AuraSeconds, SacredSoilRadius, soilSpot);
        if (unionComing is { } next && (unionDue -= deltaSeconds) <= 0f) StartUnion(player, next);
        using var edit = JobGaugeEdit.Begin();
        var jgm = edit.Gauge;
        if (jgm == null) return;
        ref var g = ref jgm->Scholar;
        if (seraphLeft > 0f)
        {
            seraphLeft = MathF.Max(seraphLeft - deltaSeconds, 0f);
            if (seraphLeft == 0f && dismissedLeft == 0f) g.DismissedFairy = 0;
        }
        g.SeraphTimer = (short)(seraphLeft * 1000f);
        if (dismissedLeft > 0f)
        {
            dismissedLeft = MathF.Max(dismissedLeft - deltaSeconds, 0f);
            if (dismissedLeft == 0f) g.DismissedFairy = 0;
        }
        TickUnion(player, ref g, deltaSeconds);
    }

    private void TickUnion(SimPlayer player, ref FFXIVClientStructs.FFXIV.Client.Game.Gauge.ScholarGauge g, float dt)
    {
        beat += dt;
        var drains = beat >= UnionTickSeconds;
        if (drains) beat -= UnionTickSeconds;
        if (unionTarget is not { } target) return;
        // With the target, the Scholar or the fairy gone, so is the tether.
        if (!target.IsAlive() || !player.IsAlive() || unionFairy is { } fairy && !ReferenceEquals(FairyOf(player), fairy))
        {
            EndUnion();
            return;
        }
        unionAge += dt;
        // Out of the fairy's reach it goes on, healing and costing nothing.
        if (!drains || unionAge < UnionFirstDrain || !HealerParty.InRange(FairyOf(player) ?? player, target, FeyUnionRange)) return;
        g.FairyGauge = (byte)Math.Max(g.FairyGauge - FaerieGaugeStep, 0);
        if (g.FairyGauge == 0) EndUnion();
    }

    public void OnAction(ActionType actionType, uint actionId, ulong targetId, Vector3? location)
    {
        if (actionType != ActionType.Action || PlayerJob.Current != JobId.Scholar || Plugin.Game?.Player is not { } player) return;
        var ctx = new ActionContext(actionId, targetId, player, rng);
        switch (actionId)
        {
            case SummonSeraph:
                EndUnion();
                seraphLeft = SeraphSeconds;
                EditGauge(g => g->DismissedFairy = DismissedEos);
                break;
            case Dissipation:
                EndUnion();
                seraphLeft = 0f;
                dismissedLeft = DismissSeconds;
                EditGauge(g => g->DismissedFairy = DismissedEos);
                break;
            case EnergyDrain or Lustrate or SacredSoil or Indomitability or Excogitation:
                if (actionId == SacredSoil) soilSpot = player.SpotOf(location);
                if (Hit.Bit && FaerieGaugeFills()) EditGauge(g => g->FairyGauge = (byte)Math.Min(g->FairyGauge + FaerieGaugeStep, FaerieGaugeMax));
                break;
            case Aetherpact:
                unionComing = Plugin.Game.World.Party.ActiveMembers().FirstOrDefault(m => (ulong)m.GameObjectId == targetId) ?? player;
                unionDue = UnionDelay;
                break;
            case DissolveUnion:
                EndUnion();
                break;
            case WhisperingDawn or FeyIllumination or FeyBlessing:
                EndUnion();
                break;
            case Adloquium or Succor or Concitation or Manifestation or Accession:
                Barrier(player, ctx, actionId is Adloquium or Manifestation);
                break;
            case DeploymentTactics:
                Deploy(player, targetId);
                break;
        }
    }

    // "Increases when a faerie (or Seraph, from 80) is summoned and an Aetherflow action is
    // successfully executed while in combat."
    private static bool FaerieGaugeFills()
    {
        var level = Natives.PlayerActionState.Level;
        var row = Natives.PlayerActionState.PetRow;
        return level >= FaerieGaugeLevel && HealerParty.InCombat
            && (row == EosRow || row == SeraphRow && level >= SeraphCountsLevel);
    }

    // Emergency Tactics turns the next Galvanize (and Catalyze) into healing. A critical Adloquium or
    // Manifestation adds Catalyze.
    internal static void Barrier(SimCharacter player, ActionContext ctx, bool catalyzes)
    {
        if (player.HasStatus(EmergencyTactics))
        {
            player.RemoveStatus(EmergencyTactics);
            return;
        }
        new TargetStatusEffect(Galvanize, 30f).Apply(ctx);
        if (!catalyzes || ActionTargets.Friendly(ctx).FirstOrDefault() is not { } target) return;
        if (ActionResult.Collecting?.HealCrits(target) == true) new TargetStatusEffect(Catalyze, 30f).Apply(ctx);
    }

    // The target's own Galvanize from the Scholar, with its time left, onto the party around it.
    internal static void Deploy(SimCharacter player, ulong targetId)
    {
        var members = Plugin.Game?.World.Party.ActiveMembers().ToList() ?? [];
        var target = members.FirstOrDefault(m => (ulong)m.GameObjectId == targetId) ?? player;
        if (target.FindStatus(Galvanize) is not { } galvanize || galvanize.ShownSource != player.GameObjectId) return;
        var remaining = galvanize.RemainingTime;
        foreach (var member in members)
            if (!ReferenceEquals(member, target) && HealerParty.InRange(target, member, DeploymentRadius))
                member.AddStatus(Galvanize, remaining).ShownAsFrom(player);
    }

    private void StartUnion(SimPlayer player, SimCharacter target)
    {
        unionComing = null;
        if (!target.IsAlive()) return;
        // From the fairy, as Wrath's Aetherpact check reads it (status source = PetBuddy's object).
        unionFairy = FairyOf(player);
        var union = target.AddStatus(FeyUnion, 0f).ShownAsFrom(unionFairy ?? player);
        PeriodicTicks.Regen(player, target, union, Potencies.For((byte)JobId.Scholar, FeyUnionAction, Natives.PlayerActionState.Level)?.Hot ?? 0);
        unionTarget = target;
        unionAge = 0f;
    }

    private void EndUnion()
    {
        unionComing = null;
        unionTarget?.RemoveStatus(FeyUnion);
        unionTarget = null;
        unionFairy = null;
        if (Plugin.Game is { Player: { } player } game) game.World.Party.Pets.EndUnion(player);
    }

    private static SimCharacter? FairyOf(SimPlayer player) => Plugin.Game?.World.Party.Pets.PetOf(player);

    private static void EditGauge(GaugeEdit change)
    {
        using var edit = JobGaugeEdit.Begin();
        if (edit.Gauge != null) change(&edit.Gauge->Scholar);
    }

    private delegate void GaugeEdit(FFXIVClientStructs.FFXIV.Client.Game.Gauge.ScholarGauge* gauge);

    public uint? AdjustActionId(uint actionId)
        => actionId == Aetherpact && (unionTarget ?? unionComing) != null && PlayerJob.Current == JobId.Scholar ? DissolveUnion : null;
}
