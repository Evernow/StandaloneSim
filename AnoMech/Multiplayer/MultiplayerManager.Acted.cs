using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Health;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Object;

namespace AnoMech.Multiplayer;

public sealed partial class MultiplayerManager
{
    // ---- A player's own actions ---------------------------------------------

    // Retail's lock for most actions. The seat's character moves by its player's poses, which
    // that player's own lock already holds back.
    private const float ActionAnimationLock = 0.6f;
    private const uint NoTargetId = 0xE0000000;

    // Every client's player shows its own actions itself (UserActions); the rest of the party sees
    // them on that player's seat, as the host shows them there.
    private void OnActed(PlayerAction action)
    {
        if (!running || MyClaimedRole is not { } seat) return;
        // A pet command: the host's own pets take the host's at once (PetHandler); a peer's go to the host.
        if (action.ActionType == ActionType.PetAction)
        {
            if (!IsHost && peerRunStarted)
                _ = Send(new ActedMessage(MyPeerId, action.Step, action.ActionType, action.ActionId, NoTargetId, 0f,
                    action.Location?.X, action.Location?.Y, action.Location?.Z));
            return;
        }
        if (action.ActionType != ActionType.Action) return;
        if (IsHost)
        {
            if (hostScenarioStarted) ShowAction(seat, action.Step, action.ActionId, ObjectIdOf(action.TargetId), action.CastSeconds, action.Location, action.Gave ?? []);
        }
        else if (peerRunStarted && replay is { } r)
            _ = Send(new ActedMessage(MyPeerId, action.Step, action.ActionType, action.ActionId, r.HostActorOfObject(action.TargetId), action.CastSeconds,
                action.Location?.X, action.Location?.Y, action.Location?.Z,
                action.Gave is { Count: > 0 } gave ? gave.Select(t => new EffectTargetPacket(r.HostActorOfObject((ulong)t.Id), t.Effects?.ToList())).ToList() : null));
    }

    // The host spawns every pet, so one that is out as this player's run starts is its to bring.
    internal void ReportPetOut(PetOut pet, ulong targetId)
    {
        if (IsHost || !running || !peerRunStarted || replay is not { } r) return;
        _ = Send(new ActedMessage(MyPeerId, PlayerActionStep.Resolved, ActionType.Action, pet.Action, r.HostActorOfObject(targetId), 0f,
            Before: new CalledBefore(pet.Age, pet.Strikes, pet.Kamaitachi)));
    }

    private void OnPeerPetOut(PartyRole seat, ActedMessage acted, CalledBefore before)
    {
        if (Plugin.Game.World.Party.Get(seat) is not { } member || member is not ISimPartyMember { ClassJob: var job }) return;
        if (!PetOut.BelongsTo(acted.ActionId, job))
        {
            DiagnosticLog.Warn($"[Multiplayer] Host: {seat} starts with the pet of action {acted.ActionId}, which its job has none of -- dropping.");
            return;
        }
        var pet = new PetOut(acted.ActionId, NetGuard.Clamp(before.Age, 0f, PetOut.Longest), Math.Clamp(before.Strikes, 0, PetOut.MostStrikes), before.Kamaitachi);
        Plugin.Game.World.Party.Pets.Resume(member, pet, (ulong)(HostObjectOf(acted.Target) ?? 0));
    }

    // Its own seat only, a player's action only, on a ground point only if it is area-targeted, as
    // the client reports one (LocalPlayerInputHooks).
    private void OnPeerActed(ActedMessage acted)
    {
        if (Session.RoleOf(acted.PeerId) is not { } seat || !running || !hostScenarioStarted) return;
        if (acted.ActionType == ActionType.PetAction)
        {
            OnPeerPetCommand(seat, acted);
            return;
        }
        if (acted.Before is { } before)
        {
            OnPeerPetOut(seat, acted, before);
            return;
        }
        if (!Enum.IsDefined(acted.Step) || acted.ActionType != ActionType.Action || !SimAssets.AllowAction(acted.ActionId, "a player's action")) return;
        var location = Natives.Data.Action(acted.ActionId)?.TargetArea == true
            ? NetGuard.TryPosition(acted.LocationX, acted.LocationY, acted.LocationZ)
            : null;
        LogActed(seat, acted);
        ShowAction(seat, acted.Step, acted.ActionId, HostObjectOf(acted.Target), NetGuard.Clamp(acted.CastSeconds, 0f, NetGuard.MaxPlayerCastSeconds), location, GivenBy(acted));
        if (acted.Step != PlayerActionStep.Interrupted && LimitBreakHandler.IsLimitBreak(acted.ActionId))
            OnPeerLimitBreak(seat, acted.Step, acted.ActionId, acted.Target, location);
        if (acted.Step != PlayerActionStep.Resolved || Plugin.Game.World.Party.Get(seat) is not { } member) return;
        PutUpShields(member, acted.ActionId, GivenBy(acted));
        var target = (ulong)(HostObjectOf(acted.Target) ?? member.GameObjectId);
        // The host spawns every pet: the seat's press is its pet's cue here.
        Plugin.Game.World.Party.Pets.OwnerAction(member, acted.ActionId, target, location);
        JobActions.ApplyShirk(member, acted.ActionId, target);
    }

