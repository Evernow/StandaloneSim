using AnoMech.Core.Native.Implementations.Pointers;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.UserActions;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Tests;

// The headless player's action state. By default there is no job gauge and no combo running, as for
// a player with no game client; a rotation test gives it a gauge and drives the combo and recasts the
// way the client keeps them.
internal sealed class FakePlayerActionState(FakeBattleCharas battleCharas) : IPlayerActionState
{
    private ActorGaugePacket gauge;
    private readonly Dictionary<int, (float Elapsed, float Total)> recasts = [];

    public IBattleCharaProxy Self => battleCharas.LocalPlayer;
    public byte ClassJob => battleCharas.Player.ClassJob;
    public byte Level { get; set; } = 100;

    public bool HasJobGauge { get; set; }

    public ActorGaugePacket Gauge
    {
        get
        {
            var packet = gauge;
            packet.ClassJobId = ClassJob;
            return packet;
        }
    }

    // The client counts its gauge's timers down (WHM's and SGE's fill rings up) on its own.
    private unsafe void CountGauge(float seconds)
    {
        var jgm = GaugeNow;
        var before = Gauge;
        milliseconds += seconds * 1000f;
        var step = (int)milliseconds;
        milliseconds -= step;
        void Down(ref ushort timer) => timer = (ushort)Math.Max(0, timer - step);
        void DownShort(ref short timer) => timer = (short)Math.Max(0, timer - step);
        switch ((JobId)ClassJob)
        {
            case JobId.Dragoon: DownShort(ref jgm.Dragoon.LotdTimer); break;
            case JobId.Monk: Down(ref jgm.Monk.BlitzTimeRemaining); break;
            case JobId.Summoner:
                Down(ref jgm.Summoner.SummonTimer);
                Down(ref jgm.Summoner.AttunementTimer);
                break;
            case JobId.Bard: Down(ref jgm.Bard.SongTimer); break;
            case JobId.DarkKnight:
                Down(ref jgm.DarkKnight.DarksideTimer);
                Down(ref jgm.DarkKnight.ShadowTimer);
                break;
            case JobId.Reaper: Down(ref jgm.Reaper.EnshroudedTimeRemaining); break;
            case JobId.Viper: Down(ref jgm.Viper.ReawakenedTimer); break;
            case JobId.Machinist:
                DownShort(ref jgm.Machinist.OverheatTimeRemaining);
                DownShort(ref jgm.Machinist.SummonTimeRemaining);
                break;
            default: return;
        }
        System.Buffer.MemoryCopy((byte*)&jgm + ActorGaugePacket.ManagerValuesOffset, before.Values, ActorGaugePacket.ValuesLength, ActorGaugePacket.ValuesLength);
        gauge = before;
    }

    private float milliseconds;

    // How many ActorGauge packets the client was sent.
    public int GaugePackets { get; private set; }

    public void SendGauge(ActorGaugePacket packet)
    {
        if (packet.ClassJobId != ClassJob) return;
        gauge = packet;
        GaugePackets++;
    }

    public uint ComboAction { get; set; }
    public float ComboTimer { get; set; }
    public void SetCombo(uint actionId, float seconds) => (ComboAction, ComboTimer) = (actionId, actionId == 0 ? 0f : seconds);

    // A plugin's GetAdjustedActionId hook, answering over the client's own (Native) when set.
    public Func<uint, uint>? Adjust { get; set; }
    public uint AdjustedActionId(uint actionId) => Adjust?.Invoke(actionId) ?? Native(actionId);

    // The client's own replacement: the id itself but for the Ninja's, decoded from the statuses the
    // client holds.
    public uint Native(uint actionId) => ClassJob is Rogue or Ninja ? NinjaNative(actionId) : actionId;

    private const byte Rogue = 29, Ninja = 30;

