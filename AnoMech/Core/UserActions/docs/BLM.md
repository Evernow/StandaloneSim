# Black Mage (BLM)

_✅ works · ⚠️ partial · ❌ not simulated · ➖ nothing to simulate (pure damage/heal/mitigation, or a native game button-swap)._

## Actions
| Action | ID | Status | Note |
|--------|----|:------:|------|
| Blizzard | 142 | ✅ | +1 Umbral Ice, or ends Astral Fire; MP by stance |
| Fire | 141 | ✅ | +1 Astral Fire, or ends Umbral Ice; 40% Firestarter (permanent) from 42; spends a heart in AF |
| Transpose | 149 | ✅ | AF↔UI 1; Thunderhead, Paradox arm |
| Thunder | 144 | ✅ | the player's DoT (161) on the target; consumes Thunderhead |
| Blizzard II | 146 | ✅ | |
| Scathe | 156 | ➖ | |
| Fire II | 147 | ✅ | |
| Thunder II | 7447 | ✅ | DoT 162; Thunder DoTs share exclusion group 62 |
| Manaward | 157 | ✅ | 168 (20 s), a 30% barrier in Mitigation |
| Manafont | 158 | ✅ | +10000 MP, AF III, 3 hearts, Thunderhead (permanent), Paradox from 90 |
| Fire III | 152 | ✅ | consumes Firestarter |
| Blizzard III | 154 | ✅ | |
| Umbral Soul | 16506 | ✅ | in combat +1 UI, +1 heart, the stance's MP; out of combat UI III, 3 hearts, full MP |
| Freeze | 159 | ✅ | 3 Umbral Hearts |
| Thunder III | 153 | ✅ | DoT 163 (27 s) |
| Aetherial Manipulation | 155 | ➖ | |
| Flare | 162 | ✅ | AF III, +3 Astral Soul (100), all hearts; leaves a third of the MP with hearts, else none |
| Ley Lines | 3573 | ✅ | Circle of Power (738) while within 3 y of where it was placed; Retrace moves it |
| Blizzard IV | 3576 | ✅ | 3 Umbral Hearts |
| Fire IV | 3577 | ✅ | +1 Astral Soul |
| Between the Lines | 7419 | ➖ | |
| Thunder IV | 7420 | ✅ | DoT 1210 |
| Triplecast | 7421 | ✅ | grants status 1211 (3 stacks); each of the next 3 spells is instant and decrements a stack |
| Foul | 7422 | ✅ | spends 1 Polyglot; instant from 80 (Swiftcast kept) |
| Despair | 16505 | ✅ | AF III, all MP; instant at 100 (Triplecast kept) |
| Xenoglossy | 16507 | ✅ | spends 1 Polyglot |
| High Fire II | 25794 | ✅ | |
| High Blizzard II | 25795 | ✅ | |
| Amplifier | 25796 | ✅ | +1 Polyglot up to the level's cap |
| Paradox | 25797 | ✅ | spends the marker and its MP (cost type 76); in AF permanent Firestarter; in UI no stack |
| High Thunder | 36986 | ✅ | DoT 3871 (30 s) |
| High Thunder II | 36987 | ✅ | DoT 3872 |
| Retrace | 36988 | ✅ | moves the circle to the player |
| Flare Star | 36989 | ✅ | gated on full Astral Gauge (6 Astral Soul), spent on use |

## Traits
| Trait | Status | Note |
|-------|:------:|------|
| Aspect Mastery / Enochian | ✅ | 7.2 gauge: no element timer; EnochianTimer is the 30 s Polyglot countdown (written from 70) |
| Polyglot caps | ✅ | 1 at 70, 2 at 80, 3 at 98 |
| Umbral Heart / Astral Soul | ✅ | hearts from Freeze/Blizzard IV (58); Astral Soul from Fire IV/Flare at 100, gone with AF |
| Thunderhead | ✅ | permanent; granted on entering or swapping an element |
| Paradox arming | ✅ | from 90, on a swap out of AF III or out of UI III with 3 hearts |
| Astral Fire MP | ✅ | no regen in AF, Lucid Dreaming included (JobTable ManaRate) |
| Enhanced Foul / Enhanced Astral Fire | ✅ | Foul instant from 80, Despair instant at 100 (CastTimeHandler) |

## Role actions
Addle, Sleep, Lucid Dreaming, Surecast — ➖. Swiftcast ✅ (167 → next spell instant).

## Unverified
- Hearts clear when the element ends.
- Flare's MP with hearts: a third, rounded down.
- The ice MP restores are by the stance after the cast (2500 / 5000 / 10000).