    private static void LogActed(PartyRole seat, ActedMessage acted)
    {
        if (AutoAttackHandler.IsAutoAttack(acted.ActionId)) return;
        var target = HostCharacterOf(acted.Target) switch
        {
            ISimPartyMember member => $" on {member.Role}",
            SimEnemy enemy => $" on {enemy.DisplayName}",
            _ => "",
        };
        DiagnosticLog.Info($"[Multiplayer] Host: {seat}'s {Natives.Data.ActionName(acted.ActionId)} ({acted.ActionId}) {acted.Step}{target}.");
    }

    // Statuses, and heals where they give HP, on characters here.
    private static List<ActionEffectTarget> GivenBy(ActedMessage acted)
    {
        var gave = new List<ActionEffectTarget>();
        foreach (var target in NetGuard.Cap(acted.Gave, PacketReplay.MaxEffectTargets))
        {
            var entries = NetGuard.Cap(target.Effects, PacketReplay.MaxEntriesPerTarget).Where(e => e.GivesStatus && Natives.Data.Status(e.Value) is not null || e.IsHeal && Plugin.Game.World.Numbers is not null).ToList();
            if (entries.Count > 0 && HostObjectOf(target.Target) is { } id) gave.Add(new ActionEffectTarget(id, entries));
        }
        return gave;
    }

    // How much each holds; the status itself is reported on its own.
    private static void PutUpShields(SimCharacter member, uint actionId, IReadOnlyList<ActionEffectTarget> gave)
    {
        if (Plugin.Game.World is not { Numbers: { } numbers, Party.Health: { } health } || member is not ISimPartyMember { ClassJob: var job }) return;
        foreach (var target in gave)
        {
            if (HostCharacterWith(target.Id) is not ISimPartyMember and not null || HostCharacterWith(target.Id) is not { } who) continue;
            var healed = (target.Effects ?? []).FirstOrDefault(e => e.IsHeal).Amount;
            foreach (var status in (target.Effects ?? []).Where(e => e is { GivesStatus: true, AtSource: false }))
                if (Shields.Given(numbers, member, job, who, actionId, status.Value, healed) is > 0 and var amount) health.Shield(who, status.Value, amount);
        }
    }

    // PetAction rows 1-8 (Away, Heel, Place, Stay, Guard, Steady, Sic, Obey): the seat's own pet's
    // orders, Place's at its ground point.
    private const uint FirstPetCommand = 1, LastPetCommand = 8;

    private void OnPeerPetCommand(PartyRole seat, ActedMessage acted)
    {
        if (acted.ActionId is < FirstPetCommand or > LastPetCommand || Plugin.Game.World.Party.Get(seat) is not { } member) return;
        Plugin.Game.World.Party.Pets.Command(member, acted.ActionId, NetGuard.TryPosition(acted.LocationX, acted.LocationY, acted.LocationZ));
    }

    // As the server shows a seat's own action to the party: its cast bar, the cast's cancel, the
    // action with what it gave, an area-targeted one on its ground point. The seat's own client has shown it
    // already (PacketRecorder.ShownBy).
    private void ShowAction(PartyRole seat, PlayerActionStep step, uint actionId, GameObjectId? target, float castSeconds, Vector3? location,
        IReadOnlyList<ActionEffectTarget> gave)
    {
        if (recorder is not { } r || Plugin.Game.World.Party.Get(seat) is not { } member) return;
        Vector3? ground = location.HasValue ? Plugin.Game.World.Coordinates.ToLocal(location.Value) : null;
        var targets = gave;
        var sequence = 0u;
        r.ShownBy(seat, () =>
        {
            switch (step)
            {
                case PlayerActionStep.CastStarted:
                    member.Casting.NativeCast(actionId, ActionType.Action, 0f, castSeconds, interruptible: true, position: ground, targetId: target);
                    break;
                case PlayerActionStep.Resolved when ground is { } point:
                    sequence = member.Casting.NativeActionEffect(actionId, ActionAnimationLock, (ushort)actionId, 0, ActionType.Action, 0, position: point,
                        targets: gave.Count > 0 ? gave : null);
                    break;
                case PlayerActionStep.Resolved:
                    var at = target ?? member.GameObjectId;
                    var animationLock = AutoAttackHandler.IsAutoAttack(actionId) ? AutoAttackHandler.SwingLock : ActionAnimationLock;
                    // The hit plays on the target, whether it was given anything or not.
                    if (gave.All(t => t.Id != at)) targets = [new ActionEffectTarget(at), .. gave];
                    sequence = member.Casting.NativeActionEffect(actionId, animationLock, (ushort)actionId, 0, ActionType.Action, 0,
                        animationTargetId: at, targets: targets);
                    break;
                case PlayerActionStep.Interrupted:
                    member.Casting.Cancel(CastCancelReason.Silent);
                    break;
            }
        });
        if (sequence != 0 && gave.Count > 0) ConfirmGains(r, seat, member, sequence, targets);
    }