    // ffxiv_dx11 0x8F9750 outside PvP. Ten Chi Jin's (1186) and Mudra's (496) params are two bits a
    // sign in press order (Ten 1, Chi 2, Jin 3); Mudra or Kassatsu (497) turns a sign into its mudra
    // form. The gauge byte the client sets at a base sign's press, the third way in, its ActionEffect
    // clears in the same frame the sim sends Mudra, so it is left out.
    private uint NinjaNative(uint actionId)
    {
        var self = battleCharas.LocalPlayer;
        int? tenChiJin = self.FindStatus(1186)?.Param;
        var mudra = self.FindStatus(496)?.Param ?? 0;
        var kassatsu = self.FindStatus(497) is not null;
        var open = self.FindStatus(496) is not null || kassatsu;
        switch (actionId)
        {
            case 2259:
                if (tenChiJin is { } t) return t switch { 0 => 18873, 2 or 3 => 18876, 11 or 14 => 18879, _ => actionId };
                return open ? 18805 : actionId;
            case 2261:
                if (tenChiJin is { } c && (c switch { 0 => 18874u, 1 or 3 => 18877u, 7 or 13 => 18880u, _ => 0u }) is var chi and > 0) return chi;
                return open ? 18806 : actionId;
            case 2263:
                if (tenChiJin is { } j && (j switch { 0 => 18875u, 1 or 2 => 18878u, 6 or 9 => 18881u, _ => 0u }) is var jin and > 0) return jin;
                return open ? 18807 : actionId;
            case 2260:
                if (tenChiJin is not null) return actionId;
                return mudra switch
                {
                    0 => actionId,
                    1 or 2 or 3 => 2265u,
                    9 or 11 => 2267u,
                    27 or 30 => 2269u,
                    45 or 39 => 2270u,
                    57 or 54 => 2271u,
                    6 or 7 => kassatsu && Level >= EnhancedKassatsu ? 16491u : 2266u,
                    13 or 14 => kassatsu && Level >= EnhancedKassatsu ? 16492u : 2268u,
                    _ => 2272u,
                };
            default:
                return actionId;
        }
    }

    // Trait 250.
    private const byte EnhancedKassatsu = 76;

    // 572 when the pet the client holds doesn't meet the action's pet requirement, then 582 while the
    // group has no charge left, as the client refuses them.
    public uint ActionStatus(ActionType actionType, uint actionId, bool checkRecast)
    {
        if (battleCharas.StuckCasting) return CastingRefusal;
        if (actionType == ActionType.Action && Natives.Data.Action(actionId) is { } gated && !PetRequirementMet(gated)) return PetRefusal;
        return checkRecast && Recast(RecastGroup(actionId)) is { Total: > 0f } r && Natives.Data.Action(actionId) is { } row
            && r.Elapsed < r.Total / Math.Max(1, (int)row.MaxCharges) ? 582u : 0u;
    }

    // LogMessage 579, the client's refusal while it takes the player to be casting.
    public const uint CastingRefusal = 579;

    // LogMessage 572, the client's refusal for an unmet pet requirement.
    public const uint PetRefusal = 572;

    public byte PetRow => battleCharas.Buddy.PetRow;
    public uint PetEntityId => battleCharas.Buddy.PetEntityId;

    // The client's pet gate (ActionManager, switched on the row's SecondaryCostType; every case reads
    // PetInfo.Pet->DataId), for the cases its disassembly spells out. 66 / 92 / 116 (Carbuncle out)
    // and 93 / 144 (Phoenix / Solar Bahamut out, as 65 is for Bahamut) are UNVERIFIED readings: the
    // first are what the summoner's lifted refusals took them to be. Any other type isn't gated here.
    private bool PetRequirementMet(ActionRow row)
    {
        var pet = PetRow;
        var v = row.SecondaryCostValue;
        bool Fairyish() => v == 0 ? pet != 0 && pet is not (10 or 12 or 14 or 15 or 46) : pet != 0;
        return row.SecondaryCostType switch
        {
            33 or 39 or 40 => Fairyish(),
            94 => pet == 15 == (v != 0),
            102 => battleCharas.Player.InCombat && Fairyish(),
            77 => pet is not (0 or 15) && GaugeNow.Scholar.FairyGauge >= v,
            65 => pet is 10 or 12,
            100 => pet is 0 or 23,
            115 => pet == 23,
            143 => ((byte)GaugeNow.Summoner.AetherFlags & 8) != 0 && pet == 23,
            66 or 92 or 116 => pet == 23,
            93 => pet == 14,
            144 => pet == 46,
            _ => true,
        };
    }

