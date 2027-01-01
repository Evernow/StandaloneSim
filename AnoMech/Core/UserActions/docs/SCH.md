# Scholar (SCH)

_✅ works · ⚠️ partial · ❌ not simulated · ➖ nothing to simulate (pure damage/heal/mitigation, or a native game button-swap)._

Server side: `Jobs/Data/Scholar.cs` (table), `Jobs/ScholarStateHandler.cs` (Faerie Gauge, Seraph timer,
`DismissedFairy`, Fey Union, Galvanize barriers, Deployment Tactics, what Seraphism and Sacred Soil give whoever is in
reach), `AetherflowStatusHandler.cs` (the stacks as a status) and `PartyPets.Jobs.cs` (what the fairy does and when).
The Scholar's statuses show the player as their source, the fairy's show the fairy. Tests: `ScholarRotationTests`.

## The fairy
The fairy is a real pet (`Core/SimObjects/Pets`): spawned as retail spawns it, named the player's own by
ActorControlSelf 257 (Dalamud's `BuddyList.PetBuddy`, VBM's `ActivePet`) and given its row in the client's PetInfo
by 260, which is what the client's own action gates read. Party bots' and multiplayer peers' Scholars get theirs too.
- Eos walks in with the Scholar. Summon Seraph swaps her for Seraph for 22 s, then Eos returns. Dissipation sends
  her away; she returns about 30.6 s after the press. Summon Eos brings her back if none is out. The owner's death
  takes the fairy for good.
- The client's own gates (secondary cost types 40 / 94 / 102 / 77) open and close with the pet. Nothing is lifted.
- Each order is played by the fairy itself (Whispering Dawn → 803, Fey Illumination → 805, Fey Blessing → 16544,
  Consolation → 16547, Seraph's 16550 / 16551, Aetherpact → Fey Union 7438): 0.17 s after the press (Fey Blessing
  0.1 s), or once the lock of what she is at has run out (1.1 s after a heal, 1.6 s after an order). A summoned Seraph
  carries out none in her first 2.1 s. Aetherpact always takes 0.55 s, busy or not (longer in real play while she is busy).
- What an order gives lands around the fairy (the Scholar table's `FairyOrder`, a bot Scholar's too) and rides in her
  ActionEffect: her statuses, which run 1.45 s past their length (Consolation's barrier doesn't), Fey Blessing's heal
  320, Consolation's 250, Whispering Dawn's regen 80 a tick (0x604), all from the Scholar's stats.
- An order needs a moment after she acts: Whispering Dawn / Angel's Whisper 1.16 s, Fey / Seraphic Illumination 1.2 s,
  Fey Blessing 0.67 s. If Summon Seraph, Dissipation or the end of Seraph's time takes her away before, nobody keeps it
  and its recast is ready again. A lost Consolation keeps its charge spent (unverified).
- Eos's Embrace and Seraph's Seraphic Veil go every 3.4 s at the most injured member in 40 y, with a Heal of 180 from
  85 (trait 493), 150 below (remembered, unverified); Seraph's first comes 2 s after she is out. None while Fey Union
  runs. Seraphic Veil's barrier isn't modelled.
- Pet commands (Heel, Stay, Place, Guard, Steady, Sic) move the fairy and set its order. Away sends her off the
  field as retail's other removals do; she stays gone, the next pull included, until Summon Eos.

