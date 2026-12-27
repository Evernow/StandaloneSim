# Dragoon (DRG)

_✅ works · ⚠️ partial · ❌ not simulated · ➖ nothing to simulate (pure damage/heal/mitigation, or a native game button-swap)._

Covered at 70 / 80 / 90 / 100 by `DragoonRotationTests`.

## Actions
| Action | ID | Status | Note |
|--------|----|:------:|------|
| True Thrust | 75 | ➖ | combo starter; native True Thrust→Raiden Thrust swap |
| Vorpal Thrust | 78 | ➖ | |
| Life Surge | 83 | ✅ | Life Surge (116), 5 s; the next weaponskill of any kind crits and ends it. Its heal isn't shown |
| Piercing Talon | 90 | ✅ | consumes Enhanced Piercing Talon (1870); the one weaponskill that leaves Draconian Fire |
| Disembowel | 87 | ✅ | combo bonus Power Surge (2720) |
| Full Thrust | 84 | ➖ | |
| Lance Charge | 85 | ✅ | Lance Charge (1864) |
| Jump | 92 | ✅ | Dive Ready (1243) from 68, gates Mirage Dive |
| Elusive Jump | 94 | ✅ | Enhanced Piercing Talon (1870) |
| Doom Spike | 86 | ➖ | native Doom Spike→Draconian Fury swap |
| Winged Glide | 36951 | ➖ | |
| Chaos Thrust | 88 | ✅ | combo bonus: its DoT (118), 24 s, on the target |
| Dragonfire Dive | 96 | ✅ | Dragon's Flight (3845) from 92, from an immune enemy too; gates Rise of the Dragon |
| Battle Litany | 3557 | ✅ | Battle Litany (786), 20 s, to self and party within 30 y |
| Fang and Claw | 3554 | ➖ | native Drakesbane swap |
| Wheeling Thrust | 3556 | ➖ | native Drakesbane swap |
| Geirskogul | 3555 | ✅ | from 70: Life of the Dragon on the gauge (LotdTimer 20 s, LotdState 2), from an immune enemy too, + Nastrond Ready (3844), 20 s, not from one |
| Sonic Thrust | 7397 | ✅ | combo bonus Power Surge (2720) |
| Drakesbane | 36952 | ✅ | combos from Fang and Claw or Wheeling Thrust; combo bonus Draconian Fire (1863) from 76 (Lance Mastery) |
| Mirage Dive | 7399 | ✅ | consumes Dive Ready (1243) |
| Nastrond | 7400 | ✅ | consumes Nastrond Ready (3844) |
| Coerthan Torment | 16477 | ✅ | combo bonus Draconian Fire (1863) from 82 (Enhanced Coerthan Torment) |
| High Jump | 16478 | ✅ | Dive Ready (1243) |
| Raiden Thrust | 16479 | ✅ | Firstminds' Focus +1 from 90 (Lance Mastery III) |
| Stardiver | 16480 | ✅ | Starcross Ready (3846) from 100, from an immune enemy too; ends with Life of the Dragon |
| Draconian Fury | 25770 | ✅ | Firstminds' Focus +1 from 90 |
| Heavens' Thrust | 25771 | ➖ | |
| Chaotic Spring | 25772 | ✅ | combo bonus: its DoT (2719), 24 s, on the target |
| Wyrmwind Thrust | 25773 | ✅ | spends 2 Firstminds' Focus (CostGauges) |
| Rise of the Dragon | 36953 | ✅ | consumes Dragon's Flight (3845) |
| Lance Barrage | 36954 | ➖ | |
| Spiral Blow | 36955 | ✅ | combo bonus Power Surge (2720) |
| Starcross | 36956 | ✅ | consumes Starcross Ready (3846) |

## Traits
Life of the Dragon (70), Lance Mastery (76), Enhanced Coerthan Torment (82), Lance Mastery III (90), Enhanced Dragonfire Dive (92), Enhanced Stardiver (100): ✅. The rest are potency or native button-swaps → ➖.

## Role actions
Second Wind ➖, Leg Sweep ➖ (bosses immune), Bloodbath ✅, Feint ✅, Arm's Length ✅, True North ✅ (shared Roles table).

## Passive behaviour
- **Life of the Dragon** is the gauge's state, not a status (3177 is PvP's Life of the Dragon). The client counts LotdTimer down itself; `DragoonStateHandler` keeps the 20 s on a clock of its own and then sets LotdTimer and LotdState to 0 and ends Starcross Ready ("Effect ends when Life of the Dragon expires"). Nastrond Ready runs its own 20 s out. While LotdState is 2 the Dragoon's damage is 15% higher, but not that of the Geirskogul that starts it. Stardiver and Starcross need LotdState 2 (sheet cost 76:2), which the client checks.
- **Draconian Fire (1863)** ends on any melee weaponskill (every weaponskill but Piercing Talon), so a Raiden Thrust / Draconian Fury swap lost to another weaponskill loses the buff as in retail.

## Unverified (decided on the best evidence)
- A melee weaponskill other than Raiden Thrust and Draconian Fury ending Draconian Fire is the trait's text; nobody presses one in real play.
- Blood of the Dragon below 70 (Geirskogul's Life of the Dragon needs trait 163 at 70) isn't modelled: no ultimate syncs below 70.
