# Monk (MNK)

_✅ works · ⚠️ partial · ❌ not simulated · ➖ nothing to simulate (pure damage/heal/mitigation, or a native game button-swap)._

Covered at 70 / 80 / 90 / 100 by `MonkRotationTests`.

## Actions
| Action | ID | Status | Note |
|--------|----|:------:|------|
| Bootshine / Leaping Opo | 53 / 36945 | ✅ | → Raptor Form (108); spends Opo-opo's Fury; Opo-opo Form Bonus = guaranteed crit (chakra). |
| Dragon Kick | 74 | ✅ | → Raptor Form; Opo-opo's Fury 1 only with the Opo-opo Form Bonus (opo form, Perfect Balance or Formless Fist). |
| Arm of the Destroyer | 62 | ✅ | → Raptor Form; the Opo-opo Form Bonus raises its potency, not its crit. |
| Shadow of the Destroyer | 25767 | ✅ | → Raptor Form; Opo-opo Form Bonus = guaranteed crit. |
| True Strike / Rising Raptor | 54 / 36946 | ✅ | → Coeurl Form (109); spends Raptor's Fury. |
| Twin Snakes | 61 | ✅ | → Coeurl Form; Raptor's Fury 1. |
| Four-point Fury | 16473 | ✅ | → Coeurl Form. |
| Snap Punch / Pouncing Coeurl | 56 / 36947 | ✅ | → Opo-opo Form (107); spends one Coeurl's Fury. |
| Demolish | 66 | ✅ | → Opo-opo Form; Coeurl's Fury 2. No DoT in 7.x. |
| Rockbreaker | 70 | ✅ | → Opo-opo Form. |
| Steeled / Inspirited / Forbidden / Enlightened Meditation | 36940-36943 | ✅ | +1 Chakra in combat; +5 out of combat (up to five, ten under Brotherhood). |
| Steel Peak / The Forbidden Chakra / Howling Fist / Enlightenment | 25761 / 3547 / 25763 / 16474 | ✅ | Spend 5 Chakra (CostGauges). |
| Perfect Balance | 69 | ✅ | Perfect Balance (110) ×3, 20 s; from 60 each stack spent opens a Beast Chakra. |
| Form Shift | 4262 | ✅ | Formless Fist (2513), 30 s, not under Perfect Balance. No hit, so no chakra. |
| Masterful Blitz + finishers | 25764, 3545, 36948, 25765, 25882, 25768, 3543, 25769 | ✅ | Formless Fist; handler opens / spends the Nadi, closes the Beast Chakra and the window. All of that also when nobody is hit. A crit opens a chakra. |
| Six-sided Star | 16476 | ✅ | Closes all chakra (cost 99:0), +80 potency for each one open at the press; Six-sided Star (2514) 5 s, param 20 (the client's 20% speed); its crits open none; leaves form / PB / Formless alone. |
| Wind's Reply | 36949 | ✅ | Consumes Wind's Rumination (3842); a crit opens a chakra. |
| Fire's Reply | 36950 | ✅ | Consumes Fire's Rumination (3843); Formless Fist, from an immune enemy too, but not under Perfect Balance, which stays; a crit opens a chakra. |
| Riddle of Fire | 7395 | ✅ | Riddle of Fire (1181) 20 s + Fire's Rumination (3843) 20 s from 100. |
| Riddle of Wind | 25766 | ✅ | Riddle of Wind (2687) 15 s, half the auto-attack delay + Wind's Rumination (3842) 15 s from 96. |
| Riddle of Earth | 7394 | ⚠️ | Riddle of Earth (1179) 10 s, 20% mitigation (Mitigation table) + Earth's Rumination (3841) 30 s. Earth's Resolve (1180) and its regen on taking damage are not granted. |
| Earth's Reply | 36944 | ➖ | Heal; consumes Earth's Rumination. |
| Brotherhood | 7396 | ✅ | Brotherhood (1185) + Meditative Brotherhood (1182), 20 s, to self and party within 30 y; chakra cap 10 while the monk holds 1185, and chakra above five close as it ends. |
| Mantra | 65 | ✅ | Mantra (102), 15 s, to self and party within 30 y. |
| Thunderclap | 25762 | ➖ | Gap closer; charges are client-side. |

## Passive behaviour
- A run starts with Formless Fist (30 s) and five chakra.
- **Forms.** The forms, Perfect Balance and Formless Fist share one Status-sheet exclusion group (31): one shows at a time, so Perfect Balance and Formless Fist take the held form's place. A form weaponskill under Perfect Balance spends a stack, opens the Beast Chakra of the form it changes to (Enhanced Perfect Balance, 60) and changes no form (a form would end Perfect Balance). Otherwise it ends Formless Fist and changes form. Only the form weaponskills touch forms, Formless Fist and Perfect Balance.
- **Misses and immune enemies.** A form weaponskill that hits nobody, or only immune enemies, keeps the form and Formless Fist, neither gives nor spends Fury and opens no chakra. Under Perfect Balance it spends its stack and opens its Beast Chakra all the same, so a blitz can be readied with nothing in reach.
- **Chakra from hits** (`MonkChakraEffect`):
  - Deep Meditation: the critical the hit shows opens one, 80% of the time at 38-73, always from 74; one a press, on however many enemies. Bootshine, Leaping Opo and Shadow of the Destroyer crit for certain with the Opo-opo Form Bonus. Six-sided Star's crits never count.
  - The monk's own Meditative Brotherhood: one more per weaponskill, always from 88 (Enhanced Brotherhood), 20% below. It comes as the hit lands (0.4-1.6 s after the press, by weaponskill), if the monk holds the buff then.
  - Each party member holding the monk's Meditative Brotherhood: a 20% chance each GCD, on a 2.5 s cadence from a random phase (`MonkStateHandler`), as the sim's bots land none.
  - Cap 5, 10 while the monk holds Brotherhood; those above 5 close as it ends.
- **Blitz window.** The third Beast Chakra sets BlitzTimeRemaining to 20 s, which the client counts down; three still unspent then close. One or two close when Perfect Balance runs out. The Nadi and Fury stay either way. A finisher zeroes the window.
- **Speed** (`HasteHandler`). Greased Lightning: weaponskills and auto-attacks take 95% of their time, 90% from 20, 85% from 40, 80% from 76. Riddle of Wind halves the auto-attack delay again.

## Unverified (decided on the best evidence)
- Which of the party's actions roll under Meditative Brotherhood. The rate fits real play.
- Below 74, an area weaponskill that crits on several enemies rolls the 80% once.

## Role actions
Second Wind ➖, Leg Sweep ➖ (bosses immune), Bloodbath ✅, Feint ✅, Arm's Length ✅, True North ✅ (shared Roles table).

## Not simulated
- **Earth's Resolve (1180)** on taking damage under Riddle of Earth.
