# Summoner (SMN)

_✅ works · ⚠️ partial · ❌ not simulated · ➖ nothing to simulate (pure damage/heal/mitigation, or a native game button-swap)._

## Actions
| Action | ID | Status | Note |
|--------|----|:------:|------|
| Ruin / Ruin II / Ruin III | 163/172/3579 | ➖ | |
| Physick | 16230 | ➖ | |
| Summon Carbuncle | 25798 | ✅ | a real pet (see Pets below); the Summoner walks in with Carbuncle |
| Radiant Aegis | 25799 | ✅ | 2702 (30 s), a 20% barrier in Mitigation, landing with Carbuncle's 25841 (0.31 s after the press) and listed in it; 2 charges from 88 are the client's |
| Aethercharge | 25800 | ❌ | below 58 only; its Arcanum are not modelled |
| Gemshine | 25883 | ✅ | spends 1 Attunement; native swap to aspected Rite keys on the gauge we write; aspected MP (cost types 72-74) charged |
| Precious Brilliance | 25884 | ✅ | AoE attunement spender |
| Outburst | 16511 | ➖ | AoE nuke |
| Ruin IV | 7426 | ✅ | consumes Further Ruin (2701) |
| Energy Drain | 16508 | ✅ | Aetherflow set to 2; Further Ruin (2701, 60s) from 62 |
| Energy Siphon | 16510 | ✅ | Aetherflow set to 2; Further Ruin (2701, 60s) from 62 |
| Fester | 181 | ✅ | spends 1 Aetherflow |
| Painflare | 3578 | ✅ | spends 1 Aetherflow |
| Necrotize | 36990 | ✅ | spends 1 Aetherflow |
| Summon Ifrit / Ifrit II | 25805/25838 | ✅ | Fire Attunement (2), spends Ruby Arcanum; Ifrit's Favor (2724) from 86; the egi replaces Carbuncle for 6.1 s (see Pets) |
| Summon Titan / Titan II | 25806/25839 | ✅ | Earth Attunement (4), spends Topaz Arcanum; egi as Ifrit's |
| Summon Garuda / Garuda II | 25807/25840 | ✅ | Wind Attunement (4), spends Emerald Arcanum; Garuda's Favor (2725) from 86; egi as Ifrit's |
| Ruby/Topaz/Emerald Ruin (I–III) | 25808–25813, 25817–25819 | ✅ | sub-72 aspected Gemshine forms; spends 1 Attunement |
| Ruby/Topaz/Emerald Outburst | 25814/25815/25816 | ✅ | sub-74 aspected AoE forms; spends 1 Attunement |
| Ruby/Topaz/Emerald Rite | 25823/25824/25825 | ✅ | spends 1 Attunement; Topaz Rite → Titan's Favor (2853) from 86 |
| Ruby/Topaz/Emerald Disaster | 25827/25828/25829 | ✅ | spends 1 Attunement |
| Ruby/Topaz/Emerald Catastrophe | 25832/25833/25834 | ✅ | spends 1 Attunement; Topaz Catastrophe → Titan's Favor (2853) from 86 |
| Dreadwyrm Trance | 3581 | ✅ | 15 s summon timer + the three Arcanum (no status: 3228 is PvP) |
| Astral Impulse / Astral Flare | 25820/25821 | ➖ | in-trance nuke; gate we set |
| Deathflare | 3582 | ➖ | in-trance; gate we set |
| Astral Flow | 25822 | ✅ | native swap per trance/favor; all gates set |
| Searing Light | 25801 | ✅ | Searing Light (2703, 20s) on the player and party; Ruby's Glimmer (3873, 30s) from 96 |
| Summon Bahamut | 7427 | ✅ | 15 s summon timer + the three Arcanum; Demi-Bahamut replaces Carbuncle for 15 s (see Pets) |
| Enkindle Bahamut | 7429 | ✅ | the demi plays Akh Morn (7449) 0.19 s after the press: 1300 on its target, 50% less on every enemy within 5 y of it |
| Summon Phoenix | 25831 | ✅ | 15 s summon timer + the three Arcanum (no status: 3229 is PvP); Demi-Phoenix as Bahamut, opening with Everlasting Flight (16517) |
| Fountain of Fire / Brand of Purgatory | 16514/16515 | ➖ | in-trance nuke; gate we set |
| Rekindle | 25830 | ✅ | Rekindle (2704, 30 s) on the target |
| Enkindle Phoenix | 16516 | ✅ | Revelation (16518), as Enkindle Bahamut |
| Crimson Cyclone | 25835 | ✅ | consumes Ifrit's Favor; grants Crimson Strike Ready (4403) |
| Crimson Strike | 25885 | ✅ | consumes Crimson Strike Ready |
| Mountain Buster | 25836 | ✅ | consumes Titan's Favor |
| Slipstream | 25837 | ✅ | consumes Garuda's Favor |
| Searing Flash | 36991 | ✅ | consumes Ruby's Glimmer |
| Lux Solaris | 36997 | ✅ | consumes Refulgent Lux; heal |
| Summon Solar Bahamut | 36992 | ✅ | Refulgent Lux (3874, 30s) + 15 s summon timer + the three Arcanum; Solar Bahamut as Bahamut |
| Umbral Impulse / Umbral Flare / Sunflare | 36994/36995/36996 | ➖ | in-trance nuke; solar gauge we set |
| Luxwave | 36993 | ➖ | pet-window nuke |
| Enkindle Solar Bahamut | 36998 | ✅ | Exodus (36999), as Enkindle Bahamut |

