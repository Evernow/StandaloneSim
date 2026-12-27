# Machinist (MCH)

_✅ works · ⚠️ partial · ❌ not simulated · ➖ nothing to simulate (pure damage/heal/mitigation, or a native game button-swap)._

Covered at sync 70, 80, 90 and 100 by `MachinistRotationTests`.

## Actions
| Action | ID | Status | Note |
|--------|----|:------:|------|
| Split Shot → Heated Split Shot | 7411 | ✅ | Heat +5; spends an Overheated stack. |
| Slug Shot → Heated Slug Shot | 7412 | ✅ | Heat +5 (combo); spends an Overheated stack. |
| Clean Shot → Heated Clean Shot | 7413 | ✅ | Heat +5, Battery +10 (combo); spends an Overheated stack. |
| Hot Shot | 2872 | ✅ | Battery +20; spends an Overheated stack; executed at sync 70-75. |
| Air Anchor | 16500 | ✅ | Battery +20; spends an Overheated stack. |
| Spread Shot | 2870 | ✅ | Heat +5; executed at sync 70-81. |
| Scattergun | 25786 | ✅ | Heat +10. |
| Reassemble | 2876 | ✅ | Reassembled (851), 5s; spent by any weaponskill but Full Metal Field. |
| Gauss Round → Double Check | 2874 / 36979 | ➖ | Charges native; cut by Blazing Shot. |
| Ricochet → Checkmate | 2890 / 36980 | ➖ | Charges native; cut by Blazing Shot. |
| Hypercharge | 17209 | ✅ | 50 Heat, free under Hypercharged (FreeUnder); Overheated ×5 (2688, 10s) and the gauge's Overheat bit + 10s timer (MachinistStateHandler). While Overheated every single-target weaponskill has 20 more potency; Auto Crossbow and the other area ones don't. |
| Heat Blast / Blazing Shot | 7410 / 36978 | ✅ | Spend an Overheated stack; cut the Gauss Round and Ricochet groups (Double Check / Checkmate from 92) by 15s. |
| Auto Crossbow | 16497 | ✅ | Spends an Overheated stack; no recast cut. |
| Rook Autoturret / Automaton Queen | 2864 / 16501 | ✅ | The robot takes the whole Battery Gauge into LastSummonBatteryPower as it comes out, 0.65s (Rook) / 0.45s (Queen) after the press, and starts SummonTimeRemaining (9s / 12s) and its bit. The bit outlasts the timer: it goes 10.7s / 20.5s after the press (Queen below 86: 15.5s). The robot is a real pet (see below). |
| Rook / Queen Overdrive | 7415 / 16502 | ✅ | Brings the finisher forward; the timer runs on, and the bit goes with the robot. Queen: Pile Bunker (16503) once she is done with her current attack, never before 5.5s after the summon, then Crowned Collider 2.05s later from 86. Rook: Rook Overload (7416) 0.1s after the press, but only after his first Volley Fire. The client's own gate opens with the robot out. |
| Wildfire | 2878 | ✅ | Wildfire on the target (861, 10s, from the player) and on self (1946, 10s, the Detonator swap). 861 counts the player's own weaponskills as they land on that enemy, up to 6. When it ends each is worth 240 potency (100 below 78), with the damage buffs of the Wildfire press and never a crit. |
| Detonator | 16766 | ✅ | Ends the player's own Wildfire, on both, 0.6s after the press; it pays out then. |
| Drill | 16498 | ✅ | Spends an Overheated stack. |
| Bioblaster | 16499 | ✅ | DoT (1866, 15s) from the player on the enemies in its 12y, 90° cone. |
| Chain Saw | 25788 | ✅ | Battery +20; Excavator Ready (3865, 30s) from 96, even off an immune enemy. |
| Excavator | 36981 | ✅ | Battery +20; consumes Excavator Ready. |
| Barrel Stabilizer | 7414 | ✅ | Hypercharged (3864, 30s); Full Metal Machinist (3866, 30s) at 100. |
| Full Metal Field | 36982 | ✅ | Consumes Full Metal Machinist; leaves Reassembled. |
| Tactician | 16889 | ✅ | 1951, 15s, self and party within 30y; 10%, 15% from 98; one exclusion group with Troubadour / Shield Samba. |
| Dismantle | 2887 | ✅ | Dismantled (860, 10s) on the target; mitigation 10% as for Reprisal. |
| Flamethrower | 7418 | ✅ | 1205, 10s; 120 potency to every enemy in its cone 0.9s after the press, then every second; ends on any other action or on moving. |

## Traits
Potency or native button swaps, apart from Enhanced Multiweapon II (96), Enhanced Barrel Stabilizer (100) and
Enhanced Tactician II (98), level-gated above.

## Role actions
As BRD: Peloton out of combat only; Leg Graze / Foot Graze not simulated (bosses are immune); Arm's Length in
the Roles table.

## The rest
- **Overheat ending early**: the gauge's Overheat bit clears with the last Overheated stack; its timer runs on.
- **Blazing Shot / Auto Crossbow 1.5s recast** is the client's own (the sheet says 2.5s).
- **Combo marker**: the Heated forms name the base ids (2866 / 2868 / 2873), so the client's combo action reads those.
- **The robot** (`Core/SimObjects/Pets`): spawned 0.75 s (Rook) / 0.7 s (Queen) after the press, named the player's own
  by ActorControlSelf 257 and given its row by 260. Rook: Volley Fire (2891) every 1.65 s from 2.7 s, Rook Overload at
  9.6 s; it stands until 14.3 s. Queen: Arm Punch every 1.55 s from 5.75 s (out of melee Roller Dash first, the next
  3.2 s later), Pile Bunker at 13.5 s, Crowned Collider at 15.5 s from 86; gone at 20.5 s, or 15.5 s without Collider.
  The battery spent changes only the damage. Each hit lists its damage from the Machinist's stats: Volley Fire 35, Rook
  Overload 160, Pile Bunker 340, Arm Punch 120, Roller Dash 240, Crowned Collider 390, times the battery spent / 50 (the
  local player's gauge; a bot's robot as full battery).

## Notes
- With no enemy left to hit, the robot and its bit go as the timer runs out.
- An Overdrive pressed once the robot has begun its own last attack does nothing.