    // The EffectResults, which show each gain's text on whoever got it (ActionResult.Confirm).
    private void ConfirmGains(PacketRecorder r, PartyRole seat, SimCharacter member, uint sequence, IReadOnlyList<ActionEffectTarget> targets)
    {
        var selfOnly = targets.Count == 1 && targets[0].Id == member.GameObjectId;
        for (var i = 0; i < targets.Count; i++)
        {
            var (index, target) = ((byte)i, HostCharacterWith(targets[i].Id));
            foreach (var who in (targets[i].Effects ?? []).Select(e => e.AtSource ? member : target).OfType<SimCharacter>().Distinct())
            {
                var healed = (targets[i].Effects ?? []).Where(e => e.IsHeal && (e.AtSource ? member : target) == who).Sum(e => e.Amount);
                Plugin.Game.World.PressEvents.Add(ActionResult.ConfirmedAfter(index, selfOnly), () =>
                {
                    // The host's own press heals by itself.
                    if (healed > 0 && member is SimNetworkPuppet) Plugin.Game.World.Party.Health?.Heal(who, (uint)Math.Min(healed, NetGuard.MaxHp));
                    r.ShownBy(seat, () =>
                    {
                        if (who.Proxy is { Exists: true } proxy) proxy.ReceiveEffectResult(sequence, index, who.HealthNow);
                    }, onAll: true);
                });
            }
        }
    }

    // Peer: what our own client was told outside an ActionEffect.
    private void OnOwnGain(GameObjectId target, ushort statusId, ushort param)
    {
        if (!peerRunStarted || replay?.HostActorOfObject((ulong)target) is not { } actor || actor == PacketActor.None) return;
        _ = Send(new PeerGainedMessage(MyPeerId, actor, statusId, param));
    }

    private void OnPeerGained(PeerGainedMessage gained)
    {
        if (recorder is not { } r || Session.RoleOf(gained.PeerId) is not { } seat || !hostScenarioStarted) return;
        if (Natives.Data.Status(gained.StatusId) is null || HostCharacterOf(gained.Target) is not { IsActive: true } target) return;
        r.ShownBy(seat, () => target.ActorControl.GainEffect(gained.StatusId, gained.Param), onAll: true);
    }

    private static SimCharacter? HostCharacterWith(GameObjectId id)
        => Plugin.Game.World.Party.FilledSlots().Select(s => s.member).Concat(Plugin.Game.World.Children.OfType<SimEnemy>()).FirstOrDefault(c => c.GameObjectId == id);

    // A peer's limit break is the party's, resolved here as the host's own is: its ActorControls,
    // which the presser's client showed on its own player already, then the host's gauge spent and
    // the run told where it landed. Only the seat's own job's, at a level the host's gauge holds.
    private void OnPeerLimitBreak(PartyRole seat, PlayerActionStep step, uint actionId, uint target, Vector3? location)
    {
        var world = Plugin.Game.World;
        if (recorder is not { } r || world.Party.Get(seat) is not SimNetworkPuppet member || !member.IsAlive()) return;
        var level = LimitBreakHandler.LevelOf(member.ClassJob, actionId);
        if (level == 0 || level > world.Party.LimitBreak.FilledBars)
        {
            DiagnosticLog.Warn($"[Multiplayer] Host: {seat}'s limit break {actionId} is not its job's at a level the gauge holds -- dropping.");
            return;
        }
        switch (step)
        {
            case PlayerActionStep.CastStarted:
                r.ShownBy(seat, () => LimitBreakHandler.StartCast(world.Party, member, actionId));
                break;
            case PlayerActionStep.Resolved:
                r.ShownBy(seat, () => LimitBreakHandler.ResolveCast(world.Party, member, actionId, level));
                var ground = location is { } at ? world.Coordinates.ToLocal(at) : (Vector3?)null;
                LimitBreakHandler.Land(world, member, actionId, level, LimitBreakHandler.Aim(member, HostCharacterOf(target), ground));
                break;
        }
    }

    // A peer's target, as the host's packets name actors.
    private static SimCharacter? HostCharacterOf(uint actor)
    {
        if (PacketActor.IsSeat(actor, out var role)) return Plugin.Game.World.Party.Get(role);
        if (!PacketActor.IsSpawned(actor)) return null;
        return Plugin.Game.World.Children.OfType<SimEnemy>().FirstOrDefault(e => e.EntityId == actor);
    }

    private static GameObjectId? HostObjectOf(uint actor) => HostCharacterOf(actor)?.GameObjectId;

    private static GameObjectId? ObjectIdOf(ulong id)
        => (uint)id is 0 or NoTargetId ? null : new GameObjectId { ObjectId = (uint)id, Type = (byte)(id >> 32) };
}