## Actions
| Action | ID | Status | Note |
|--------|----|:------:|------|
| Ruin / Broil (I–IV), Ruin II, Art of War (I/II), Physick, Resurrection | | ➖ | MP charged by ManaHandler |
| Bio / Bio II / Biolysis | 17864 / 17865 / 16540 | ✅ | Enemy DoT 179 / 189 / 1895, 30 s (Bio II is the lv70 form). |
| Summon Eos | 17215 | ✅ | Brings Eos back when none is out (see above). |
| Adloquium | 185 | ✅ | Target Galvanize 297, 30 s; + Catalyze 1918, 30 s, when the heal is a critical, as it always is under Recitation. No MP under Recitation (the client's own cost); consumes it. |
| Succor / Concitation | 186 / 37013 | ✅ | Party (20 y) Galvanize 297, 30 s; no MP under Recitation and consumes it (Succor up to 95, Concitation from 96). |
| Manifestation / Accession | 37015 / 37016 | ✅ | Galvanize as Adloquium / Concitation; not Recitation consumers (tooltip lists only the four), so full MP under it. A critical Manifestation leaves Catalyze. |
| Emergency Tactics | 3586 / 37037 | ✅ | 792, 15 s; the next barrier spell consumes it and grants no Galvanize / Catalyze. |
| Aetherflow | 166 | ✅ | Aetherflow 3, also shown as the status 304 with its stacks; restores 20% max MP. |
| Energy Drain / Lustrate / Sacred Soil / Indomitability / Excogitation | 167 / 189 / 188 / 3583 / 7434 | ✅ | −1 Aetherflow (cost 30); Faerie Gauge +10 from 70, in combat, with Eos (or Seraph from 80) out, free ones under Recitation included; none for an Energy Drain on an immune enemy. |
| Excogitation | 7434 | ✅ | Target 1220 (param 50), 45 s. |
| Recitation | 16542 | ✅ | 1896, 15 s; Indomitability / Excogitation cost no Aetherflow (FreeUnder). |
| Sacred Soil | 188 | ✅ | 298 (1944 from 78) on the Scholar, 15 s; 299, 5 s, on everyone within 15 y of where it was put, given anew every 3 s. The regen shows no numbers. |
| Deployment Tactics | 3585 | ✅ | Copies the target's Galvanize, if it is the Scholar's own, with its time left to the party within 30 y of it. Catalyze isn't spread. |
| Dissipation | 3587 | ✅ | Aetherflow 3; 791, 30 s; `DismissedFairy` = 6 (Eos) for 30.6 s, while the fairy is away. |
| Chain Stratagem | 7436 | ✅ | Enemy 1221, 20 s; Impact Imminent (3882, 30 s) only from 92, from an immune enemy too. |
| Baneful Impaction | 37012 | ✅ | Consumes Impact Imminent; DoT 3883, 15 s, on the target and every enemy within 5 y of it. |
| Aetherpact / Dissolve Union | 7437 / 7869 | ✅ | The press needs 10 Faerie Gauge and costs none. 0.55 s later Fey Union 1223 (no timer) is on the target, from the fairy; then −10 on a beat of 3 s that runs by itself, the first 0.7–3.7 s after the union starts. Ends at 0 gauge, on re-press (the button becomes Dissolve Union), on another fairy order, Seraph, Dissipation, the fairy sent Away, or the target's or the Scholar's death. While the target is over 30 y from the fairy it goes on and costs nothing. Its heal is 300 every 3 s. |
| Whispering Dawn | 16537 | ✅ | Party (20 y) 315, 21 s; under Seraph Angel's Whisper 1874. |
| Fey Illumination | 16538 | ✅ | Party (30 y) 317, 20 s; under Seraph Seraphic Illumination 1875. |
| Fey Blessing | 16543 | ✅ | Eos's 16544 heals the party (20 y) around her, 320; ends a Fey Union. |
| Summon Seraph | 16545 | ✅ | Seraph 22 s; `SeraphTimer` counts 22000 → 0 ms and `DismissedFairy` = 6 (Eos) meanwhile. |
| Consolation | 16546 | ✅ | Party (30 y) barrier 1917, 30 s (charges: client). |
| Protraction | 25867 | ✅ | Target 2710, 10 s. |
| Expedient | 25868 | ✅ | Party (30 y) Expedience 2712, 10 s, param 30 (the client's +30% speed) + Desperate Measures 2711, 20 s. |
| Seraphism | 37014 | ✅ | 3884, 20 s (swaps are the client's); everyone within 50 y, the Scholar too, shows 3885, 5 s, given anew every 3 s; resets Emergency Tactics' recast. |

## Traits
Enhanced Sacred Soil (78), Enhanced Chain Stratagem (92), Succor Mastery (96): ✅.
Recast traits (88, 98): the client's. The rest are potency or native swaps → ➖.

## Unverified / not modelled
- Taken as so: an Excogitation that is free under Recitation fills the Faerie Gauge, as an Indomitability does;
  Seraphism resets a running Emergency Tactics recast.
- With real HP only: Seraphic Veil's barrier and Sacred Soil's regen. Energy Drain's heal (about half its damage) is not modelled.
- With the mit plan off barriers absorb nothing, and a new Galvanize always takes the old one's place; in real play the stronger stays.
- Mitigation numbers (299, 317, 1917, 2711) are not in `Mitigation.ByStatusId`.
- Plugin audit (RSR `ScholarRotation`/`SCH_Reborn`/`BeirutaSCH`, Wrath `SCH`, XIVCombo `SCH`): `Aetherflow`,
  `FairyGauge`, `SeraphTimer`, `DismissedFairy`, the statuses and the pet (`PetBuddy`, Fey Union's source) are all there.
