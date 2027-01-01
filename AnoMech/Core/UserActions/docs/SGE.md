# Sage (SGE)

_✅ works · ⚠️ partial · ❌ not simulated · ➖ nothing to simulate (pure damage/heal/mitigation, or a native game button-swap)._

Server side: `Jobs/Data/Sage.cs` (table) and `Jobs/SageStateHandler.cs` (the Eukrasian spells' MP, Soteria's stack
per Kardia heal, Pneuma's heal, Kardia kept from one run to the next). Every status shows the player as its source.
Tests: `SageRotationTests`.

## Actions
| Action | ID | Status | Note |
|--------|----|:------:|------|
| Dosis (I–III), Phlegma (I–III), Dyskrasia (I/II), Psyche, Diagnosis, Prognosis, Egeiro, Icarus | | ➖ | MP (type 3) charged by ManaHandler |
| Eukrasia | 24290 | ✅ | Eukrasia 2606 (no timer) + gauge byte; every Eukrasian spell clears both. |
| Eukrasian Dosis / II / III | 24293 / 24308 / 24314 | ✅ | Enemy DoT 2614 / 2615 / 2616, 30 s (E. Dosis is the lv70 form); 400 MP. |
| Eukrasian Dyskrasia | 37032 | ✅ | Enemies within 5 y: 3897, 30 s, replacing E. Dosis III (exclusion group); 400 MP. |
| Eukrasian Diagnosis | 24291 | ✅ | Target barrier 2607, 30 s; + Differential Diagnosis 2608, 30 s, when the heal is a critical; takes the place of the player's 2609; 800 MP. |
| Eukrasian Prognosis / II | 24292 / 37034 | ✅ | Party (20 y) barrier 2609, 30 s, but not on a member who still holds the player's 2607, which keeps its own time; 800 MP. |
| Kardia | 24285 | ✅ | Self 2604 + Kardion 2605 on the target (no timer); pressing again moves Kardion. Both stay through a death, and the next run starts with them on the same member (`LastingBond`). |
| Soteria | 24294 | ✅ | 2610 ×4, 15 s. An attack that heals through Kardion (Dosis, Phlegma, Dyskrasia, Toxikon and Pneuma, the Eukrasian ones too; not Psyche) spends one, however many enemies it hits, and none when it hits nobody or only immune enemies. |
| Druochole / Ixochole | 24296 / 24299 | ✅ | −1 Addersgall; restore 7% max MP. |
| Kerachole | 24298 | ✅ | −1 Addersgall; party (30 y) 2618, 15 s; Kerakeia 2938 (15 s), the regen, from 78; +7% MP. |
| Taurochole | 24303 | ✅ | −1 Addersgall; target 2619, 15 s (it and Kerachole take each other's place); +7% MP. |
| Zoe | 24300 | ✅ | 2611, 30 s; consumed by the next healing spell (Diagnosis, Prognosis, their Eukrasian forms, Pneuma). The heal shown isn't raised. |
| Pneuma | 24318 | ✅ | The damage; its heal is an action of its own, 27524, 0.57 s after the press: 600 on everyone within 20 y. |
| Pepsis | 24301 | ✅ | Takes the player's 2607 / 2609 off everyone within 20 y. Its heal shows no number. |
| Physis / Physis II | 24288 / 24302 | ✅ | Party regen 2617 / 2620, 15 s; Autophysis 2621 for 10 s, 15 s from 98. |
| Haima | 24305 | ✅ | Target 2612 + Haimatinon 2642 ×5, 15 s. Stacks are used with real HP only (`AutoHeals`). |
| Panhaima | 24311 | ✅ | Party (30 y) 2613 + Panhaimatinon 2643 ×5, 15 s (same caveat). |
| Holos | 24310 | ✅ | Party (30 y) 3003, 20 s + Holosakos 3365, 30 s. |
| Krasis | 24317 | ✅ | Target 2622, 10 s. |
| Rhizomata | 24309 | ✅ | +1 Addersgall. |
| Toxikon / Toxikon II | 24304 / 24316 | ✅ | −1 Addersting. |
| Philosophia | 37035 | ✅ | Self 3898 + self and party (30 y) Eudaimonia 3899, 20 s. |

## Passive
- **Addersgall**: +1 every 20 s in or out of combat (trait 370), `AddersgallTimer` 0 → 20000 ms (TimedGauge), 0 while
  all three are there.
- A pull starts with three Addersgall and three Addersting (`StartingResources`).
- **Addersting** (trait, 66): +1, up to three, when an enemy's hit uses up the Sage's own Eukrasian Diagnosis barrier on
  anyone, or their Eukrasian Prognosis barrier on the Sage. One a hit: Differential Diagnosis goes after Eukrasian
  Diagnosis and gives nothing. Nothing for a barrier that runs out, that Pepsis takes, or whose holder the hit kills.
  A multiplayer peer's own client does the same with the hits the host sends.
- **MP**: the Eukrasian forms' cost type 70 (same ×100 scale: 400 / 800) is charged by the handler.

## Traits
Addersgall (45), Enhanced Kerachole (78), Offensive Magic Mastery I/II, Eukrasian Prognosis Mastery (96), Enhanced
Physis II (98): ✅. Recast traits (88, 94): the client's. Addersting (66): ✅. The rest → ➖.

## Unverified / not modelled
- With the mit plan off there are no healer barrier amounts (they aren't in `Mitigation.ByStatusId`): the first hit that does damage uses
  one up and takes its full damage all the same. In real play a small hit may leave part of it.
- Barriers of one kind: the new one always takes the old one's place; in real play the bigger stays.
- Soteria's stack goes at the press; in real play when the attack lands, 0.6–0.8 s later. Zoe ends with Pneuma's press;
  in real play with its heal.
- Haima / Panhaima stack use, Kardia's and Eudaimonia's heals: with real HP only (`AutoHeals`, `Kits`).
- Plugin audit (RSR `SageRotation`/`SGE_Reborn`/`BeirutaSGE`, Wrath `SGE`, XIVCombo has no SGE combo): every gauge
  field (`Eukrasia`, `Addersgall`, `AddersgallTimer`, `Addersting`) and status they read is written.
