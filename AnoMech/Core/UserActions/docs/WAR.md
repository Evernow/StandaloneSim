# Warrior (WAR)

_✅ works · ⚠️ partial · ❌ not simulated · ➖ nothing to simulate (pure damage/heal, or a native game button-swap)._

Covered at the ultimates' sync levels 70 / 80 / 90 / 100 by `WarriorRotationTests`. Statuses carry the player as
their source. WAR has no MP costs or restores.

A press that hits nobody gives nothing. An immune enemy still gives Primal Ruination Ready; Beast, Surging Tempest,
Burgeoning Fury and the cut to Infuriate's recast need one that isn't immune. What a press spends is spent either way.

## Actions
| Action | ID | Status | Note |
|--------|----|:------:|------|
| Heavy Swing | 31 | ➖ | Combo starter. |
| Maim | 37 | ✅ | Combo +10 Beast. |
| Berserk | 38 | ✅ | Below 70 only: Berserk (86, 3 stk, spent by weaponskills) + Surging Tempest +10 s (cap 60, only if held). |
| Overpower | 41 | ➖ | AoE combo starter. |
| Defiance | 48 | ✅ | Defiance (91), permanent; reuse ends it. The client swaps the button off the status. |
| Release Defiance | 32066 | ✅ | Removes Defiance (91). |
| Tomahawk | 46 | ➖ | |
| Storm's Path | 42 | ✅ | Combo +20 Beast. |
| Storm's Eye | 45 | ✅ | Combo +10 Beast; Surging Tempest (2677) 30 s, or +30 s to at most 60 s. |
| Thrill of Battle | 40 | ✅ | Thrill of Battle (87) 10 s. |
| Fell Cleave | 3549 | ✅ | 50 Beast, or free under Inner Release spending a stack; from 96 a free one adds Burgeoning Fury (3833, 30 s), the third turning into Wrathful (3901, 30 s). From 66 cuts Infuriate's recast by 5 s. Under Inner Release it always crits and direct hits. |
| Decimate | 3550 | ✅ | As Fell Cleave. |
| Vengeance | 44 | ✅ | Vengeance (89) 15 s (30 %). |
| Damnation | 36923 | ✅ | Damnation (3832) 15 s; Primeval Impulse (3900) 15 s, a regen of 300, when it runs out or Shake It Off ends it. |
| Mythril Tempest | 16462 | ✅ | Combo: Surging Tempest as Storm's Eye; +20 Beast from 74 (Mastering the Beast). |
| Holmgang | 43 | ⚠️ | Holmgang (409) 10 s; the bind on a selected target is not simulated. |
| Infuriate | 52 | ✅ | +50 Beast; Nascent Chaos (1897) 30 s from 72. |
| Inner Chaos | 16465 | ✅ | 50 Beast; consumes Nascent Chaos; cuts Infuriate by 5 s; always crits and direct hits. |
| Chaotic Cyclone | 16463 | ✅ | As Inner Chaos. |
| Raw Intuition | 3551 | ✅ | Raw Intuition (735) 6 s. |
| Bloodwhetting | 25751 | ✅ | Bloodwhetting (2678) 8 s + Stem the Flow (2679) 4 s + Stem the Tide (2680) 20 s. |
| Nascent Flash | 16464 | ✅ | Nascent Flash (1857) on self + Nascent Glint (1858) on the target, 6 s; from 82, 8 s + Stem the Flow / Tide on the target. |
| Equilibrium | 3552 | ✅ | From 84: Equilibrium (2681) HoT 15 s. |
| Onslaught | 7386 | ➖ | Gap-closer, charges native. |
| Upheaval / Orogeny | 7387 / 25752 | ➖ | |
| Shake It Off | 7388 | ✅ | Shake It Off (1457) 30 s + 2108 HoT 15 s on the party in 30 y; first dispels Thrill of Battle, Vengeance / Damnation, Raw Intuition / Bloodwhetting. |
| Inner Release | 7389 | ✅ | Inner Release (1177, 3 stk) + Inner Strength (2663) 15 s; Surging Tempest +10 s (cap 60, only if held); Primal Rend Ready (2624) 30 s from 90. Its stacks go to Fell Cleave and Decimate only. |
| Primal Rend | 25753 | ✅ | Consumes Primal Rend Ready; always crits and direct hits; Primal Ruination Ready (3834) 20 s at 100. |
| Primal Wrath | 36924 | ✅ | Consumes Wrathful (3901); the client swaps Inner Release to it off the status. |
| Primal Ruination | 36925 | ✅ | Consumes Primal Ruination Ready; always crits and direct hits. |

## Role actions
Rampart, Reprisal, Arm's Length, Provoke: `Roles.cs`. Low Blow's stun, Interject, Shirk: not simulated.

## Unverified / not simulated
- **Primeval Impulse** comes when Damnation runs out or Shake It Off ends it. In real play the first hit taken under
  Damnation gives it too.
- The heals of Storm's Path, of Shake It Off and of the weaponskills under Raw Intuition, Nascent Flash and
  Bloodwhetting are not shown.
- Shake It Off's barrier counts as 15 % of max HP whatever it dispels; in the game each effect removed adds 2 %.
- Holmgang's bind, Arm's Length's Slow on attackers, Low Blow's stun.
