# White Mage (WHM)

_✅ works · ⚠️ partial · ❌ not simulated · ➖ nothing to simulate (pure damage/heal/mitigation, or a native game button-swap)._

Server side: `Jobs/Data/WhiteMage.cs` (table) and `Jobs/WhiteMageStateHandler.cs` (Lily, Thin Air / Freecure MP,
Temperance aura, Liturgy's second press). Every status shows the player as its source. Tests:
`WhiteMageRotationTests` (levels 70 / 80 / 90 / 100 where they differ).

## Actions
| Action | ID | Status | Note |
|--------|----|:------:|------|
| Stone → … → Glare III | 119… | ➖ | native upgrade chain |
| Cure | 120 | ✅ | 15% Freecure (155, 15 s), from 32. |
| Cure II | 135 | ✅ | Free under Freecure (MP given back) and consumes it; Thin Air is then kept. |
| Aero / Aero II / Dia | 121 / 132 / 16532 | ✅ | Enemy DoT 143 / 144 / 1871, 30 s (Aero II is the lv70 form). |
| Medica / Raise / Cure III / Benediction / Tetragrammaton | | ➖ | heals; MP charged by ManaHandler |
| Medica II / Medica III | 133 / 37010 | ✅ | Party (20 y) regen 150 / 3880, 15 s. |
| Regen | 137 | ✅ | Target 158, 18 s. |
| Presence of Mind | 136 | ✅ | 157, 15 s; + Sacred Sight (3879) ×3, 30 s, only from 92. Haste is the client's own (from 157). |
| Holy / Holy III | 139 / 25860 | ⚠️ | The 4 s stun is not applied (it would lock scripted enemies' actions; bosses are immune anyway). |
| Asylum | 3569 | ❌ | Ground area (739 / 1911, heal-up 1912 from 78) not modelled. |
| Assize | 3571 | ✅ | Restores 5% max MP (500). |
| Thin Air | 7430 | ✅ | 1217, 12 s; the next action that costs MP is free (MP given back, never more than was charged) and consumes it; actions with no MP cost (Lily spells, Glare IV, abilities) keep it. |
| Divine Benison | 7432 | ✅ | Target barrier 1218, 15 s (charges: client). |
| Plenary Indulgence | 7433 | ✅ | Confession 1219, 10 s, self + party 30 y. |
| Afflatus Solace / Rapture | 16531 / 16534 | ✅ | −1 Lily (cost 57); +1 Blood Lily only from 74 (Transcendent Afflatus). |
| Afflatus Misery | 16535 | ✅ | −3 Blood Lily (cost 56). |
| Temperance | 16536 | ✅ | Self 1872, 20 s; party within 50 y show its aura 1873 (no timer) while it lasts; Divine Grace (3881, 30 s) only at 100. |
| Aquaveil | 25861 | ✅ | Target 2708, 8 s. |
| Liturgy of the Bell | 25862 / 28509 | ⚠️ | 2709 ×5, 20 s. While it lasts the button is its second press (28509), and the client's refusal of it (no bell object) is lifted; the second press ends it. Stacks spent by hits taken are not modelled. |
| Glare IV | 37009 | ✅ | Spends 1 Sacred Sight. |
| Divine Caress | 37011 | ✅ | Consumes Divine Grace; barrier 3903, 10 s, self + party 30 y; Divine Aura (3904, 15 s) on each holder when it runs out. |
| Aetherial Shift | 37008 | ➖ | client movement |

## Passive
- **Lily**: +1 every 20 s, only while the party is in combat (trait 196 "engaged in combat"); `LilyTimer` counts
  0 → 20000 ms and holds out of combat; empty at 3 Lilies.
- **MP**: spells charged by ManaHandler (the client's cost); Thin Air / Freecure refunds as above; Assize +5%; Lucid
  Dreaming (role table). No Piety bonus.

## Traits
Freecure (32), Secret of the Lily (52), Transcendent Afflatus (74), Enhanced Presence of Mind (92), Enhanced
Temperance (100): ✅. Charge traits (88, 98): the client's. The rest are potency or native swaps → ➖.

## Unverified / not modelled
- Thin Air spared by actions with no MP cost: from the tooltip ("executed without MP cost") and RSR (only spends
  it on a next GCD whose MPNeed passes a threshold); no in-game capture.
- Freecure and Thin Air both up on Cure II: Freecure is taken to cover it and Thin Air to stay.
- Temperance's party aura id 1873 (Status sheet: permanent, "Damage taken is reduced"); the caster is taken to be
  covered by 1872 itself (its description covers "nearby party members").
- Liturgy's second-press swap is answered by the sim from 2709 (the retail swap follows the bell object, which lasts
  as long as the stacks).
- Asylum's ground area, Liturgy's hit-driven stack spend, Holy's stun: not modelled.
- Mitigation numbers (1873, 1219, 2708, 1218, 3903) are not in `Mitigation.ByStatusId`, so hit lethality ignores them.
- Whether the retail Lily timer keeps running at 3 Lilies (the sim empties it): unverified; RSR/Wrath only read it
  below 3.
- Plugin audit (RSR `WhiteMageRotation`/`WHM_Reborn`/`BeirutaWHM`, Wrath `WHM`, XIVCombo `WHM`): `Lily`,
  `BloodLily`, `LilyTimer` (elapsed ms) and every status they read are written with retail values; no gap found in
  the job's files. Liturgy's stacks never fall to hits (RSR's "healing lockout" lasts the full 20 s) for want of a
  player-was-hit hook.
