# Paladin (PLD)

_✅ works · ⚠️ partial · ❌ not simulated · ➖ nothing to simulate (pure damage/heal, or a native game button-swap)._

Covered at the ultimates' sync levels 70 / 80 / 90 / 100 by `PaladinRotationTests`. Statuses carry the player as
their source. MP: the client's own cost is spent per press (`ManaHandler`; Divine Magic Mastery's halving is the
client's), and the restores below are added by the action.

A press that hits nobody gives nothing. An immune enemy still gives Requiescat and Confiteor Ready, and the Atonement
and Confiteor routes go on; the MP, Divine Might, Atonement Ready, the DoT and the Oath need one that isn't immune.
What a press spends is spent either way.

## Actions
| Action | ID | Status | Note |
|--------|----|:------:|------|
| Fast Blade | 9 | ✅ | Ends the Confiteor route. |
| Fight or Flight | 20 | ✅ | Fight or Flight (76) 20 s + Goring Blade Ready (3847) 30 s. |
| Riot Blade | 15 | ✅ | Combo bonus: +1000 MP (Chivalry, 58). Ends the Confiteor route. |
| Total Eclipse | 7381 | ✅ | AoE combo starter. Ends the Confiteor route. |
| Shield Bash | 16 | ⚠️ | Ends the weaponskill combo. Stun on a stunnable target not applied (bosses are immune). |
| Iron Will | 28 | ✅ | Iron Will (79), permanent; reuse ends it. The client swaps the button off the status. |
| Release Iron Will | 32065 | ✅ | Removes Iron Will (79). |
| Shield Lob | 24 | ➖ | Ranged enmity. |
| Spirits Within | 29 | ✅ | +500 MP (58). |
| Sheltron | 3542 | ✅ | Sheltron (1856) 4 s, 6 s from 74 (Enhanced Sheltron); 50 Oath. |
| Sentinel | 17 | ✅ | Sentinel (74) 15 s. |
| Prominence | 16457 | ✅ | Combo bonus from 72 (Enhanced Prominence): Divine Might (2673) + 1000 MP; nothing at 70. Ends the Confiteor route. |
| Cover | 27 | ✅ | Cover (80) on self + Covered (81) on the target, 12 s; 50 Oath. |
| Circle of Scorn | 23 | ✅ | DoT (248) 15 s on every enemy within 5 y. |
| Hallowed Ground | 30 | ✅ | Hallowed Ground (82) 10 s. |
| Bulwark | 22 | ✅ | Bulwark (77) 10 s. |
| Goring Blade | 3538 | ✅ | Consumes Goring Blade Ready (3847). |
| Divine Veil | 3540 | ✅ | Divine Veil (1362) 30 s on the party within 30 y. |
| Clemency | 3541 | ✅ | Spends a Requiescat stack (Requiescat: spells need no cast time). |
| Royal Authority | 3539 | ✅ | Combo bonus: Divine Might (2673) from 64; Atonement Ready (1902) from 76 (Sword Oath). Ends the Confiteor route. |
| Intervention | 7382 | ✅ | Intervention (1174) on the target, 6 s; from 82, 8 s + Knight's Resolve (2675) 4 s + Knight's Benediction (2676) 12 s on the target. 50 Oath. |
| Holy Spirit | 7384 | ✅ | Spends Divine Might when held, else one Requiescat stack. |
| Intervene | 16461 | ➖ | Gap closer, native charges. |
| Requiescat | 7383 | ✅ | Requiescat (1368, 4 stk) 30 s; Confiteor Ready (3019) from 80. |
| Passage of Arms | 7385 | ⚠️ | Passage of Arms (1175) 18 s, ended by the paladin's next action, movement, a jump or a turn (`PaladinStateHandler`). It holds the auto-attacks while it is up. Arms Up (1176) on party members in the cone: with real HP only (`AutoHeals`). |
| Holy Circle | 16458 | ✅ | As Holy Spirit. |
| Atonement | 16460 | ✅ | Consumes Atonement Ready (1902), grants Supplication Ready (3827); +400 MP. |
| Supplication | 36918 | ✅ | Consumes 3827, grants Sepulchre Ready (3828); +400 MP. |
| Sepulchre | 36919 | ✅ | Consumes 3828; +400 MP. |
| Confiteor | 16459 | ✅ | Consumes Confiteor Ready (3019) + a Requiescat stack; from 90 sets the route step to 1. At 80 it opens no route. The step ends 30 s after the last action of the route (`ConfiteorComboTimer` counts it down). |
| Holy Sheltron | 25746 | ✅ | Holy Sheltron (2674) 8 s + Knight's Resolve (2675) 4 s + Knight's Benediction (2676) 12 s; 50 Oath. |
| Expiacion | 25747 | ✅ | +500 MP. |
| Blade of Faith | 25748 | ✅ | Spends a Requiescat stack; route step 2. No linear-combo marker (the route keeps the combo). |
| Blade of Truth | 25749 | ✅ | Spends a Requiescat stack; route step 3. |
| Blade of Valor | 25750 | ✅ | Spends a Requiescat stack; ends the route; Blade of Honor Ready (3831) only at 100. |
| Guardian | 36920 | ✅ | Guardian (3829) + Guardian's Will (3830) 15 s. |
| Imperator | 36921 | ✅ | Requiescat (1368, 4 stk) + Confiteor Ready (3019). |
| Blade of Honor | 36922 | ✅ | Consumes Blade of Honor Ready (3831). |

## Traits
Oath Mastery: +5 Oath per auto-attack that lands on an enemy that isn't immune; Oath is seeded to 100 at scenario start. The level-gated traits
(Chivalry 58, Divine Magic Mastery 64, Enhanced Prominence 72, Enhanced Sheltron 74, Sword Oath 76, Enhanced
Requiescat 80, Enhanced Intervention 82, Enhanced Blade of Valor 100) are gated in their action rows; the Confiteor
route itself starts at 90 (Blade of Faith's level).

## Role actions
Rampart, Reprisal, Arm's Length, Provoke: `Roles.cs`. Low Blow's stun, Interject, Shirk: not simulated.

## Unverified / not simulated
- **What ends the Confiteor route**: Royal Authority does in real play; Fast Blade, Riot Blade, Total Eclipse and
  Prominence are taken to do the same. Whether Shield Bash does is UNVERIFIED; here it leaves the route alone.
- **Passage of Arms**: Arms Up's cone geometry is unknown, so party members get nothing. In real play the
  auto-attacks stay off after it until the next attack; here they go on as soon as it ends.
- The heals of Holy Spirit, Holy Circle, Confiteor, the Blades and Divine Veil are not shown.
- Shield Bash / Low Blow stun on non-immune targets.
