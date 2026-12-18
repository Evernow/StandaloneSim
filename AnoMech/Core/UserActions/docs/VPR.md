# Viper (VPR)

_✅ works · ⚠️ partial · ❌ not simulated · ➖ nothing to simulate (pure damage/heal/mitigation, or a native game button-swap)._

Covered at sync levels 70 / 80 / 90 / 100 by `ViperRotationTests`. Viper applies no enemy debuff in 7.58 (Noxious Gnash was removed in 7.05).

## Actions
| Action | ID | Status | Note |
|--------|----|:------:|------|
| Steel Fangs | 34606 | ✅ | Honed Reavers; clears Honed Steel |
| Hunter's Sting | 34608 | ✅ | Hunter's Instinct |
| Reaving Fangs | 34607 | ✅ | Honed Steel; clears Honed Reavers |
| Writhing Snap | 34632 | ✅ | Ranged filler; like every weaponskill, ends an unused Serpent's Tail / Twinfang / Twinblood follow-up |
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
| Reawaken | 34626 | ✅ | Anguine Tribute 4 (90-95) / 5 (96+); Reawakened; gauge timer 30 000 ms; −50 SO, free under Ready to Reawaken; steps DreadCombo through the Generations. Reawakened running out empties the tribute and the timer |
| First Generation | 34627 | ✅ | Arms First Legacy at 100 (handler); −1 Anguine Tribute (cost 89) |
| Second Generation | 34628 | ✅ | Arms Second Legacy at 100; −1 Anguine Tribute (cost 89) |
| Third Generation | 34629 | ✅ | Arms Third Legacy at 100; −1 Anguine Tribute (cost 89) |
| Fourth Generation | 34630 | ✅ | Arms Fourth Legacy at 100; −1 Anguine Tribute (cost 89); below 96 (no Ouroboros) ends Reawakened |
| Uncoiled Twinfang | 34644 | ✅ | First with Poised for Twinfang hands over Poised for Twinblood, otherwise ends both |
| Uncoiled Twinblood | 34645 | ✅ | First with Poised for Twinblood hands over Poised for Twinfang, otherwise ends both |
| Ouroboros | 34631 | ✅ | Expires Reawakened; −1 Anguine Tribute (cost 90) |
| First Legacy | 34640 | ➖ | Pure-damage oGCD; combo-state clear handled |
| Second Legacy | 34641 | ➖ | Pure-damage oGCD |
| Third Legacy | 34642 | ➖ | Pure-damage oGCD |
| Fourth Legacy | 34643 | ➖ | Pure-damage oGCD |

## Traits
Viper's Bite (75), Viper's Thresh (80), Viper's Rattle (82, coil max 2), Enhanced Viper's Rattle (88, max 3), Serpent's
Lineage (90), Uncoiled Fangs (92), Enhanced Serpent's Lineage (96) and Serpent's Legacy (100) are level-gated as above;
the rest are potency or the client's own charges.

## Role actions
Second Wind, Leg Sweep, Bloodbath, Feint, Arm's Length, True North — all ➖.

## Not simulated / unverified
- **Last Lash press count unconfirmed.** Death Rattle and the Legacy finishers are one press each, as retail writes them; Last Lash is written the same way, unobserved.
- A coil or den before its trait level, and Uncoiled Fury before 92, leave no follow-up (SerpentComboState 0), as a coil overwrites it at higher levels: unverified.
- Below 100 a Generation leaves no follow-up; the gauge after the Fourth Generation at 96+ (DreadCombo 0, tribute 1 for Ouroboros) is unverified.
- The client is assumed to count the Reawakened gauge timer down itself. No plugin reads its value (RSR, Wrath and XIVCombo use Reawakened 3670, DreadCombo and AnguineTribute), and the sim zeroes it when Reawakened ends.
- Hindsting Strike's Flanksbane Venom is 60 s (the wiki's 40 s taken for a typo).
- A third step after the other second step (Hindsting/Hindsbane after Hunter's Sting, Flanksting/Flanksbane after Swiftskin's Sting, Jagged/Bloodied Maw after Swiftskin's Bite) is a combo continuation (`PlayerCombo.AlsoFollows`), so the client's combo shows the finisher that Wrath and RSR read.
- **The next weaponskill ends an unused follow-up** (SerpentComboState → 0 unless the weaponskill arms its own). Evidence: RSR VPR_Reborn's options "Restrict GCD use if Serpent's Tail, Twinblood, or Twinfang oGCDs can be used" and "Allow Uncoiled Fury and Writhing Snap to overwrite oGCDs when at range" (Writhing Snap arms nothing, so it clears them). The venom / Poised statuses are left to their own timers: whether a weaponskill also ends them is unverified.
- Whether the coil / den window (DreadCombo 1-6) ends by itself when a coil goes unused (combo timer, another weaponskill) is unverified: it stays open until the second coil or a new Vicewinder / Vicepit. RSR and Wrath always finish the window first.
