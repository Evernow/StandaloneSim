# Machinist (MCH)

_✅ works · ⚠️ partial · ❌ not simulated · ➖ nothing to simulate (pure damage/heal/mitigation, or a native game button-swap)._

Covered at sync 70, 80, 90 and 100 by `MachinistRotationTests`.

## Actions
| Action | ID | Status | Note |
|--------|----|:------:|------|
| Split Shot → Heated Split Shot | 7411 | ✅ | Heat +5. |
| Slug Shot → Heated Slug Shot | 7412 | ✅ | Heat +5 (combo). |
| Clean Shot → Heated Clean Shot | 7413 | ✅ | Heat +5, Battery +10 (combo). |
| Hot Shot | 2872 | ✅ | Battery +20; executed at sync 70-75. |
| Air Anchor | 16500 | ✅ | Battery +20. |
| Spread Shot | 2870 | ✅ | Heat +5; executed at sync 70-81. |
| Scattergun | 25786 | ✅ | Heat +10. |
| Reassemble | 2876 | ✅ | Reassembled (851), 5s; spent by any weaponskill. |
| Gauss Round → Double Check | 2874 / 36979 | ➖ | Charges native; cut by Blazing Shot. |
| Ricochet → Checkmate | 2890 / 36980 | ➖ | Charges native; cut by Blazing Shot. |
| Hypercharge | 17209 | ✅ | 50 Heat, free under Hypercharged (FreeUnder); Overheated ×5 (2688, 10s) and the gauge's Overheat bit + 10s timer (MachinistStateHandler). |
| Heat Blast / Blazing Shot | 7410 / 36978 | ✅ | Spend an Overheated stack; cut the Gauss Round and Ricochet groups (Double Check / Checkmate from 92) by 15s. |
| Auto Crossbow | 16497 | ✅ | Spends an Overheated stack; no recast cut. |
| Rook Autoturret / Automaton Queen | 2864 / 16501 | ✅ | Spends the whole Battery Gauge into LastSummonBatteryPower; robot bit + SummonTimeRemaining (9s / 12s). The robot is a real pet (see below). |
| Rook / Queen Overdrive | 7415 / 16502 | ✅ | Ends the robot's bit and timer at once. The robot plays its finisher at once (Rook Overload 7416 / Pile Bunker 16503, then Crowned Collider from 86) and goes. The client's own gate opens with the robot out. |
| Wildfire | 2878 | ✅ | Wildfire on the target (861, 10s, from the player) and on self (1946, 10s, the Detonator swap). |
| Detonator | 16766 | ✅ | Ends both Wildfires. |
| Drill | 16498 | ➖ | |
| Bioblaster | 16499 | ✅ | DoT (1866, 15s) from the player on the enemies in its 12y cone. |
| Chain Saw | 25788 | ✅ | Battery +20; Excavator Ready (3865, 30s) from 96. |
| Excavator | 36981 | ✅ | Battery +20; consumes Excavator Ready. |
| Barrel Stabilizer | 7414 | ✅ | Hypercharged (3864, 30s); Full Metal Machinist (3866, 30s) at 100. |
| Full Metal Field | 36982 | ✅ | Consumes Full Metal Machinist (and Reassembled, see below). |
| Tactician | 16889 | ✅ | 1951, 15s, self and party within 30y; one exclusion group with Troubadour / Shield Samba. |
| Dismantle | 2887 | ✅ | Dismantled (860, 10s) on the target; mitigation 10% as for Reprisal. |
| Flamethrower | 7418 | ✅ | 1205, 10s; ends on any other action or on moving. |

## Traits
Potency or native button swaps, apart from: Enhanced Multiweapon II (96) and Enhanced Barrel Stabilizer (100),
level-gated above; Enhanced Tactician II (98): ⚠️ the mitigation table holds one value per status, 10%.

## Role actions
As BRD: Peloton out of combat only; Leg Graze / Foot Graze not simulated (bosses are immune); Arm's Length in
the Roles table.

## Not simulated / UNVERIFIED
- **Overheat ending early**: the gauge's Overheat bit and timer clear once the fifth stack is spent, before 10s.
- **Blazing Shot / Auto Crossbow 1.5s recast** is the client's own (the sheet says 2.5s).
- **Full Metal Field and Reassembled**: "not affected by Reassemble", but whether it still spends the buff is
  unknown; it spends it.
- **Combo marker id** after the Heated forms: the sim's marker names the Heated id (7411/7412), so the client's
  combo action reads 7411/7412. Wrath (`ComboAction is SplitShot` / `is SlugShot`), XIVCombo (`lastComboMove ==
  SplitShot` / `SlugShot`) and VBM xan's MCH all continue the combo only on the base ids 2866/2868 at every level, so
  retail most likely stores the base id; RSR and VBM akechi accept both. Fixing it is ActionEffectHandler's (shared
  code), not done here.
- **The robot** (`Core/SimObjects/Pets`): spawned 0.75 s (Rook) / 0.7 s (Queen) after the press, named the player's own
  by ActorControlSelf 257 and given its row by 260. Rook: Volley Fire (2891) every 1.5 s from 2.7 s, Rook Overload at
  9.6 s. Queen: Arm Punch from 5.75 s (Roller Dash when out of melee), Pile Bunker at 13.5 s, Crowned Collider from 86;
  gone at 18 s, 20 s with Collider. The timings are midpoints; their scaling with the battery spent is UNVERIFIED, and
  so are both Overdrives' timings. Each hit lists its damage from the Machinist's stats: Volley Fire 35, Rook Overload
  160, Pile Bunker 340 (the tooltips), Arm Punch 120, Roller Dash 240, Crowned Collider 390 (remembered, UNVERIFIED),
  times the battery spent / 50 (the local player's gauge; a bot's robot as full battery).
- **Overdrive timing**: the robot's bit clears at the press, not after Pile Bunker lands.
- Bioblaster's cone width (90°) is assumed.
- Wildfire's stack count on 861 is not shown.
