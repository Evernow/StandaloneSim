# Sage (SGE)

_✅ works · ⚠️ partial · ❌ not simulated · ➖ nothing to simulate (pure damage/heal/mitigation, or a native game button-swap)._

Server side: `Jobs/Data/Sage.cs` (table) and `Jobs/SageStateHandler.cs` (the Eukrasian spells' MP, Soteria's stack
per Kardia heal). Every status shows the player as its source. Tests: `SageRotationTests`.

## Actions
| Action | ID | Status | Note |
|--------|----|:------:|------|
| Dosis (I–III), Phlegma (I–III), Dyskrasia (I/II), Pneuma, Psyche, Diagnosis, Prognosis, Egeiro, Icarus | | ➖ | MP (type 3) charged by ManaHandler |
| Eukrasia | 24290 | ✅ | Eukrasia 2606 (no timer) + gauge byte; every Eukrasian spell clears both. |
| Eukrasian Dosis / II / III | 24293 / 24308 / 24314 | ✅ | Enemy DoT 2614 / 2615 / 2616, 30 s (E. Dosis is the lv70 form); 400 MP. |
| Eukrasian Dyskrasia | 37032 | ✅ | Enemies within 5 y: 3897, 30 s, replacing E. Dosis III (exclusion group); 400 MP. |
| Eukrasian Diagnosis | 24291 | ✅ | Target barrier 2607, 30 s; 800 MP. Differential Diagnosis (critical) not modelled. |
| Eukrasian Prognosis / II | 24292 / 37034 | ✅ | Party (20 y) barrier 2609, 30 s; 800 MP. |
| Kardia | 24285 | ✅ | Self 2604 + Kardion 2605 on the target (no timer); pressing again moves Kardion. |
| Soteria | 24294 | ✅ | 2610 ×4, 15 s; each Kardia heal (a Kardion-healing spell with Kardion out) spends one. |
| Druochole / Ixochole | 24296 / 24299 | ✅ | −1 Addersgall; restore 7% max MP. |
| Kerachole | 24298 | ✅ | −1 Addersgall; party (30 y) 2618, 15 s; Kerakeia 2938 (15 s) from 78; +7% MP. |
| Taurochole | 24303 | ✅ | −1 Addersgall; target 2619, 15 s (replaces Kerachole); +7% MP. |
| Zoe | 24300 | ✅ | 2611, 30 s; consumed by the next healing spell (Diagnosis, Prognosis, their Eukrasian forms, Pneuma). |
| Pepsis | 24301 | ✅ | Takes the player's 2607 / 2609 off everyone within 20 y. |
| Physis / Physis II | 24288 / 24302 | ✅ | Party regen 2617 / 2620, 15 s; Autophysis 2621 for 10 s, 15 s from 98. |
| Haima | 24305 | ✅ | Target 2612 + Haimatinon 2642 ×5, 15 s. Stack use on absorbed barriers not modelled. |
| Panhaima | 24311 | ✅ | Party (30 y) 2613 + Panhaimatinon 2643 ×5, 15 s (same caveat). |
| Holos | 24310 | ✅ | Party (30 y) 3003, 20 s + Holosakos 3365, 30 s. |
| Krasis | 24317 | ✅ | Target 2622, 10 s. |
| Rhizomata | 24309 | ✅ | +1 Addersgall. |
| Toxikon / Toxikon II | 24304 / 24316 | ⚠️ | −1 Addersting wired, but Addersting is never generated (below). |
| Philosophia | 37035 | ✅ | Self 3898 + self and party (30 y) Eudaimonia 3899, 20 s. |

## Passive
- **Addersgall**: +1 every 20 s in or out of combat (trait 370), `AddersgallTimer` 0 → 20000 ms (TimedGauge). A pull
  starts at 3 (`StartingResources`): the out-of-combat fill has topped it up before any pull, which is what RSR's and
  Wrath's overcap dumps read on retail.
- **MP**: the Eukrasian forms' cost type 70 (same ×100 scale; job guide 400 / 800) is charged by the handler.

## Traits
Addersgall (45), Enhanced Kerachole (78), Offensive Magic Mastery I/II, Eukrasian Prognosis Mastery (96), Enhanced
Physis II (98): ✅. Recast traits (88, 94): the client's. Addersting (66): ❌ (below). The rest → ➖.

## Unverified / not modelled
- **Addersting**: granted when a Eukrasian Diagnosis barrier (anyone) or the Sage's own Eukrasian Prognosis barrier
  is fully absorbed. The sim tracks no healer barrier HP (healer barriers aren't in `Mitigation.ByStatusId`), so it
  never fills and Toxikon stays unusable.
- Eukrasian Dosis is not counted as a Kardia heal (its 7.58 tooltip isn't in the dump; the other attack spells'
  tooltips carry the Kardion line).
- Eukrasian Prognosis II taken to grant 2609 (RSR/Wrath know no other id).
- Haima / Panhaima stack use, Differential Diagnosis, Eudaimonia's heals: not modelled.
- Whether the retail Addersgall timer keeps running at 3 stacks (the sim empties it, as for WHM's Lily): unverified.
- Plugin audit (RSR `SageRotation`/`SGE_Reborn`/`BeirutaSGE`, Wrath `SGE`, XIVCombo has no SGE combo): every gauge
  field (`Eukrasia`, `Addersgall`, `AddersgallTimer`) and status they read is written; Toxikon (Addersting) is the gap
  above, and needs a shared barrier-absorption model.
