# Samurai (SAM)

_✅ works · ⚠️ partial · ❌ not simulated · ➖ nothing to simulate (pure damage/heal/mitigation, or a native game button-swap)._

Covered at sync levels 70 / 80 / 90 / 100 by `SamuraiRotationTests`. Kenki values are the Lv62+ ones (Kenki Mastery II).

## Actions
| Action | ID | Status | Note |
|--------|----|:------:|------|
| Hakaze | 7477 | ✅ | +5 Kenki; the form pressed below Lv92. |
| Gyofu | 36963 | ✅ | +5 Kenki (Hakaze upgrade, 92). |
| Jinpu | 7478 | ✅ | Combo (or Meikyo): +5 Kenki + Fugetsu 40 s. |
| Shifu | 7479 | ✅ | Combo (or Meikyo): +5 Kenki + Fuka 40 s. |
| Yukikaze | 7480 | ✅ | Combo (or Meikyo): +15 Kenki + Setsu. |
| Gekko | 7481 | ✅ | Combo (or Meikyo): +10 Kenki + Getsu; under Meikyo also Fugetsu. |
| Kasha | 7482 | ✅ | Combo (or Meikyo): +10 Kenki + Ka; under Meikyo also Fuka. |
| Fuga | 7483 | ✅ | +5 Kenki; the form pressed below Lv86. |
| Fuko | 25780 | ✅ | +10 Kenki. |
| Mangetsu | 7484 | ✅ | Combo (or Meikyo): +10 Kenki + Fugetsu + Getsu. |
| Oka | 7485 | ✅ | Combo (or Meikyo): +10 Kenki + Fuka + Ka. |
| Enpi | 7486 | ✅ | +10 Kenki; consumes Enhanced Enpi; spends no Meikyo stack. |
| Iaijutsu | 7867 | ➖ | Native swap by Sen count (Sen written by the handler). |
| Higanbana | 7489 | ✅ | Clears Sen; Higanbana DoT 60 s on the target (player as source); +1 Meditation from 80. No Tsubame Ready. |
| Tenka Goken | 7488 | ✅ | Clears Sen; Tsubame-gaeshi Ready 3852 from 74; +1 Meditation from 80. |
| Midare Setsugekka | 7487 | ✅ | Clears Sen; Tsubame-gaeshi 4216 from 74; +1 Meditation from 80. |
| Tendo Goken | 36965 | ✅ | Clears Sen, spends Tendo; Tsubame-gaeshi 4217; +1 Meditation. |
| Tendo Setsugekka | 36966 | ✅ | Clears Sen, spends Tendo; Tsubame-gaeshi 4218; +1 Meditation. |
| Tsubame-gaeshi | 16483 | ➖ | Native swap from the Ready status (the Kaeshi actions' sheet cost). |
| Kaeshi: Goken / Setsugekka | 16485 / 16486 | ✅ | Spend 3852 / 4216. |
| Tendo Kaeshi Goken / Setsugekka | 36967 / 36968 | ✅ | Spend 4217 / 4218. |
| Meikyo Shisui | 7499 | ✅ | 3 stacks, 20 s; each melee combo weaponskill counts as a combo step and spends one (not Enpi, Iaijutsu, Tsubame, Ogi/Kaeshi Namikiri). Tendo 30 s at 100 only. |
| Hissatsu: Shinten / Kyuten / Gyoten / Guren / Senei | 7490 / 7491 / 7492 / 7496 / 16481 | ✅ | Kenki cost from the sheet. |
| Hissatsu: Yaten | 7493 | ✅ | −10 Kenki + Enhanced Enpi 15 s. |
| Hagakure | 7495 | ✅ | +10 Kenki per Sen held, then clears Sen. |
| Meditate | 7497 | ✅ | Meditate 15 s. In combat each 3 s tick (5 ticks) gives +10 Kenki and, from 80, +1 Meditation (max 3). Ends on any other action, on moving or turning. |
| Ikishoten | 16482 | ✅ | +50 Kenki; Ogi Namikiri Ready from 90; Zanshin Ready from 96. |
| Ogi Namikiri | 25781 | ✅ | Spends its Ready; arms Kaeshi: Namikiri (gauge Kaeshi = Namikiri); +1 Meditation. |
| Kaeshi: Namikiri | 25782 | ✅ | Clears the gauge's Kaeshi. Any other weaponskill except a non-Tsubame Iaijutsu also clears it. |
| Zanshin | 36964 | ✅ | −50 Kenki; spends Zanshin Ready. |
| Shoha | 16487 | ✅ | Spends 3 Meditation (sheet cost). |
| Third Eye | 7498 | ⚠️ | Third Eye 4 s, 10 % mitigation. The Kenki +10 when hit is not modelled. |
| Tengentsu | 36962 | ⚠️ | Tengentsu 4 s, 10 % mitigation. Kenki +10 and Tengentsu's Foresight when hit are not modelled. |

## Traits
Enhanced Iaijutsu (74, Tsubame Ready), Enhanced Ikishoten I/II (90/96), Enhanced Meikyo Shisui II (100, Tendo) and
Meditate's Meditation (80) are level-gated as above. Charges, recasts, cast times and Fugetsu/Fuka strength are the
client's own.

## Role actions
Second Wind, Leg Sweep, Bloodbath, Feint, Arm's Length, True North: see Roles.

## Decisions and unverified points
- The gauge's Kaeshi byte holds only Namikiri: since 7.0 Tsubame-gaeshi is gated on the four Ready statuses (each
  Kaeshi's sheet cost), and VBM notes Kaeshi: Namikiri survives a non-Tsubame Iaijutsu, so Iaijutsu write nothing
  there. That every other weaponskill ends Kaeshi: Namikiri is VBM's rule; the wiki names only the melee combo.
- Meditation from Iaijutsu/Ogi below Lv80 is withheld (Shoha, its only spender, is Lv80): unverified.
- Meditate: one Meditation stack per tick, and 5 ticks in 15 s, are unverified (wiki: 50 Kenki total).
- Under Meikyo a combo step used out of combo counts as a combo hit ("without meeting combo prerequisites"):
  `PlayerCombo` sends its marker, read before `SamuraiStateHandler` spends the stack, so the client shows it as the
  combo action (Wrath `RecoveringRotation`, `UseMeikyo`). Whether retail also does this on the last stack is unverified.
- Hits on the player have no hook in UserActions, so Third Eye / Tengentsu's on-hit effects aren't modelled, and the
  10 % lasts the status's 4 s rather than ending on the first hit.
