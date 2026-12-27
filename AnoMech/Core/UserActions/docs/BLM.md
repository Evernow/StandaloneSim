# Black Mage (BLM)

_✅ works · ⚠️ partial · ❌ not simulated · ➖ nothing to simulate (pure damage/heal/mitigation, or a native game button-swap)._

## Actions
| Action | ID | Status | Note |
|--------|----|:------:|------|
| Blizzard | 142 | ✅ | +1 Umbral Ice, or ends Astral Fire; MP as every ice spell (see Ice MP) |
| Fire | 141 | ✅ | +1 Astral Fire, or ends Umbral Ice; 40% Firestarter (permanent) from 42; spends a heart in AF |
| Transpose | 149 | ✅ | AF↔UI 1; Thunderhead, Paradox arm |
| Thunder | 144 | ✅ | the player's DoT (161, 24 s) on the target; consumes Thunderhead |
| Blizzard II | 25793 | ✅ | UI III from 35 |
| Scathe | 156 | ➖ | |
| Fire II | 147 | ✅ | AF III from 35; spends a heart in AF |
| Thunder II | 7447 | ✅ | DoT 162 (18 s) on every enemy around the target; Thunder DoTs share exclusion group 62 |
| Manaward | 157 | ✅ | 168 (20 s), a 30% barrier in Mitigation |
| Manafont | 158 | ✅ | +10000 MP, AF III, 3 hearts, Thunderhead (permanent), Paradox from 90 |
| Fire III | 152 | ✅ | AF III; spends a heart in AF; with Firestarter, which it consumes, no MP and no heart |
| Blizzard III | 154 | ✅ | UI III |
| Umbral Soul | 16506 | ✅ | in combat +1 UI, +1 heart, MP by the UI held before it; out of combat UI III, 3 hearts, full MP |
| Freeze | 159 | ✅ | 3 Umbral Hearts |
| Thunder III | 153 | ✅ | DoT 163 (27 s) |
| Aetherial Manipulation | 155 | ➖ | |
| Flare | 162 | ✅ | AF III, +3 Astral Soul (100), all hearts; with a heart it leaves 34% of the MP, else none |
| Ley Lines | 3573 | ✅ | Circle of Power (738) from 0.5 s on while within 3 y of where it was placed, the circle drawn from 0.7 s on: casts and recasts of spells 15% faster; Retrace moves it |
| Blizzard IV | 3576 | ✅ | 3 Umbral Hearts |
| Fire IV | 3577 | ✅ | +1 Astral Soul (100); spends a heart |
| Between the Lines | 7419 | ➖ | |
| Thunder IV | 7420 | ✅ | DoT 1210 (21 s) on every enemy around the target |
| Triplecast | 7421 | ✅ | grants status 1211 (3 stacks); each of the next 3 spells is instant and decrements a stack; Swiftcast is spent first |
| Foul | 7422 | ✅ | spends 1 Polyglot; instant from 80 (Swiftcast kept) |
| Despair | 16505 | ✅ | AF III, all MP; instant at 100 (Triplecast kept) |
| Xenoglossy | 16507 | ✅ | spends 1 Polyglot |
| High Fire II | 25794 | ✅ | as Fire II |
| High Blizzard II | 25795 | ✅ | as Blizzard II |
| Amplifier | 25796 | ✅ | +1 Polyglot up to the level's cap |
| Paradox | 25797 | ✅ | spends the marker and its MP (cost type 76); in AF permanent Firestarter; in UI no stack |
| High Thunder | 36986 | ✅ | DoT 3871 (30 s) |
| High Thunder II | 36987 | ✅ | DoT 3872 (24 s) on every enemy around the target |
| Retrace | 36988 | ✅ | moves the circle to the player; it works again after 0.5 s, and the old one stays drawn until Ley Lines ends |
| Flare Star | 36989 | ✅ | gated on full Astral Gauge (6 Astral Soul), spent on use |

## Traits
| Trait | Status | Note |
|-------|:------:|------|
| Aspect Mastery / Enochian | ✅ | no element timer; EnochianTimer is the 30 s Polyglot countdown (written from 70) |
| Polyglot caps | ✅ | 1 at 70, 2 at 80, 3 at 98 |
| Ice MP | ✅ | Blizzard I to IV, High Blizzard II and Freeze restore 2500 / 5000 / 10000 by the Umbral Ice they were cast in, nothing out of Astral Fire or neutral |
| Umbral Heart / Astral Soul | ✅ | hearts from Freeze/Blizzard IV (58); kept over a swap, gone when the element ends; Astral Soul from Fire IV/Flare at 100, gone with AF |
| Thunderhead | ✅ | permanent; granted on entering or swapping an element, and by Manafont |
| Paradox arming | ✅ | from 90, on a swap out of AF III or out of UI III with 3 hearts, and by Manafont |
| Astral Fire MP | ✅ | no regen in AF, Lucid Dreaming included (JobTable ManaRate) |
| Enhanced Foul / Enhanced Astral Fire | ✅ | Foul instant from 80, Despair instant at 100 (CastTimeHandler) |

## Role actions
Addle, Lucid Dreaming and Surecast ✅ (Roles table); Sleep — ➖. Swiftcast ✅ (167 → next spell instant, before Triplecast).

## Unverified
- The Polyglot countdown when the element is dropped (Fire in Umbral Ice, Blizzard in Astral Fire): it starts anew
  with the next element.
