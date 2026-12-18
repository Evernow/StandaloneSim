using System;
using System.Linq;
using AnoMech.Core.Native.Implementations;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Core.UserActions.Jobs;

// Scholar's server state. The fairy itself is a real pet (PartyPets): its row in the client's own
// PetInfo says which is out and opens the client's own gates for its orders, whose statuses land around
// it when it acts (JobActions' Scholar table). Plus the Faerie Gauge, Seraph's timer, Dissipation's dismissal, Fey Union, the Galvanize barriers
// (Recitation, Emergency Tactics), Recitation's free MP, Deployment Tactics and Seraphism's aura.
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

    private const float SeraphSeconds = 22f, DismissSeconds = 30f, SeraphismRadius = 50f, DeploymentRadius = 30f, FeyUnionRange = 30f;
    // Fey Union's "depleted by 10 periodically": its heal ticks, taken to be the 3 s server tick.
    private const float UnionTickSeconds = 3f;
    private const int FaerieGaugeStep = 10, FaerieGaugeMax = 100, FaerieGaugeLevel = 70, SeraphCountsLevel = 80;
    // ClientStructs' DismissedFairy: the faerie Dissipation sent away (Eos).
    private const byte DismissedEos = 6;

    private readonly ManaBeforePress mana = new();
    private readonly Random rng = new();
    private float seraphLeft, dismissedLeft, unionTick;
    private SimCharacter? unionTarget;

    public void OnScenarioStart()
    {
        seraphLeft = dismissedLeft = unionTick = 0f;
        unionTarget = null;
    }

    public void OnTick(float deltaSeconds)
    {
        if (PlayerJob.Current != JobId.Scholar || Plugin.Game?.Player is not { } player) return;
        mana.Track(player);
        HealerParty.SyncAura(player, SeraphismStatus, SeraphismAura, SeraphismRadius);
        using var edit = JobGaugeEdit.Begin();
        var jgm = edit.Gauge;
        if (jgm == null) return;
        ref var g = ref jgm->Scholar;
        if (seraphLeft > 0f)
        {
            seraphLeft = MathF.Max(seraphLeft - deltaSeconds, 0f);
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
        if (unionTarget is not { } target) return;
        if (!target.IsAlive() || !HealerParty.InRange(player, target, FeyUnionRange))
        {
            EndUnion();
            return;
        }
        unionTick += dt;
        if (unionTick < UnionTickSeconds) return;
        unionTick -= UnionTickSeconds;
        g.FairyGauge = (byte)Math.Max(g.FairyGauge - FaerieGaugeStep, 0);
        if (g.FairyGauge == 0) EndUnion();
    }

    public void OnAction(ActionType actionType, uint actionId, ulong targetId)
    {
        if (actionType != ActionType.Action || PlayerJob.Current != JobId.Scholar || Plugin.Game?.Player is not { } player) return;
        var ctx = new ActionContext(actionId, targetId, player, rng);
        var recitation = player.HasStatus(RecitationStatus);
        switch (actionId)
        {
            case SummonSeraph:
                EndUnion();
                seraphLeft = SeraphSeconds;
                break;
            case Dissipation:
                EndUnion();
                seraphLeft = 0f;
                dismissedLeft = DismissSeconds;
                EditGauge(g => g->DismissedFairy = DismissedEos);
                break;
            case EnergyDrain or Lustrate or SacredSoil or Indomitability or Excogitation:
                if (FaerieGaugeFills()) EditGauge(g => g->FairyGauge = (byte)Math.Min(g->FairyGauge + FaerieGaugeStep, FaerieGaugeMax));
                break;
            case Aetherpact:
                EditGauge(g => g->FairyGauge = (byte)Math.Max(g->FairyGauge - FaerieGaugeStep, 0));
                StartUnion(player, targetId);
                break;
            case DissolveUnion:
                EndUnion();
                break;
            case WhisperingDawn or FeyIllumination or FeyBlessing:
                EndUnion();
                break;
            case Adloquium or Succor or Concitation or Manifestation or Accession:
                if (recitation && actionId is Adloquium or Succor or Concitation) mana.Refund(player, actionId);
                Barrier(player, ctx, catalyze: recitation && actionId == Adloquium);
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

    // Emergency Tactics turns the next Galvanize (and Catalyze) into healing; Recitation's forced critical
    // adds Adloquium's Catalyze. Without it a critical's Catalyze depends on the player's stats: not modelled.
    private static void Barrier(SimPlayer player, ActionContext ctx, bool catalyze)
    {
        if (player.HasStatus(EmergencyTactics))
        {
            player.RemoveStatus(EmergencyTactics);
            return;
        }
        new TargetStatusEffect(Galvanize, 30f).Apply(ctx);
        if (catalyze) new TargetStatusEffect(Catalyze, 30f).Apply(ctx);
    }

    // The target's own Galvanize from the Scholar, with its time left, onto the party around it.
    private static void Deploy(SimPlayer player, ulong targetId)
    {
        var members = Plugin.Game?.World.Party.ActiveMembers().ToList() ?? [];
        var target = members.FirstOrDefault(m => (ulong)m.GameObjectId == targetId) ?? player;
        if (target.FindStatus(Galvanize) is not { } galvanize || galvanize.ShownSource != player.GameObjectId) return;
        var remaining = galvanize.RemainingTime;
        foreach (var member in members)
            if (!ReferenceEquals(member, target) && HealerParty.InRange(target, member, DeploymentRadius))
                member.AddStatus(Galvanize, remaining).ShownAsFrom(player);
    }

    private void StartUnion(SimPlayer player, ulong targetId)
    {
        EndUnion();
        var target = Plugin.Game?.World.Party.ActiveMembers().FirstOrDefault(m => (ulong)m.GameObjectId == targetId) ?? player;
        // From the fairy, as Wrath's Aetherpact check reads it (status source = PetBuddy's object).
        target.AddStatus(FeyUnion, 0f).ShownAsFrom((SimCharacter?)Plugin.Game?.World.Party.Pets.PetOf(player) ?? player);
        unionTarget = target;
        unionTick = 0f;
    }

    private void EndUnion()
    {
        unionTarget?.RemoveStatus(FeyUnion);
        unionTarget = null;
    }

    private static void EditGauge(GaugeEdit change)
    {
        using var edit = JobGaugeEdit.Begin();
        if (edit.Gauge != null) change(&edit.Gauge->Scholar);
    }

    private delegate void GaugeEdit(FFXIVClientStructs.FFXIV.Client.Game.Gauge.ScholarGauge* gauge);

    public uint? AdjustActionId(uint actionId)
        => actionId == Aetherpact && unionTarget != null && PlayerJob.Current == JobId.Scholar ? DissolveUnion : null;
}