## Traits
| Trait | Status | Note |
|-------|:------:|------|
| Demi cycle | ✅ | the next demi turns at the end of each summon: Bahamut only below 80, Bahamut↔Phoenix from 80, at 100 Solar between each (starting on Solar) |
| Enhanced summons (86) | ✅ | Ifrit's/Garuda's/Titan's Favor |
| Enhanced Searing Light (96) | ✅ | Ruby's Glimmer |

## Pets
Every pet is a real one (`Core/SimObjects/Pets`): spawned as retail spawns it, named the player's own by ActorControlSelf
257 (Dalamud's `BuddyList.PetBuddy`, VBM's `ActivePet`) and given its row in the client's PetInfo by 260, which the
client's own action gates read. Nothing is lifted. Party bots and multiplayer peers get theirs too.
- Carbuncle walks in. A demi replaces it for 15 s; its attack (Wyrmwave 7428 / Scarlet Flame 16519 / Luxwave 36993)
  follows each of the owner's in-trance spells by about 0.6 s (1.08 s at 70). Carbuncle comes back after.
- An egi replaces Carbuncle for 6.1 s and plays its one action 2.1 s after the press: Ruby Ifrit and kin (25852-4,
  lock 4.1) from 90, Ifrit-Egi and kin (25849-51, lock 2.1) below.
- The owner's death takes the pet for good; Summon Carbuncle brings it back.
- Pet actions are played with their ids, locks and timing, and list their damage from the Summoner's stats: Akh
  Morn and the egis' attacks from the owner's tooltips (the owner's own Enkindle / Summon then carries none);
  Wyrmwave 150, Scarlet Flame 150, Luxwave 160, Revelation 1300 and Exodus 1400 (both 50% falloff) are remembered
  pet tooltips (UNVERIFIED). Everlasting Flight's regen isn't modelled.

## Role actions
Addle, Sleep, Lucid Dreaming, Surecast — ➖. Swiftcast ✅ (167 → next spell instant).

## Not simulated / unverified
- The gate types 66 / 92 / 116 (taken as Carbuncle, row 23), 93 (Phoenix, 14) and 144 (Solar Bahamut, 46) in the
  test fakes are UNVERIFIED; the real client decides in game.
- Pet action timings are the midpoints of what retail shows, with no random spread.
- Summoning an egi while another egi's attunement is still up is allowed (unverified).
- The gauge values for the two Solar steps (8 → Bahamut next, 12 → Phoenix next) are unverified.
- Attunement type codes (Fire/Earth/Wind = 1/2/3) are unverified.
- Whether another summon clears an unused favor is unverified and not modelled.
