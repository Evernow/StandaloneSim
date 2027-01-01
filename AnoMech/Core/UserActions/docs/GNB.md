# Gunbreaker (GNB)

_✅ works · ⚠️ partial · ❌ not simulated · ➖ nothing to simulate (pure damage/heal, or a native game button-swap)._

Covered at the ultimates' sync levels 70 / 80 / 90 / 100 by `GunbreakerRotationTests`. Statuses carry the player
as their source. GNB has no MP costs or restores.

Cartridges (`GunbreakerGauge.Ammo`): cap 2, 3 from 88 (Cartridge Charge II); Bloodfest (5051) raises it to 4 / 6
while it lasts, and what is over the base cap is lost when it ends (`GunbreakerStateHandler`).
Routes (`AmmoComboStep`): Gnashing Fang 1 → Savage Claw 2 → Wicked Talon 0; Reign of Beasts 3 → Noble Blood 4 →
Lion Heart 0. Each opener sets its step outright, so the two routes break each other; the basic combo actions break
both. Burst Strike, Fated Circle, Sonic Break, Double Down and Lightning Shot leave them alone. A step ends 30 s after
the route's last action. The routes send no linear-combo marker.

A press that hits nobody gives nothing. From an immune enemy the routes still go on, but there is no cartridge, Brutal
Shell, Ready to Rip / Tear / Gouge / Blast / Raze or DoT. What a press spends is spent either way.

## Actions
| Action | ID | Status | Note |
|--------|----|:------:|------|
| Keen Edge / Demon Slice | 16137 / 16141 | ✅ | Break the routes; linear combo native. |
| Brutal Shell | 16139 | ✅ | Breaks the routes; combo bonus Brutal Shell (1898) barrier 30 s. |
| Solid Barrel / Demon Slaughter | 16145 / 16149 | ✅ | Combo +1 cartridge (to the cap); break the routes. |
| No Mercy | 16138 | ✅ | No Mercy (1831) 20 s + Ready to Break (3886) 30 s. |
| Camouflage | 16140 | ✅ | 1832 20 s. |
| Royal Guard | 16142 | ✅ | Royal Guard (1833), permanent; reuse ends it. The client swaps the button off the status. |
| Release Royal Guard | 32068 | ✅ | Removes Royal Guard (1833). |
| Lightning Shot | 16143 | ➖ | |
| Danger Zone / Blasting Zone | 16144 / 16165 | ➖ | |
| Burst Strike | 16162 | ✅ | 1 cartridge; Ready to Blast (2686) 10 s from 86. |
| Fated Circle | 16163 | ✅ | 1 cartridge; Ready to Raze (3839) 10 s from 96. |
| Nebula | 16148 | ✅ | Nebula (1834) 15 s (30 %). |
| Great Nebula | 36935 | ✅ | Great Nebula (3838) 15 s. |
| Aurora | 16151 | ✅ | Aurora (1835) 18 s on the target. |
| Superbolide | 16152 | ⚠️ | 1836 10 s; half the max HP is lost with real HP only (`AutoHeals`). |
| Sonic Break | 16153 | ✅ | Consumes Ready to Break; DoT (1837) 15 s on the target. |
| Bow Shock | 16159 | ✅ | DoT (1838) 15 s on enemies within 5 y. |
| Gnashing Fang | 16146 | ✅ | 1 cartridge; step 1; Ready to Rip (1842) 10 s. |
| Savage Claw | 16147 | ✅ | Step 2; Ready to Tear (1843). |
| Wicked Talon | 16150 | ✅ | Step 0; Ready to Gouge (1844). |
| Continuation | 16155 | ➖ | Native swap to the Ready-to consumer. |
| Jugular Rip / Abdomen Tear / Eye Gouge | 16156 / 16157 / 16158 | ✅ | Consume their Ready status (any weaponskill also ends it). |
| Hypervelocity / Fated Brand | 25759 / 36936 | ✅ | Consume Ready to Blast / Raze. |
| Bloodfest | 16164 | ✅ | Bloodfest (5051) 30 s, then +2 cartridges (+3 from 88) on top; Ready to Reign (3840) 30 s at 100. |
| Heart of Light | 16160 | ✅ | 1839 15 s on the party in 30 y. |
| Heart of Stone | 16161 | ✅ | Heart of Stone (1840) 7 s on the target; Brutal Shell (1898) 30 s to a party-member target while the gunbreaker holds it. |
| Heart of Corundum | 25758 | ✅ | 2683 8 s + 2684 4 s + 2685 20 s on the target; the same Brutal Shell share. |
| Double Down | 25760 | ✅ | 2 cartridges. |
| Trajectory | 36934 | ➖ | Gap closer. |
| Reign of Beasts | 36937 | ✅ | Consumes Ready to Reign; step 3. |
| Noble Blood / Lion Heart | 36938 / 36939 | ✅ | Step 4 / 0. |

## Role actions
Rampart, Reprisal, Arm's Length, Provoke: `Roles.cs`. Low Blow's stun, Interject, Shirk: not simulated.

## Unverified / not simulated
- `MaxTimerDuration` is the time a route has left, in ms.
- **Brutal Shell's barrier** is counted as a 200-potency shield (the heal it restored); the heal itself is not shown.
- Superbolide's HP drop; Catharsis of Corundum's early heal; Low Blow's stun.
