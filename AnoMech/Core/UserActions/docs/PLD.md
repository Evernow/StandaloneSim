# Paladin (PLD)

_✅ works · ⚠️ partial · ❌ not simulated · ➖ nothing to simulate (pure damage/heal, or a native game button-swap)._

Covered at the ultimates' sync levels 70 / 80 / 90 / 100 by `PaladinRotationTests`. Statuses carry the player as
their source. MP: the client's own cost is spent per press (`ManaHandler`; Divine Magic Mastery's halving is the
client's), and the restores below are added by the action.

## Actions
| Action | ID | Status | Note |
|--------|----|:------:|------|
| Fast Blade | 9 | ➖ | Combo advancement is generic. |
| Fight or Flight | 20 | ✅ | Fight or Flight (76) 20 s + Goring Blade Ready (3847) 30 s. |
| Riot Blade | 15 | ✅ | Combo bonus: +1000 MP (Chivalry, 58). |
| Total Eclipse | 7381 | ➖ | AoE combo starter. |
| Shield Bash | 16 | ⚠️ | Stun on a stunnable target not applied (bosses are immune). |
| Iron Will | 28 | ✅ | Iron Will (79), permanent; reuse ends it. The client swaps the button off the status. |
| Release Iron Will | 32065 | ✅ | Removes Iron Will (79). |
| Shield Lob | 24 | ➖ | Ranged enmity. |
| Spirits Within | 29 | ✅ | +500 MP (58). |
| Sheltron | 3542 | ✅ | Sheltron (1856) 4 s, 6 s from 74 (Enhanced Sheltron); 50 Oath. |
| Sentinel | 17 | ✅ | Sentinel (74) 15 s. |
| Prominence | 16457 | ✅ | Combo bonus from 72 (Enhanced Prominence): Divine Might (2673) + 500 MP; nothing at 70. |
| Cover | 27 | ✅ | Cover (80) on self + Covered (81) on the target, 12 s; 50 Oath. |
| Circle of Scorn | 23 | ✅ | DoT (248) 15 s on every enemy within 5 y. |
| Hallowed Ground | 30 | ✅ | Hallowed Ground (82) 10 s. |
| Bulwark | 22 | ✅ | Bulwark (77) 10 s. |
| Goring Blade | 3538 | ✅ | Consumes Goring Blade Ready (3847). |
| Divine Veil | 3540 | ✅ | Divine Veil (1362) 30 s on the party within 30 y. |
| Clemency | 3541 | ✅ | Spends a Requiescat stack (Requiescat: spells need no cast time). |
| Royal Authority | 3539 | ✅ | Combo bonus: Divine Might (2673); Atonement Ready (1902) from 76 (Sword Oath). |
| Intervention | 7382 | ✅ | Intervention (1174) on the target, 6 s; from 82, 8 s + Knight's Resolve (2675) 4 s + Knight's Benediction (2676) 12 s on the target. 50 Oath. |
| Holy Spirit | 7384 | ✅ | Spends Divine Might when held, else one Requiescat stack. |
| Intervene | 16461 | ➖ | Gap closer, native charges. |
| Requiescat | 7383 | ✅ | Requiescat (1368, 4 stk) 30 s; Confiteor Ready (3019) from 80. |
| Passage of Arms | 7385 | ⚠️ | Passage of Arms (1175) 18 s, ended by the paladin's next action, movement, a jump or a turn (`PaladinStateHandler`). Arms Up (1176) on party members in the cone and the auto-attack cancel are not simulated. |
| Holy Circle | 16458 | ✅ | As Holy Spirit. |
| Atonement | 16460 | ✅ | Consumes Atonement Ready (1902), grants Supplication Ready (3827); +400 MP. |
| Supplication | 36918 | ✅ | Consumes 3827, grants Sepulchre Ready (3828); +400 MP. |
| Sepulchre | 36919 | ✅ | Consumes 3828; +400 MP. |
| Confiteor | 16459 | ✅ | Consumes Confiteor Ready (3019) + a Requiescat stack; from 90 sets the route step to 1. At 80 it opens no route. |
| Holy Sheltron | 25746 | ✅ | Holy Sheltron (2674) 8 s + Knight's Resolve (2675) 4 s + Knight's Benediction (2676) 12 s; 50 Oath. |
| Expiacion | 25747 | ✅ | +500 MP. |
| Blade of Faith | 25748 | ✅ | Spends a Requiescat stack; route step 2. No linear-combo marker (the route keeps the combo). |
| Blade of Truth | 25749 | ✅ | Spends a Requiescat stack; route step 3. |
| Blade of Valor | 25750 | ✅ | Spends a Requiescat stack; ends the route; Blade of Honor Ready (3831) only at 100. |
| Guardian | 36920 | ✅ | Guardian (3829) + Guardian's Will (3830) 15 s. |
| Imperator | 36921 | ✅ | Requiescat (1368, 4 stk) + Confiteor Ready (3019). |
| Blade of Honor | 36922 | ✅ | Consumes Blade of Honor Ready (3831). |

## Traits
Oath Mastery: +5 Oath per landed auto-attack; Oath is seeded to 100 at scenario start. The level-gated traits
(Chivalry 58, Divine Magic Mastery 64, Enhanced Prominence 72, Enhanced Sheltron 74, Sword Oath 76, Enhanced
Requiescat 80, Enhanced Intervention 82, Enhanced Blade of Valor 100) are gated in their action rows; the Confiteor
route itself starts at 90 (Blade of Faith's level).

## Role actions
Rampart, Reprisal, Arm's Length, Provoke: `Roles.cs`. Low Blow's stun, Interject, Shirk: not simulated.

## Unverified / not simulated
- **MP restores** are The Balance's numbers (the 7.x tooltips only say "Restores MP"): Riot Blade 1000, Spirits
  Within / Expiacion 500, Atonement / Supplication / Sepulchre 400, Prominence 500.
- **Confiteor route**: no combo marker for Confiteor or the Blades (the route is the gauge step only); step values
  1/2/3/0 match VBM. Its window is the sim's 30 s decay (UNVERIFIED); `ConfiteorComboTimer` is never written.
  Wrath's `NextConfiteorBlade` keys on `ComboAction == Confiteor / Blade of Faith / Blade of Truth` before falling
  back to `OriginalHook(Confiteor)`, and a comment says Fast Blade "breaks Cofefe combo": both hint that retail
  sets a combo marker for the route and that Fast Blade ends it. The sheet (PreservesCombo) and The Balance ("Does
  not Interrupt Royal Authority combo") say otherwise; the sim keeps the gauge-only route. UNVERIFIED.
- **Intervention's status**: 1174 (RSR, the existing sim); Wrath names 2020. UNVERIFIED which one retail applies.
- **Passage of Arms**: Arms Up's cone geometry is unknown, so party members get nothing; the auto-attack cancel is
  left to the client.
- Shield Bash / Low Blow stun on non-immune targets.