    private static FFXIVClientStructs.FFXIV.Client.Game.JobGaugeManager GaugeNow => AnoMech.Core.Native.Implementations.JobGaugeEdit.Snapshot();

    public int RecastGroup(uint actionId)
        => Natives.Data.Action(actionId) is { CooldownGroup: > 0 } row ? row.CooldownGroup - 1 : -1;

    public (float Elapsed, float Total) Recast(int group) => recasts.GetValueOrDefault(group);

    // The client starting a group's recast when the player uses an action in it: a charge action's
    // group runs for every charge, and a use spends one of what has come back.
    public void StartRecast(int group, float recast, int maxCharges = 1)
    {
        var total = recast * Math.Max(1, maxCharges);
        recasts[group] = recasts.TryGetValue(group, out var running) && running.Total > 0f
            ? (Math.Max(running.Elapsed - recast, 0f), total)
            : (total - recast, total);
    }

    // The client counting every recast down; one that ends leaves the group free.
    public void Tick(float seconds)
    {
        if (HasJobGauge) CountGauge(seconds);
        foreach (var group in recasts.Keys.ToList())
        {
            var (elapsed, total) = recasts[group];
            if (elapsed + seconds >= total) recasts.Remove(group);
            else recasts[group] = (elapsed + seconds, total);
        }
    }

    public void AdvanceRecast(int group, float seconds)
    {
        if (!recasts.TryGetValue(group, out var recast) || recast.Total <= 0f) return;
        recasts[group] = (Math.Min(recast.Elapsed + seconds, recast.Total), recast.Total);
    }

    public void SetRecast(int group, uint actionId, float seconds) => recasts[group] = (0f, seconds);

    public void ClearRecasts() => recasts.Clear();

    public ushort LastActionSequence { get; set; }

    // The sheet's cost unless a test says otherwise, and none for what the client knows to be free now
    // (ffxiv_dx11's cost function, asked with statuses in mind); its other modifiers aren't modelled.
    public Func<uint, uint>? Cost { get; set; }

    public uint MpCost(uint actionId)
        => Free(actionId) ? 0u : Cost?.Invoke(actionId) ?? (Natives.Data.Action(actionId) is { PrimaryCostType: 3 } row ? row.PrimaryCostValue * 100u : 0u);

    private bool Free(uint actionId)
    {
        bool Has(ushort status) => battleCharas.LocalPlayer.FindStatus(status) is not null;
        return actionId switch
        {
            135 when Has(155) => true,                                                        // Cure II under Freecure
            152 when Has(165) => true,                                                        // Fire III under Firestarter
            185 or 186 or 3583 or 7434 or 37013 when Has(1896) => true,                       // under Recitation
            16466 or 16467 or 16469 or 16470 => GaugeNow.DarkKnight.DarkArtsState != 0,       // under Dark Arts
            _ => Natives.Data.Action(actionId) is { ActionCategory: 2 } && battleCharas.LocalPlayer.FindStatus(1217)?.Param == unchecked((ushort)-100),   // Thin Air: its value is the percent
        };
    }

    public int Haste { get; private set; } = 100;
    public void SendHaste(int percent) => Haste = percent;

    // None unless a test gives the player some.
    public int Piety { get; set; }

    // None unless a test gives the player some: the formula then takes the level's representative.
    public Dictionary<int, int> Attributes { get; } = [];
    public int Attribute(int attribute) => Attributes.GetValueOrDefault(attribute);

    public byte GearLevel { get; set; } = 100;

    public IBattleCharaProxy Direct(IBattleCharaProxy proxy) => proxy.Slot < 0 ? battleCharas.LocalPlayer : new FakeBattleChara(battleCharas, proxy.Slot);
}
