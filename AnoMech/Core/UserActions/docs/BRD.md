# Bard (BRD)

_✅ works · ⚠️ partial · ❌ not simulated · ➖ nothing to simulate (pure damage/heal/mitigation, or a native game button-swap)._

Covered at sync 70, 80, 90 and 100 by `BardRotationTests`.

An immune enemy gives no Hawk's Eye, Repertoire, DoT, renewal or Blast Arrow Ready. What the press spends (Repertoire,
Soul Voice, Barrage, Hawk's Eye, a Ready) is spent all the same.

## Actions
| Action | ID | Status | Note |
|--------|----|:------:|------|
| Heavy Shot | 97 | ✅ | 20% Hawk's Eye (3861, 30s); the filler at sync 70-75. |
| Straight Shot | 98 | ✅ | Spends one proc: Barrage first, else Hawk's Eye. Under Barrage three hits on the target, each its own number. Upgraded to Refulgent Arrow at 70. |
| Raging Strikes | 101 | ✅ | 125, 20s. |
| Venomous Bite | 100 | ✅ | DoT (124, 45s) on the target; upgraded to Caustic Bite. |
| Bloodletter | 110 | ✅ | Its group (with Heartbreak Shot and Rain of Death) is cut 7.5s by each Mage's Ballad Repertoire. |
| Repelling Shot | 112 | ➖ | Client-side jump. |
| Quick Nock | 106 | ✅ | 20% Hawk's Eye; the AoE filler at sync 70-81. |
| Wide Volley | 36974 | ✅ | Spends one proc (Barrage first); under Barrage 220 potency, one hit. |
| Windbite | 113 | ✅ | DoT (129, 45s) on the target; upgraded to Stormbite. |
| Mage's Ballad | 114 | ✅ | Song (below). Repertoire = 7.5s off Bloodletter's group. |
| The Warden's Paean | 3561 | ✅ | Cleanse (Roles table), 0.62s after the press; on a target with nothing to cleanse, the barrier 866 (30s) at once. What the barrier blocks is not simulated. |
| Barrage | 107 | ✅ | Barrage (128, 10s); Resonant Arrow Ready (3862, 30s) from 96. |
| Army's Paeon | 116 | ✅ | Song; Repertoire stacks to 4. Army's Muse / Ethos (below). |
| Rain of Death | 117 | ➖ | Shares Bloodletter's group. |
| Battle Voice | 118 | ✅ | 141, 20s, self and party within 30y. |
| The Wanderer's Minuet | 3559 | ✅ | Song; Repertoire stacks to 3 (Pitch Perfect). |
| Pitch Perfect | 7404 | ✅ | Spends all Repertoire; 100 / 220 / 360 potency for 1 / 2 / 3. |
| Empyreal Arrow | 3558 | ✅ | A certain Repertoire for the song playing (Soul Voice +5 from 80). |
| Iron Jaws | 3560 | ✅ | Renews the DoTs already on its target, each with its own potency and the buffs of this press; 35% Hawk's Eye from 76. |
| Sidewinder | 3562 | ➖ | |
| Troubadour | 7405 | ✅ | 1934, 15s, self and party within 30y; 10%, 15% from 98. Shares an exclusion group with Tactician / Shield Samba. |
| Caustic Bite | 7406 | ✅ | DoT (1200, 45s) from the player; 35% Hawk's Eye from 76. |
| Stormbite | 7407 | ✅ | DoT (1201, 45s) from the player; 35% Hawk's Eye from 76. |
| Nature's Minne | 7408 | ✅ | 1202, 15s, self and party within 30y. |
| Refulgent Arrow | 7409 | ✅ | Spends one proc (Barrage first); under Barrage three hits on the target, each its own number. |
| Shadowbite | 16494 | ✅ | Spends one proc (Barrage first); under Barrage 300 potency, one hit an enemy. |
| Burst Shot | 16495 | ✅ | 35% Hawk's Eye. |
| Apex Arrow | 16496 | ✅ | Spends all Soul Voice, 5 potency a point (7 from 94); Blast Arrow Ready (2692, 10s) from 86 when it was 80+. |
| Ladonsbite | 25783 | ✅ | 35% Hawk's Eye. |
| Blast Arrow | 25784 | ✅ | Consumes Blast Arrow Ready. |
| Radiant Finale | 25785 | ✅ | 2722 (self) + 2964 (self and party within 30y), 20s, 2% damage a coda; spends the codas into RadiantFinaleCoda, which keeps their number until the next one; Radiant Encore Ready (3863, 30s) at 100. |
| Heartbreak Shot | 36975 | ➖ | Shares Bloodletter's group. |
| Resonant Arrow | 36976 | ✅ | Consumes Resonant Arrow Ready. |
| Radiant Encore | 36977 | ✅ | Consumes Radiant Encore Ready; 700 / 800 / 1100 potency for the 1 / 2 / 3 codas in RadiantFinaleCoda. |

## Song Gauge (BardStateHandler)
- A song sets the current and last-played bits, its coda from 90, Repertoire 0 and SongTimer 45000. The sim
  writes the timer every frame, with the time to the next 3s mark in the two bytes after it (0x0A).
- Song statuses (2216/2217/2218) go to the party within 50y, 5s at a time, renewed every 3s. After the song runs
  out, or the bard dies, they last what is left of the 5s; another song takes their place at once. They are
  permanent on the Status sheet, so they show no timer.
- Repertoire rolls 80% at each 3s mark of the timer (42s down to 3s); no fight, target or DoT is needed. From 80 each
  Repertoire granted adds 5 Soul Voice, a stack past the cap or a Ballad cut on a full group included.
- From 78: leaving the Paeon with Repertoire for another song grants Army's Muse (1932, 10s); the Paeon running
  out with Repertoire grants Army's Ethos (1933, 30s), turned into Muse by the next Ballad or Minuet. Both
  carry the stack count as their param, which is 0 in real play.
- Speed (`HasteHandler`): the Paeon takes 4% off per Repertoire while it plays, Army's Muse 1 / 2 / 4 / 12% for the
  1 / 2 / 3 / 4 it was made from. Recasts of weaponskills, casts and auto-attacks follow; Ethos gives none.
- The bard's client is told of each Ballad Repertoire (ActorControl 0x5EE), with the group full too.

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
| Enhanced Troubadour II | ✅ | 15% from 98. |

## Role actions
- Peloton: 1199, param 20 (its % speed), 30s, to the party within 30y, only out of combat; ends as the party enters combat.
- Arm's Length: Roles table.
- Leg Graze / Foot Graze: not simulated. Bosses are immune, and the sim doesn't know which enemies can be slowed or bound.
- Second Wind, Head Graze: ➖.

## Not simulated / UNVERIFIED
- What the Song Gauge draws from the time to the next 3s mark and from the message of a Ballad Repertoire is unknown.
- Apex Arrow below 80 Soul Voice: the same potency a point is likely, not certain.
