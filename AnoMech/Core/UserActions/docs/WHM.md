# White Mage (WHM)

_✅ works · ⚠️ partial · ❌ not simulated · ➖ nothing to simulate (pure damage/heal/mitigation, or a native game button-swap)._

Server side: `Jobs/Data/WhiteMage.cs` (table) and `Jobs/WhiteMageStateHandler.cs` (Lily, Thin Air, Temperance's and
Asylum's auras, Liturgy's second press). Every status shows the player as its source. Tests:
`WhiteMageRotationTests` (levels 70 / 80 / 90 / 100 where they differ).

## Actions
| Action | ID | Status | Note |
|--------|----|:------:|------|
| Stone → … → Glare III | 119… | ➖ | native upgrade chain |
| Cure | 120 | ✅ | 15% Freecure (155, 15 s), from 32. |
| Cure II | 135 | ✅ | Free under Freecure (the client's cost is then 0) and consumes it; Thin Air is then kept. |
| Aero / Aero II / Dia | 121 / 132 / 16532 | ✅ | Enemy DoT 143 / 144 / 1871, 30 s (Aero II is the lv70 form); not on an immune enemy. |
| Medica / Raise / Cure III / Benediction / Tetragrammaton | | ➖ | heals; MP charged by ManaHandler. Raise raises nobody; Benediction shows no number. |
| Medica II / Medica III | 133 / 37010 | ✅ | Party (20 y) regen 150 / 3880, 15 s. |
| Regen | 137 | ✅ | Target 158, 18 s. |
| Presence of Mind | 136 | ✅ | 157, 15 s; + Sacred Sight (3879) ×3, 30 s, only from 92. Casts and recasts take 80% of their time: the server's speed stat, which `HasteHandler` sends as it starts and ends. |
| Holy / Holy III | 139 / 25860 | ⚠️ | The 4 s stun is not applied (it would lock scripted enemies' actions; bosses are immune anyway). |
| Asylum | 3569 | ⚠️ | 739, from 78 1911, on the White Mage for 24 s. From 78 everyone within 15 y of the spot, White Mage included, shows the heal-up 1912 for 5 s, renewed every 3 s. The regen shows no number. |
| Assize | 3571 | ✅ | Damages, heals (400) and restores 5% max MP (500); the heal and the MP come with nobody hit too. |
| Thin Air | 7430 | ✅ | 1217, 12 s; its parameter (-100) makes the client's own cost 0. The next action that costs MP consumes it; actions with no MP cost (Lily spells, Glare IV, abilities) keep it. |
| Divine Benison | 7432 | ✅ | Target barrier 1218, 15 s (charges: client). |
| Plenary Indulgence | 7433 | ✅ | Confession 1219, 10 s, self + party 30 y. |
| Afflatus Solace / Rapture | 16531 / 16534 | ✅ | −1 Lily (cost 57); +1 Blood Lily only from 74 (Transcendent Afflatus). |
| Afflatus Misery | 16535 | ✅ | −3 Blood Lily (cost 56). |
| Temperance | 16536 | ✅ | Self 1872, 20 s; while it lasts everyone within 50 y, White Mage included, shows its aura 1873 for 5 s, renewed every 3 s, so the last one outlives it; Divine Grace (3881, 30 s) only at 100. |
| Aquaveil | 25861 | ✅ | Target 2708, 8 s. |
| Liturgy of the Bell | 25862 / 28509 | ⚠️ | 2709 ×5, 20 s. While it lasts the button is its second press (28509), and the client's refusal of it (no bell object) is lifted; the second press ends it. The bell itself (`PartyPets.PutDown`, a pet of its own as in retail) heals 200 for each stack left 0.13 s later, as it does when it runs out. Hits taken spend stacks with real HP only (`AutoHeals`). |
| Glare IV | 37009 | ✅ | Spends 1 Sacred Sight. |
| Divine Caress | 37011 | ✅ | Consumes Divine Grace; barrier 3903, 10 s, self + party 30 y; Divine Aura (3904, 15 s), which carries the regen, on each holder when it runs out. |
| Aetherial Shift | 37008 | ➖ | client movement |

## Passive
- **Lily**: every run starts with 3, and with a full Blood Lily from 74; +1 every 20 s, only while the party is in
  combat (trait 196 "engaged in combat"); `LilyTimer` counts 0 → 20000 ms and holds out of combat; empty at 3 Lilies.
- **MP**: spells charged by ManaHandler (the client's cost); free under Thin Air and Freecure as above; Assize +5%;
  Lucid Dreaming (role table); the tick in combat has the Piety bonus.

## Traits
Freecure (32), Secret of the Lily (52), Transcendent Afflatus (74), Enhanced Presence of Mind (92), Enhanced
Temperance (100): ✅. Charge traits (88, 98): the client's. The rest are potency or native swaps → ➖.

## Unverified / not modelled
- Freecure and Thin Air both up on Cure II: Freecure is taken to cover it and Thin Air to stay.
- Liturgy's second-press swap is answered by the sim from 2709 (the retail swap follows the bell object, which lasts
  as long as the stacks).
- Asylum's regen and Liturgy's hit-driven stack spend: with real HP only. Raise, Holy's stun: not modelled.
- Mitigation numbers (1873, 1219, 2708, 1218, 3903) are in `Reductions`, not in `Mitigation.ByStatusId`: with the mit plan off, hit lethality ignores them.
- Whether the Lily timer holds out of combat, as here, or runs on: UNVERIFIED.
