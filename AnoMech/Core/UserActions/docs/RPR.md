# Reaper (RPR)

_✅ works · ⚠️ partial · ❌ not simulated · ➖ nothing to simulate (pure damage/heal/mitigation, or a native game button-swap)._

Covered at sync levels 70 / 80 / 90 / 100 by `ReaperRotationTests`.

## Actions
| Action | ID | Status | Note |
|--------|----|:------:|------|
| Slice | 24373 | ✅ | Soul +10 |
| Waxing Slice | 24374 | ✅ | combo, Soul +10 |
| Infernal Slice | 24375 | ✅ | combo, Soul +10 |
| Spinning Scythe | 24376 | ✅ | Soul +10 |
| Nightmare Scythe | 24377 | ✅ | combo, Soul +10 |
| Shadow of Death | 24378 | ✅ | Death's Design on the target (player as source): 30 s, +30 s per reapplication, max 60 s. Its Soul needs the target KO'd, which the sim's targets never are. |
| Whorl of Death | 24379 | ✅ | The same on every enemy hit. |
| Soul Slice / Soul Scythe | 24380 / 24381 | ✅ | Soul +50 |
| Harpe | 24386 | ✅ | Soul +10; under Enhanced Harpe spends it and runs Hell's Ingress/Egress's recast on by 5 s. |
| Hell's Ingress / Egress | 24401 / 24402 | ✅ | Enhanced Harpe 10 s; Threshold 10 s from 74. |
| Regress | 24403 | ✅ | spends Threshold |
| Arcane Crest | 24404 | ⚠️ | Crest of Time Borrowed 5 s, a 10 %-max-HP shield. Crest of Time Returned (84, on a fully absorbed barrier) is not modelled. |
| Blood Stalk / Grim Swathe | 24389 / 24392 | ✅ | −50 Soul; Soul Reaver 30 s at 1 stack (also when held at 2); replaces Executioner. |
| Unveiled Gibbet / Gallows | 24390 / 24391 | ✅ | the same |
| Gluttony | 24393 | ✅ | −50 Soul; Soul Reaver ×2 (76-95) or Executioner ×2 (96+), 30 s. |
| Gibbet / Gallows | 24382 / 24383 | ✅ | spend a Soul Reaver; Enhanced Gallows / Gibbet 60 s, spend their own Enhanced; Shroud +10 from 80. |
| Guillotine | 24384 | ✅ | spends a Soul Reaver; Shroud +10 from 80. |
| Executioner's Gibbet / Gallows / Guillotine | 36970 / 36971 / 36972 | ✅ | spend an Executioner; Shroud +10; Enhanced statuses as Gibbet / Gallows. |
| (any other weaponskill or spell) | | ✅ | ends every Soul Reaver and Executioner stack (Soulsow excepted). |
| Arcane Circle | 24405 | ✅ | Arcane Circle 20 s on self and party within 30 y. From 88: Circle of Sacrifice 5 s (self + party), Bloodsown Circle 6 s (self), and Immortal Sacrifice stacks (see below). |
| Plentiful Harvest | 24385 | ✅ | spends every Immortal Sacrifice; Ideal Host 30 s; Perfectio Occulta 30 s at 100. |
| Enshroud | 24394 | ✅ | −50 Shroud, free under Ideal Host (spent); 5 Lemure Shroud, Enshrouded 30 s, gauge timer 30 000 ms; Oblatio 30 s from 92; ends Perfectio Parata. |
| Void / Cross Reaping | 24395 / 24396 | ✅ | −1 Lemure; Enhanced Cross / Void Reaping 30 s; Void Shroud +1 from 86. |
| Grim Reaping | 24397 | ✅ | −1 Lemure; Void Shroud +1 from 86. |
| (Enshroud ending) | | ✅ | on the last Lemure Shroud, on Communio or when Enshrouded runs out: Lemure, Void and the timer go to 0, Enshrouded ends. |
| Lemure's Slice / Scythe | 24399 / 24400 | ✅ | −2 Void Shroud (sheet cost) |
| Sacrificium | 36969 | ✅ | spends Oblatio |
| Communio | 24398 | ✅ | ends Enshroud; Perfectio Parata 30 s only if Perfectio Occulta is up (it replaces it). |
| Perfectio | 36973 | ✅ | spends Perfectio Parata |
| Soulsow | 24387 | ✅ | Soulsow, no expiry |
| Harvest Moon | 24388 | ✅ | Soul +10; spends Soulsow |

## Traits
Enhanced Avatar, Hellsgate (74), Shroud Gauge (80), Void Soul (86), Enhanced Arcane Circle (88), Enhanced Enshroud (92),
Enhanced Gluttony (96) and Enhanced Plentiful Harvest (100) are level-gated as above. Tempered Soul's charges are the
client's own.

## Role actions
Second Wind, Leg Sweep, Bloodbath, Feint, Arm's Length, True North: see Roles.

## Decisions and unverified points
- Immortal Sacrifice: each other party member alive within 30 y gives one stack at the Arcane Circle press (the sim's
  bots press nothing, so they are taken to land an action within Circle of Sacrifice's 5 s); the reaper's own stack comes
  with their next weaponskill, ability or spell while Circle of Sacrifice and Bloodsown Circle are up, and spends their
  Circle of Sacrifice. Stacks last 30 s. Whether a member's Circle of Sacrifice ends on giving its stack is unverified
  (the bots keep theirs).
- Bloodsown Circle is 2972 (RSR, Wrath, VBM), not 2601.
- Crest of Time Borrowed is taken as 2596 (the PvE row with a party-list priority; RSR's name lookup), unverified.
- The client is assumed to count the Enshroud gauge timer down itself, as for Viper's Reawakened timer. Plugins read
  only `EnshroudedTimeRemaining > 0` (XIVCombo's Enshroud → Communio; RSR shows it in its debug panel), which holds
  either way: the sim zeroes it when Enshroud ends.
- Regress: the sim spawns no Hellsgate (OID 0x4C3, which RSR's Regress moves to) and the client's check behind
  Regress's secondary cost 114 is unknown, so whether the client allows Regress in the sim is unverified.
- Enshroud's end leaves Oblatio to run out on its own: unverified.
