# Dancer (DNC)

_✅ works · ⚠️ partial · ❌ not simulated · ➖ nothing to simulate (pure damage/heal/mitigation, or a native game button-swap)._

Covered at sync 70, 80, 90 and 100 by `DancerRotationTests`.

## Actions
| Action | ID | Status | Note |
|--------|----|:------:|------|
| Cascade / Windmill | 15989 / 15993 | ✅ | 50% Silken Symmetry (2693, 30s); Esprit +5 (see Esprit). |
| Fountain / Bladeshower | 15990 / 15994 | ✅ | Combo bonus: 50% Silken Flow (2694, 30s); Esprit +5. |
| Reverse Cascade / Rising Windmill | 15991 / 15995 | ✅ | Spends one Symmetry proc (Silken first); 50% feather; Esprit +5, +10 from 84. |
| Fountainfall / Bloodshower | 15992 / 15996 | ✅ | Spends one Flow proc (Silken first); 50% feather; Esprit +5, +10 from 84. |
| Standard Step | 15997 | ✅ | 1818, 15s; draws 2 different steps. The dance clears if 1818 runs out. |
| Technical Step | 15998 | ✅ | 1819, 15s; draws all 4 steps in a random order. |
| Emboite / Entrechat / Jete / Pirouette | 15999-16002 | ✅ | Only the step in DanceSteps[StepIndex] advances it. |
| Standard Finish | 16003 / 16191 / 16192 | ✅ | With a step danced: 1821 (self) and 2105 (partner), 60s, 2% damage for one step and 5% for two; Esprit 1847 (60s) to both from 76. Last Dance Ready (3867, 30s) from 92, even with no step. Clears the dance. |
| Technical Finish | 16004 / 16193-16196 | ✅ | With a step danced: 1822, 20s, self and party within 30y, 1 / 2 / 3 / 5% damage by steps; Esprit 1848 (20s) from 76 to those of them who hold no 1847 from this dancer. Flourishing Finish (2698) from 82, Dance of the Dawn Ready (3869) at 100, both 30s. Clears the dance. |
| Tillana | 25790 | ✅ | Esprit +50; consumes Flourishing Finish. |
| Finishing Move | 36984 | ✅ | As a Double Standard Finish, + Last Dance Ready; consumes Finishing Move Ready. |
| Last Dance | 36983 | ✅ | Consumes Last Dance Ready. |
| Saber Dance | 16005 | ✅ | Spends 50 Esprit. |
| Dance of the Dawn | 36985 | ✅ | Spends 50 Esprit; consumes Dance of the Dawn Ready. |
| Starfall Dance | 25792 | ✅ | Consumes Flourishing Starfall. |
| Fan Dance / Fan Dance II | 16007 / 16008 | ✅ | −1 feather; 50% Threefold Fan Dance (1820, 30s). |
| Fan Dance III / IV | 16009 / 25791 | ✅ | Consume Threefold / Fourfold Fan Dance. |
| Devilment | 16011 | ✅ | 1825, 20s, to self and the dance partner; Flourishing Starfall (2700, 20s) from 90. |
| Flourish | 16013 | ✅ | 3017, 3018, 1820; + 2699 from 86; + 3868 from 96; all 30s. |
| Closed Position | 16006 | ✅ | Closed Position (1823) on self and Dance Partner (1824) on the party member targeted, both permanent and from the player; a previous partner is let go, as by Ending. The partner stays through deaths and from one run to the next. |
| Ending | 18073 | ✅ | Removes both, and from the partner this dancer's 2105, 1847 and Devilment. Technical Finish's buffs stay. |
| Shield Samba | 16012 | ✅ | 1826, 15s, self and party within 30y; 10%, 15% from 98; one exclusion group with Troubadour / Tactician. |
| Improvisation | 16014 | ✅ | 1827, 15s; Rising Rhythm (2696) first after 3.6s, then +1 every 3s to 4; regen 2695, 15s, party within 8y. Ends on any other action or on moving. |
| Improvised Finish | 25789 | ✅ | Barrier 2697, 30s, party within 8y; ends Improvisation. The barrier's size counts with real HP (`Shields`). |
| En Avant | 16010 | ➖ | Native dash and charges. |
| Curing Waltz | 16015 | ➖ | Heal. |

## Esprit
The dancer's own gain comes only from 76 (the Esprit trait) and only while holding an Esprit status (1847 from
Standard Finish, 1848 from Technical Finish): +5 per Cascade-line GCD, +5 per proc GCD (+10 from 84).
Tillana's +50 comes without one.

The party's comes from 76 too: in combat with an enemy up, every living member who holds this dancer's 1847 or 1848 has
a 17.5% chance of +10 every 2.5s. That stands for their GCDs, as the bots press none; for other players the sim doesn't
read their presses either.

## Traits
Potency or native swaps, apart from the level gates above: Esprit (76), Enhanced Technical Finish (82), Enhanced
Esprit (84), Enhanced Flourish (86), Enhanced Devilment (90), Enhanced Standard Finish (92), Enhanced Flourish II
(96), Enhanced Shield Samba II (98), Enhanced Technical Finish II (100).

## Role actions
As BRD: Peloton out of combat only; Leg Graze / Foot Graze not simulated (bosses are immune); Arm's Length in
the Roles table.

## Not simulated / UNVERIFIED
- **Step bonus strength** doesn't show: 1821, 2105 and 1822 look the same whatever the steps, as in real play.
- **Zero-step finishes** still grant Last Dance Ready, Flourishing Finish and Dance of the Dawn Ready.
- **Dance-step HUD write**: whether the `DanceSteps[]` writes reach the on-screen Step Gauge is unconfirmed in game.
