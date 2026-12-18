# Bard (BRD)

_✅ works · ⚠️ partial · ❌ not simulated · ➖ nothing to simulate (pure damage/heal/mitigation, or a native game button-swap)._

Covered at sync 70, 80, 90 and 100 by `BardRotationTests`.

## Actions
| Action | ID | Status | Note |
|--------|----|:------:|------|
| Heavy Shot | 97 | ✅ | 20% Hawk's Eye (3861, 30s); the filler at sync 70-75. |
| Straight Shot | 98 | ✅ | Spends one proc: Barrage first, else Hawk's Eye. Upgraded to Refulgent Arrow at 70. |
| Raging Strikes | 101 | ✅ | 125, 20s. |
| Venomous Bite | 100 | ✅ | DoT (124, 45s) on the target; upgraded to Caustic Bite. |
| Bloodletter | 110 | ✅ | Its group (with Heartbreak Shot and Rain of Death) is cut 7.5s by each Mage's Ballad Repertoire. |
| Repelling Shot | 112 | ➖ | Client-side jump. |
| Quick Nock | 106 | ✅ | 20% Hawk's Eye; the AoE filler at sync 70-81. |
| Wide Volley | 36974 | ✅ | Spends one proc (Barrage first). |
| Windbite | 113 | ✅ | DoT (129, 45s) on the target; upgraded to Stormbite. |
| Mage's Ballad | 114 | ✅ | Song (below). Repertoire = 7.5s off Bloodletter's group. |
| The Warden's Paean | 3561 | ✅ | Cleanse (Roles table); on a target with nothing to cleanse, the barrier 866 (30s). What the barrier blocks is not simulated. |
| Barrage | 107 | ✅ | Barrage (128, 10s); Resonant Arrow Ready (3862, 30s) from 96. |
| Army's Paeon | 116 | ✅ | Song; Repertoire stacks to 4. Army's Muse / Ethos (below). |
| Rain of Death | 117 | ➖ | Shares Bloodletter's group. |
| Battle Voice | 118 | ✅ | 141, 20s, self and party within 30y. |
| The Wanderer's Minuet | 3559 | ✅ | Song; Repertoire stacks to 3 (Pitch Perfect). |
| Pitch Perfect | 7404 | ✅ | Spends all Repertoire. |
| Empyreal Arrow | 3558 | ✅ | A certain Repertoire for the song playing (Soul Voice +5 from 80). |
| Iron Jaws | 3560 | ✅ | Renews the DoTs already on its target; 35% Hawk's Eye from 76. |
| Sidewinder | 3562 | ➖ | |
| Troubadour | 7405 | ✅ | 1934, 15s, self and party within 30y. Shares an exclusion group with Tactician / Shield Samba. |
| Caustic Bite | 7406 | ✅ | DoT (1200, 45s) from the player; 35% Hawk's Eye from 76. |
| Stormbite | 7407 | ✅ | DoT (1201, 45s) from the player; 35% Hawk's Eye from 76. |
| Nature's Minne | 7408 | ✅ | 1202, 15s, self and party within 30y. |
| Refulgent Arrow | 7409 | ✅ | Spends one proc (Barrage first). |
| Shadowbite | 16494 | ✅ | Spends one proc (Barrage first). |
| Burst Shot | 16495 | ✅ | 35% Hawk's Eye. |
| Apex Arrow | 16496 | ✅ | Spends all Soul Voice; Blast Arrow Ready (2692, 10s) from 86 when it was 80+. |
| Ladonsbite | 25783 | ✅ | 35% Hawk's Eye. |
| Blast Arrow | 25784 | ✅ | Consumes Blast Arrow Ready. |
| Radiant Finale | 25785 | ✅ | 2722 (self) + 2964 (self and party within 30y), 20s; spends the codas into RadiantFinaleCoda; Radiant Encore Ready (3863, 30s) at 100. |
| Heartbreak Shot | 36975 | ➖ | Shares Bloodletter's group. |
| Resonant Arrow | 36976 | ✅ | Consumes Resonant Arrow Ready. |
| Radiant Encore | 36977 | ✅ | Consumes Radiant Encore Ready. |

## Song Gauge (BardStateHandler)
- A song sets the current and last-played bits, its coda from 90, Repertoire 0 and SongTimer 45000, which the
  sim counts down every frame.
- Song statuses (2216/2217/2218) go to the party within 50y. They are permanent on the Status sheet, so they
  show no timer and end with the song (timer out, another song, or the bard losing hers).
- Repertoire rolls 80% at each 3s mark of the timer (42s down to 3s); no DoT is needed (6.0+). From 80 each
  Repertoire granted adds 5 Soul Voice, a stack past the cap or a Ballad cut on a full group included.
- From 78: leaving the Paeon with Repertoire for another song grants Army's Muse (1932, 10s); the Paeon running
  out with Repertoire grants Army's Ethos (1933, 30s), turned into Muse by the next Ballad or Minuet. Both
  carry the stack count as their param (UNVERIFIED).

## Traits
| Trait | Status | Note |
|-------|:------:|------|
| Heavier Shot / Enhanced Quick Nock | ✅ | 20% Hawk's Eye. |
| Enhanced Empyreal Arrow | ✅ | Empyreal Arrow gives the song's Repertoire. |
| Bite Mastery II | ✅ | 35% Hawk's Eye on Caustic/Stormbite/Iron Jaws from 76 only. |
| Enhanced Army's Paeon | ✅ | Army's Muse / Ethos from 78. |
| Soul Voice | ✅ | +5 per Repertoire from 80. |
| Enhanced Apex Arrow | ✅ | Blast Arrow Ready from 86. |
| Minstrel's Coda | ✅ | Codas from 90. |
| Enhanced Barrage / Enhanced Radiant Finale | ✅ | 96 / 100. |
| Enhanced Troubadour II | ⚠️ | 15% at 98+: the mitigation table holds one value per status, 10%. |

## Role actions
- Peloton: 1199, 30s, to the party within 30y, only out of combat; ends as the party enters combat.
- Arm's Length: Roles table.
- Leg Graze / Foot Graze: not simulated. Bosses are immune, and the sim has no per-enemy immunity.
- Second Wind, Head Graze: ➖.

## Not simulated / UNVERIFIED
- **Army's Paeon / Army's Muse haste**: whether the client takes it from the gauge and status or needs a server
  stat update is unknown.
- **Barrage before Hawk's Eye** when both are up: VBM's reading, unconfirmed in game.
- **RadiantFinaleCoda** (gauge 0x0E) is written as the count of codas Radiant Finale spent: read by no plugin,
  meaning unconfirmed. 2964's param (the 2/4/6% strength) is left 0.
- 2722's 20s duration is assumed from 2964's.
- Whether the server or the client counts SongTimer down: the sim writes it every frame either way.
