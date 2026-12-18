# Scholar (SCH)

_✅ works · ⚠️ partial · ❌ not simulated · ➖ nothing to simulate (pure damage/heal/mitigation, or a native game button-swap)._

Server side: `Jobs/Data/Scholar.cs` (table) and `Jobs/ScholarStateHandler.cs` (fairy state, Faerie Gauge, Seraph
timer, Dissipation, Fey Union, Galvanize barriers, Recitation MP, Deployment Tactics, Seraphism aura). Every status
shows the player as its source. Tests: `ScholarRotationTests`.

## The fairy
The fairy is a real pet (`Core/SimObjects/Pets`): spawned as retail spawns it, named the player's own by
ActorControlSelf 257 (Dalamud's `BuddyList.PetBuddy`, VBM's `ActivePet`) and given its row in the client's PetInfo
by 260, which is what the client's own action gates read. Party bots' and multiplayer peers' Scholars get theirs too.
- Eos walks in with the Scholar. Summon Seraph swaps her for Seraph for 22 s, then Eos returns. Dissipation sends
  her away; she returns about 30.5 s after the press. Summon Eos brings her back if none is out. The owner's death
  takes the fairy for good.
- The client's own gates (secondary cost types 40 / 94 / 102 / 77) open and close with the pet. Nothing is lifted.
- Each order is played by the fairy itself (Whispering Dawn → 803, Fey Illumination → 805, Fey Blessing → 16544,
  Consolation → 16547, Seraph's 16550 / 16551, Aetherpact → Fey Union 7438) about 0.17 s after the press. Its
  statuses land when the fairy acts (the Scholar table's `FairyOrder`, a bot Scholar's too), centred on the fairy,
  with the player as source (UNVERIFIED: on retail the source may be the pet), and ride in the fairy's ActionEffect
  with its heals: Fey Blessing 320, Consolation 250, Whispering Dawn's regen 80 a tick (0x604 in the Scholar's
  name), all from the Scholar's stats. Fey Union shows the fairy as its source; it and its heal stay on the
  Scholar's own Aetherpact.
- Eos's Embrace (every 3.32 s) and Seraph's Seraphic Veil (every 3.75 s) are played on the most injured member in
  40 y with a Heal: 180 from 85 (trait 493), 150 below (remembered, UNVERIFIED). Seraphic Veil's barrier isn't
  modelled.
- Pet commands (Heel, Stay, Place, Guard, Steady, Sic) move the fairy and set its order. Away sends her off the
  field as retail's other removals do; she stays gone, the next pull included, until Summon Eos.

## Actions
| Action | ID | Status | Note |
|--------|----|:------:|------|
| Ruin / Broil (I–IV), Ruin II, Art of War (I/II), Physick, Resurrection | | ➖ | MP charged by ManaHandler |
| Bio / Bio II / Biolysis | 17864 / 17865 / 16540 | ✅ | Enemy DoT 179 / 189 / 1895, 30 s (Bio II is the lv70 form). |
| Summon Eos | 17215 | ✅ | Brings Eos back when none is out (see above). |
| Adloquium | 185 | ✅ | Target Galvanize 297, 30 s; + Catalyze 1918 under Recitation (forced critical); free under Recitation (MP given back). |
| Succor / Concitation | 186 / 37013 | ✅ | Party (20 y) Galvanize 297, 30 s; free under Recitation and consumes it (Succor up to 95, Concitation from 96). |
| Manifestation / Accession | 37015 / 37016 | ✅ | Galvanize as Adloquium / Concitation; not Recitation consumers (tooltip lists only the four). |
| Emergency Tactics | 3586 / 37037 | ✅ | 792, 15 s; the next barrier spell grants no Galvanize/Catalyze and consumes it. |
| Aetherflow | 166 | ✅ | Aetherflow 3; restores 20% max MP. |
| Energy Drain / Lustrate / Sacred Soil / Indomitability / Excogitation | 167 / 189 / 188 / 3583 / 7434 | ✅ | −1 Aetherflow (cost 30); Faerie Gauge +10 from 70, in combat, with Eos (or Seraph from 80) out. |
| Excogitation | 7434 | ✅ | Target 1220, 45 s. |
| Recitation | 16542 | ✅ | 1896, 15 s; Indomitability / Excogitation cost no Aetherflow (FreeUnder). |
| Sacred Soil | 188 | ⚠️ | Gauge parts ✅; its ground area (299, regen 1944 from 78) is not modelled. |
| Deployment Tactics | 3585 | ✅ | Copies the target's own Galvanize (time left) to the party within 30 y of it. |
| Dissipation | 3587 | ✅ | Aetherflow 3; 791, 30 s; `DismissedFairy` = 6 (Eos) for 30 s; the fairy is away. |
| Chain Stratagem | 7436 | ✅ | Enemy 1221, 20 s; Impact Imminent (3882, 30 s) only from 92. |
| Baneful Impaction | 37012 | ✅ | Consumes Impact Imminent; enemy DoT 3883, 15 s. |
| Aetherpact / Dissolve Union | 7437 / 7869 | ✅ | −10 Faerie Gauge; Fey Union 1223 on the target (no timer); −10 every 3 s; ends at 0 gauge, on re-press (the button becomes Dissolve Union), another fairy order, Seraph, Dissipation, or the target 30 y away. |
| Whispering Dawn | 16537 | ✅ | Party (20 y) 315, 21 s; under Seraph Angel's Whisper 1874. |
| Fey Illumination | 16538 | ✅ | Party (30 y) 317, 20 s; under Seraph Seraphic Illumination 1875. |
| Fey Blessing | 16543 | ✅ | Eos's 16544 heals the party (20 y) around her, 320; ends a Fey Union |
| Summon Seraph | 16545 | ✅ | Seraph 22 s; `SeraphTimer` counts 22000 → 0 ms. Seraphic Veil's auto-barrier is not modelled. |
| Consolation | 16546 | ✅ | Party (30 y) barrier 3098, 30 s (charges: client). |
| Protraction | 25867 | ✅ | Target 2710, 10 s. |
| Expedient | 25868 | ✅ | Party (30 y) Expedience 2712, 10 s + Desperate Measures 2711, 20 s. |
| Seraphism | 37014 | ✅ | 3884, 20 s (swaps are the client's); party within 50 y show its aura 3885 while it lasts; resets Emergency Tactics' recast. (The old 4327 was the PvP status.) |

## Traits
Enhanced Sacred Soil (78): ⚠️ (ground area not modelled). Enhanced Chain Stratagem (92), Succor Mastery (96): ✅.
Recast traits (88, 98): the client's. The rest are potency or native swaps → ➖.

## Unverified / not modelled
- Fey Union's drain interval (taken as the 3 s server tick) and whether Recitation-free Indomitability/Excogitation
  count as Aetherflow actions for the Faerie Gauge (taken as yes).
- `DismissedFairy` value 6 (ClientStructs/Dalamud `DismissedFairy.Eos`); the plugins only test it for non-zero.
- Catalyze from a natural critical (stat-dependent), Seraphic Veil / Embrace's heal numbers, Sacred Soil's area: not modelled.
- Mitigation numbers (299, 2711, 3098, 317) are not in `Mitigation.ByStatusId`.
- Plugin audit (RSR `ScholarRotation`/`SCH_Reborn`/`BeirutaSCH`, Wrath `SCH`, XIVCombo `SCH`): `Aetherflow`,
  `FairyGauge`, `SeraphTimer`, `DismissedFairy`, the statuses and the pet (`PetBuddy`, Fey Union's source) are all there.
