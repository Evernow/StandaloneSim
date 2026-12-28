using AnoMech.Core.Native.Implementations;
using AnoMech.Core.Native.Interfaces;
using System;
using System.Collections.Generic;
using AnoMech.Core.Game;
using AnoMech.Core.SimObjects;
using AnoMech.Core.SimObjects.Pets;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Gauge;

namespace AnoMech.Core.UserActions.Jobs;

// Mudras, Ninjutsu, Ten Chi Jin and Higi. The client turns Ten/Chi/Jin and Ninjutsu into their forms
// itself (ActionManager.GetAdjustedActionId, ffxiv_dx11 0x8F9750) from Mudra's and Ten Chi Jin's params
// and Kassatsu, and allows the mudra forms while Mudra or Kassatsu is up: the handler keeps the signs
// and sends those params as the server does. The Higi forms it swaps and allows itself.
internal sealed unsafe class NinjaStateHandler : IUserActionHandler
{
    private const uint Ten = 2259, Chi = 2261, Jin = 2263, Ninjutsu = 2260, TenChiJin = 7403;
    private const uint TenMudra = 18805, ChiMudra = 18806, JinMudra = 18807;
    private const uint FumaShuriken = 2265, Raiton = 2267, RabbitMedium = 2272;
    private const uint GokaMekkyaku = 16491, HyoshoRanryu = 16492;
    private const uint TenChiJinRaiton = 18877;
    private const uint ForkedRaiju = 25777, FleetingRaiju = 25778;
    private const uint HellfrogMedium = 7401, Bhavacakra = 7402, DeathfrogMedium = 36959, ZeshoMeppo = 36960;

    // Ten Chi Jin's jutsu, by how many it has spent and then by Ten/Chi/Jin.
    private static readonly uint[][] TenChiJinJutsu =
    [
        [18873, 18874, 18875],
        [18876, 18877, 18878],
        [18879, 18880, 18881],
    ];

    private const ushort MudraStatus = 496;
    private const ushort KassatsuStatus = 497;
    private const ushort TenChiJinStatus = 1186;
    private const ushort HigiStatus = 3850;
    private const int HigiFormNinki = 50;
    private const ushort RaijuReadyStatus = 2690;
    private const ushort BunshinStatus = 1954;
    // Later signs keep the first's clock; a broken sequence shows 255 for a fresh 5 s.
    private const float MudraSeconds = 6f, FailedMudraSeconds = 5f;
    private const float RaijuReadySeconds = 30f;
    private const int EnhancedRaitonLevel = 90;
    private const uint ThrowingDagger = 2247, PhantomKamaitachi = 25774;
    // Hollow Nozuchi: the shadow's or a Katon-like attack while Doton lies there.
    private const uint Katon = 2266, HakkeMujinsatsu = 16488, HollowNozuchi = 25776;
    private static readonly uint[] Dotons = [2270, 18880];
    private const ushort DotonStatus = 501;
    private const int HollowNozuchiLevel = 86;
    private const float HollowNozuchiAfter = 0.27f;
    // A failed (Rabbit Medium) sequence.
    private const ushort FailedMudraParam = 255;

    // Raiju Ready ends on any melee weaponskill (Enhanced Raiton): not the ranged ones, not the Raiju, which spend a stack each.
    private static readonly MeleeWeaponskillPredicate EndsRaiju = new(ThrowingDagger, PhantomKamaitachi, ForkedRaiju, FleetingRaiju);
    // The shadow strikes with every weaponskill but Phantom Kamaitachi, its own attack.
    private static readonly MeleeWeaponskillPredicate ShadowFollows = new(PhantomKamaitachi);

    // Ten = 1, Chi = 2, Jin = 3, in the order pressed.
    private readonly List<int> mudras = [];
    private float mudraLeft;
    // Another action came between the mudras and Ninjutsu: it fails (Ninjutsu tooltip).
    private bool mudrasBroken;
    // A sign repeated: the sequence fails as it stands, whatever is pressed next.
    private bool mudrasClosed;
    private Placement doton;
    private readonly List<int> tenChiJinSpent = [];

    public void OnScenarioStart()
    {
        ClearMudras();
        tenChiJinSpent.Clear();
    }

    public void OnTick(float deltaSeconds)
    {
        if (mudras.Count == 0) return;
        mudraLeft -= deltaSeconds;
        if (mudraLeft <= 0f) ClearMudras();
    }

    // Retail swaps them only once Higi is up and the Ninki for them is there.
    public uint? AdjustActionId(uint actionId)
        => PlayerJob.Current == JobId.Ninja && actionId is (HellfrogMedium or Bhavacakra) && HasStatus(HigiStatus) && Ninki() >= HigiFormNinki
            ? actionId == HellfrogMedium ? DeathfrogMedium : ZeshoMeppo
            : null;

    // The client checks a pressed button's own action, which may be refused (Bhavacakra under Higi)
    // where the form the handler swapped it to isn't: answer for that one. The forms themselves are
    // refused outright, so the handler keeps their rule: under Higi with the Ninki for them.
    public uint? AdjustActionStatus(ActionType actionType, uint actionId, bool checkRecast)
    {
        if (actionType != ActionType.Action || PlayerJob.Current != JobId.Ninja) return null;
        var state = Natives.PlayerActionState;
        if (AdjustActionId(actionId) is { } swapped && swapped != actionId)
            return state.ActionStatus(ActionType.Action, swapped, checkRecast);
        if (actionId is not (DeathfrogMedium or ZeshoMeppo) || !HasStatus(HigiStatus) || Ninki() < HigiFormNinki) return null;
        return checkRecast && state.Recast(state.RecastGroup(actionId)).Total > 0f ? null : 0u;
    }

