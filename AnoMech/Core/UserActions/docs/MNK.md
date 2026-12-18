# Monk (MNK)

_✅ works · ⚠️ partial · ❌ not simulated · ➖ nothing to simulate (pure damage/heal/mitigation, or a native game button-swap)._

Covered at 70 / 80 / 90 / 100 by `MonkRotationTests`.

## Actions
| Action | ID | Status | Note |
|--------|----|:------:|------|
| Bootshine / Leaping Opo | 53 / 36945 | ✅ | → Raptor Form (108); spends Opo-opo's Fury; Opo-opo Form Bonus = guaranteed crit (chakra). |
| Dragon Kick | 74 | ✅ | → Raptor Form; Opo-opo's Fury 1 only with the Opo-opo Form Bonus (opo form, Perfect Balance or Formless Fist). |
| Arm of the Destroyer | 62 | ✅ | → Raptor Form; no crit bonus. |
| Shadow of the Destroyer | 25767 | ✅ | → Raptor Form; Opo-opo Form Bonus = guaranteed crit. |
| True Strike / Rising Raptor | 54 / 36946 | ✅ | → Coeurl Form (109); spends Raptor's Fury. |
| Twin Snakes | 61 | ✅ | → Coeurl Form; Raptor's Fury 1. |
| Four-point Fury | 16473 | ✅ | → Coeurl Form. |
| Snap Punch / Pouncing Coeurl | 56 / 36947 | ✅ | → Opo-opo Form (107); spends one Coeurl's Fury. |
| Demolish | 66 | ✅ | → Opo-opo Form; Coeurl's Fury 2. No DoT in 7.x. |
| Rockbreaker | 70 | ✅ | → Opo-opo Form. |
| Steeled / Inspirited / Forbidden / Enlightened Meditation | 36940-36943 | ✅ | +1 Chakra in combat; all five out of combat. |
| Steel Peak / The Forbidden Chakra / Howling Fist / Enlightenment | 25761 / 3547 / 25763 / 16474 | ✅ | Spend 5 Chakra (CostGauges). |
| Perfect Balance | 69 | ✅ | Perfect Balance (110) ×3, 20 s; from 60 the 20 s Blitz window (BlitzTimeRemaining). |
| Form Shift | 4262 | ✅ | Formless Fist (2513), 30 s. No hit, so no chakra. |
| Masterful Blitz + finishers | 25764, 3545, 36948, 25765, 25882, 25768, 3543, 25769 | ✅ | Formless Fist; handler opens / spends the Nadi, closes the Beast Chakra and the window; crit roll for chakra. |
| Six-sided Star | 16476 | ✅ | Closes all chakra (cost 99:0); Six-sided Star (2514) 5 s; its crits open none; leaves form / PB / Formless alone. |
| Wind's Reply | 36949 | ✅ | Consumes Wind's Rumination (3842); crit roll for chakra. |
| Fire's Reply | 36950 | ✅ | Consumes Fire's Rumination (3843); Formless Fist; crit roll for chakra. |
| Riddle of Fire | 7395 | ✅ | Riddle of Fire (1181) 20 s + Fire's Rumination (3843) 20 s from 100. |
| Riddle of Wind | 25766 | ✅ | Riddle of Wind (2687) 15 s + Wind's Rumination (3842) 15 s from 96. |
| Riddle of Earth | 7394 | ⚠️ | Riddle of Earth (1179) 10 s, 20% mitigation (Mitigation table) + Earth's Rumination (3841) 30 s. Earth's Resolve (1180) on taking damage is not granted. |
| Earth's Reply | 36944 | ➖ | Heal; consumes Earth's Rumination. |
| Brotherhood | 7396 | ✅ | Brotherhood (1185) + Meditative Brotherhood (1182), 20 s, to self and party within 30 y; chakra cap 10 while the monk holds 1185. |
| Mantra | 65 | ✅ | Mantra (102), 15 s, to self and party within 30 y. |
| Thunderclap | 25762 | ➖ | Gap closer; charges are client-side. |

## Passive behaviour
- **Forms.** The forms, Perfect Balance and Formless Fist share one Status-sheet exclusion group (31): one shows at a time, so Perfect Balance and Formless Fist take the held form's place. A form weaponskill under Perfect Balance spends a stack, opens the Beast Chakra of the form it changes to (Enhanced Perfect Balance, 60) and changes no form (a form would end Perfect Balance). Otherwise it ends Formless Fist and changes form. Only the form weaponskills touch forms, Formless Fist and Perfect Balance.
- **Chakra from hits** (`MonkChakraEffect`, rolled with the press's RNG):
  - Deep Meditation: a crit opens one, 80% of the time at 38-73, always from 74. Bootshine, Leaping Opo and Shadow of the Destroyer crit for certain with the Opo-opo Form Bonus; every other damaging weaponskill rolls the crit rate (`MonkCritRate`: 25% base + Battle Litany 10%, Devilment 20%, the Wanderer's Minuet 2% on the monk, Chain Stratagem 10% on the target). Six-sided Star's crits never count.
  - The monk's own Meditative Brotherhood: one more per landed weaponskill, always from 88 (Enhanced Brotherhood), 20% below.
  - Each party member holding the monk's Meditative Brotherhood: a 20% chance each GCD, on a 2.5 s cadence from a random phase (`MonkStateHandler`), as the sim's bots land none.
  - Cap 5, 10 while the monk holds Brotherhood; chakra above 5 stays when Brotherhood ends, until spent.
- **Blitz window.** Perfect Balance sets BlitzTimeRemaining to 20 s, counted down; Beast Chakra still unspent at 0 close (else Perfect Balance, which needs no Beast Chakra, could never be used again). A finisher zeroes it.

## Unverified (decided on the best evidence)
- Chakra opens at the press, not when the hit's damage lands (retail lands it with the damage, a fraction of a second later; no data gives the delay).
- The 25% base crit rate: the sim cannot read the character's Critical Hit stat at the sync level.
- A crit under Meditative Brotherhood opening two (the tooltips are separate rules); an AoE weaponskill opening one per action, not per target; chakra above 5 kept after Brotherhood.
- Party members' GCD cadence (2.5 s) and whether every GCD counts (the tooltip says "weaponskill or spell").
- The Blitz window starting at Perfect Balance (ClientStructs: "20 seconds"; VBM reads it as a deadline) and the Beast Chakra closing at 0.
- Six-sided Star under Meditative Brotherhood still opening Brotherhood's chakra (only its crits are excluded by the tooltip).
- Six-sided Star's movement speed: 2514 is sent with param 0 (its ParamEffect is movement speed; the amount is unknown).

## Role actions
Second Wind ➖, Leg Sweep ➖ (bosses immune), Bloodbath ✅, Feint ✅, Arm's Length ✅, True North ✅ (shared Roles table).

## Not simulated
- **Earth's Resolve (1180)** on taking damage under Riddle of Earth: the framework has no hook for the player being hit.
