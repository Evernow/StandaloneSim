# Viper (VPR)

_✅ works · ⚠️ partial · ❌ not simulated · ➖ nothing to simulate (pure damage/heal/mitigation, or a native game button-swap)._

Covered at sync levels 70 / 80 / 90 / 100 by `ViperRotationTests`. Viper applies no enemy debuff.

A press that hits nobody, or only an immune enemy, gives nothing: no buff, venom, gauge or follow-up. Two exceptions:
Reawaken gives everything, and Vicewinder, Vicepit, the coils and the dens open and move their window. What a press
spends or ends is spent either way.

## Actions
| Action | ID | Status | Note |
|--------|----|:------:|------|
| Steel Fangs | 34606 | ✅ | Honed Reavers; clears Honed Steel |
| Hunter's Sting | 34608 | ✅ | Hunter's Instinct |
| Reaving Fangs | 34607 | ✅ | Honed Steel; clears Honed Reavers |
| Writhing Snap | 34632 | ✅ | Ranged filler; like every weaponskill, ends an unused Serpent's Tail / Twinfang / Twinblood follow-up and an unspent coil or den venom or Poised |
| Swiftskin's Sting | 34609 | ✅ | Swiftscaled |
| Steel Maw | 34614 | ✅ | Honed Reavers (AoE) |
| Flanksting Strike | 34610 | ✅ | +10 SO from 90; grants Hindstung, consumes Flankstung; arms Death Rattle |
| Flanksbane Fang | 34611 | ✅ | +10 SO from 90; grants Hindsbane, consumes Flanksbane; arms Death Rattle |
| Hindsting Strike | 34612 | ✅ | +10 SO from 90; grants Flanksbane (60 s), consumes Hindstung; arms Death Rattle |
| Hindsbane Fang | 34613 | ✅ | +10 SO from 90; grants Flankstung, consumes Hindsbane; arms Death Rattle |
| Reaving Maw | 34615 | ✅ | Honed Steel (AoE) |
| Slither | 34646 | ➖ | Native gap-closer/charges |
| Hunter's Bite | 34616 | ✅ | Hunter's Instinct (AoE) |
| Swiftskin's Bite | 34617 | ✅ | Swiftscaled (AoE) |
| Jagged Maw | 34618 | ✅ | +10 SO from 90; grants Grimskin's, consumes Grimhunter's; arms Last Lash |
| Bloodied Maw | 34619 | ✅ | +10 SO from 90; grants Grimhunter's, consumes Grimskin's; arms Last Lash |
| Serpent's Tail | 35920 | ✅ | Swap → Death Rattle / Last Lash / Legacy, driven by SerpentComboState (handler), one press each; the next weaponskill replaces an unused one with its own follow-up or none |
| Death Rattle | 34634 | ➖ | Pure-damage oGCD; combo-state clear handled |
| Last Lash | 34635 | ➖ | Pure-damage AoE oGCD; combo-state clear handled |
| Vicewinder | 34620 | ✅ | +1 Rattling Coil from 82 (holds 2, 3 from 88); opens both coils once each; ends the coil venoms |
| Hunter's Coil | 34621 | ✅ | Hunter's Instinct; from 75 Hunter's Venom (ends Swiftskin's) and two Bites follow; +5 SO from 90; the second coil closes the window |
| Swiftskin's Coil | 34622 | ✅ | Swiftscaled; from 75 Swiftskin's Venom (ends Hunter's) and two Bites follow; +5 SO from 90; the second coil closes the window |
| Vicepit | 34623 | ✅ | +1 Rattling Coil from 82; opens both dens once each |
| Hunter's Den | 34624 | ✅ | Hunter's Instinct; from 80 Fellhunter's Venom and two Threshes follow; +5 SO from 90; the second den closes the window |
| Swiftskin's Den | 34625 | ✅ | Swiftscaled; from 80 Fellskin's Venom and two Threshes follow; +5 SO from 90; the second den closes the window |
| Twinfang | 35921 | ✅ | Swap → Bite/Thresh/Uncoiled, driven by the SerpentComboState kind (7/8/9, the follow-ups' sheet cost 104:n; handler); the next weaponskill ends unused ones |
| Twinblood | 35922 | ✅ | As Twinfang |
| Twinfang Bite | 34636 | ✅ | One of the coil's two Bites; first with Hunter's Venom hands over Swiftskin's Venom, otherwise ends both |
| Twinblood Bite | 34637 | ✅ | One of the coil's two Bites; first with Swiftskin's Venom hands over Hunter's Venom, otherwise ends both |
| Twinfang Thresh | 34638 | ✅ | One of the den's two Threshes; first with Fellhunter's Venom hands over Fellskin's Venom, otherwise ends both |
| Twinblood Thresh | 34639 | ✅ | One of the den's two Threshes; first with Fellskin's Venom hands over Fellhunter's Venom, otherwise ends both |
| Uncoiled Fury | 34633 | ✅ | −1 Rattling Coil (cost 87); from 92 Poised for Twinfang and two Uncoiled follow-ups |
| Serpent's Ire | 34647 | ✅ | +1 Rattling Coil; Ready to Reawaken from 90 |
| Reawaken | 34626 | ✅ | Anguine Tribute 4 (90-95) / 5 (96+); Reawakened; gauge timer 30 000 ms; −50 SO, free under Ready to Reawaken; sets DreadCombo to the First Generation's step (7). Reawakened ends with the last tribute, whichever action spends it; running out, it empties the tribute, the step and the timer |
| First Generation | 34627 | ✅ | Arms First Legacy at 100 (handler); −1 Anguine Tribute (cost 89). Each Generation sets the next one's step (8, 9, 10, 0) whatever came before it, and is worth 680 potency on its own step, 480 off it |
| Second Generation | 34628 | ✅ | Arms Second Legacy at 100; −1 Anguine Tribute (cost 89) |
| Third Generation | 34629 | ✅ | Arms Third Legacy at 100; −1 Anguine Tribute (cost 89) |
| Fourth Generation | 34630 | ✅ | Arms Fourth Legacy at 100; −1 Anguine Tribute (cost 89) |
| Uncoiled Twinfang | 34644 | ✅ | First with Poised for Twinfang hands over Poised for Twinblood, otherwise ends both |
| Uncoiled Twinblood | 34645 | ✅ | First with Poised for Twinblood hands over Poised for Twinfang, otherwise ends both |
| Ouroboros | 34631 | ✅ | Ends Reawakened, with any tribute left; −1 Anguine Tribute (cost 90) |
| First Legacy | 34640 | ➖ | Pure-damage oGCD; combo-state clear handled |
| Second Legacy | 34641 | ➖ | Pure-damage oGCD |
| Third Legacy | 34642 | ➖ | Pure-damage oGCD |
| Fourth Legacy | 34643 | ➖ | Pure-damage oGCD |

## Traits
Viper's Bite (75), Viper's Thresh (80), Viper's Rattle (82, coil max 2), Enhanced Viper's Rattle (88, max 3), Serpent's
Lineage (90), Uncoiled Fangs (92), Enhanced Serpent's Lineage (96) and Serpent's Legacy (100) are level-gated as above;
the rest are potency or the client's own charges.

## Role actions
Bloodbath, Feint, Arm's Length, True North: see Roles. Second Wind, Leg Sweep: ➖.

## Rules and unverified points
- **Every weaponskill ends what is unspent**: a follow-up (SerpentComboState 0, unless it arms its own) and a coil or den
  venom or Poised. Abilities leave them, and a follow-up has no time limit of its own.
- **The coils' and dens' window** (DreadCombo 1-6) closes with the second coil or den, with Reawaken, 30 s after Vicewinder,
  Vicepit or the first coil or den, and on any dual-wield weaponskill (fangs, stings, finishers, maws, bites). Uncoiled Fury
  and Writhing Snap leave it. The 30 s and the dual-wield rule fit real play, but no gauge was seen doing it.
- The client counts the Reawakened gauge timer down itself; the sim zeroes it when Reawakened ends.
- Jagged / Bloodied Maw follow either second step. So do the finishers here (`PlayerCombo.AlsoFollows`), though the client
  only offers the pair that belongs to the second step pressed.
- Last Lash is one press, like Death Rattle and the Legacies: unverified.