    public void OnAction(ActionType actionType, uint actionId)
    {
        if (actionType != ActionType.Action || PlayerJob.Current != JobId.Ninja || Plugin.Game?.Player is not { } player) return;
        if (EndsRaiju.Matches(actionId)) player.RemoveStatus(RaijuReadyStatus);
        if (ShadowFollows.Matches(actionId) && player.HasStatus(BunshinStatus))
        {
            player.RemoveStatus(BunshinStatus, stacks: 1);
            if (Hit.Bit && PartyPets.ShadowAttackOf(actionId) is { } shadow) JobActions.NinShadowHit(player, shadow.ActionId);
        }
        if (Array.IndexOf(Dotons, actionId) >= 0) doton = player.Placement();
        else if (CallsNozuchi(actionId, player)) Plugin.Game.World.PressEvents.Add(HollowNozuchiAfter, () => ActionEffectHandler.Follow(HollowNozuchi, doton));
        if (mudras.Count > 0 && !mudrasClosed && Mudra(actionId) is null && !IsJutsu(actionId) && actionId != Ninjutsu && TenChiJinMudra(actionId) is null)
        {
            if (!mudrasBroken) mudraLeft = FailedMudraSeconds;
            mudrasBroken = true;
            ShowMudras(player);
        }
        if (actionId == TenChiJin)
        {
            ClearMudras();
            tenChiJinSpent.Clear();
        }
        else if (TenChiJinMudra(actionId) is { } spent)
        {
            if (tenChiJinSpent.Contains(spent)) return;
            tenChiJinSpent.Add(spent);
            if (actionId == TenChiJinRaiton) GrantRaijuReady(player);
            if (tenChiJinSpent.Count == TenChiJinJutsu.Length) player.RemoveStatus(TenChiJinStatus);
            else if (player.FindStatus(TenChiJinStatus) is { } tenChiJin)
                player.AddStatus(TenChiJinStatus, tenChiJin.RemainingTime, Encode(tenChiJinSpent)).ShownAsFrom(player);
        }
        // "Only ninjutsu available while active": a mudra under Ten Chi Jin signs nothing.
        else if (Mudra(actionId) is { } mudra && !InTenChiJin())
        {
            if (mudrasClosed) return;
            if (mudras.Count == 0) mudraLeft = MudraSeconds;
            mudrasClosed = mudras.Contains(mudra);
            mudras.Add(mudra);
            ShowMudras(player);
        }
        else if (IsJutsu(actionId))
        {
            ClearMudras();
            player.RemoveStatus(KassatsuStatus);
            if (actionId == Raiton) GrantRaijuReady(player);
        }
    }

    private static bool CallsNozuchi(uint actionId, SimPlayer player)
        => (actionId is PhantomKamaitachi or Katon or GokaMekkyaku || actionId == HakkeMujinsatsu && PlayerCombo.IsActiveContinuation(actionId))
           && Natives.PlayerActionState.Level >= HollowNozuchiLevel && player.FindStatus(DotonStatus) is { Landed: true };

    // Mudra's param, in the same update as the sign's action effect: each sign in 2 bits, in order.
    private void ShowMudras(SimCharacter player)
        => player.AddStatus(MudraStatus, mudraLeft, Failed() ? FailedMudraParam : Encode(mudras)).ShownAsFrom(player);

    private static ushort Encode(List<int> signs)
    {
        var param = 0;
        for (var k = 0; k < signs.Count; k++) param |= signs[k] << (2 * k);
        return (ushort)param;
    }

    private bool Failed() => mudrasBroken || mudras.Count > 3;

    private bool InTenChiJin()
    {
        if (HasStatus(TenChiJinStatus)) return true;
        tenChiJinSpent.Clear();
        return false;
    }

    private static void GrantRaijuReady(SimCharacter player)
    {
        if (Natives.PlayerActionState.Level >= EnhancedRaitonLevel && Hit.Landed) player.AddStatus(RaijuReadyStatus, RaijuReadySeconds).ShownAsFrom(player);
    }

    private static int? Mudra(uint actionId) => actionId switch
    {
        Ten or TenMudra => 1,
        Chi or ChiMudra => 2,
        Jin or JinMudra => 3,
        _ => null,
    };

    // The mudra a Ten Chi Jin jutsu spends.
    private static int? TenChiJinMudra(uint actionId)
    {
        foreach (var step in TenChiJinJutsu)
            if (Array.IndexOf(step, actionId) is >= 0 and var mudra) return mudra + 1;
        return null;
    }

    private static bool IsJutsu(uint actionId)
        => actionId is >= FumaShuriken and <= RabbitMedium or GokaMekkyaku or HyoshoRanryu;

    private static bool HasStatus(ushort status) => Plugin.Game?.Player is { } player && player.HasStatus(status);

    private static int Ninki()
    {
        var jgm = JobGaugeEdit.Peek();
        return jgm == null ? 0 : jgm->Ninja.Ninki;
    }

    private void ClearMudras()
    {
        mudras.Clear();
        mudraLeft = 0f;
        mudrasBroken = mudrasClosed = false;
        Plugin.Game?.Player?.RemoveStatus(MudraStatus);
    }
}
