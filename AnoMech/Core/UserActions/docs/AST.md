# Astrologian (AST)

_✅ works · ⚠️ partial · ❌ not simulated · ➖ nothing to simulate (pure damage/heal/mitigation, or a native game button-swap)._

Server side: `Jobs/Data/Astrologian.cs` (table) and `Jobs/AstrologianStateHandler.cs` (deck, the Star's and
Horoscope's second buttons, Collective Unconscious ring); the Star itself is `PartyPets.PutDown`'s, a pet of its own as
in retail. Every status shows
the player as its source. Tests: `AstrologianRotationTests`.

## Actions
| Action | ID | Status | Note |
|--------|----|:------:|------|
| Malefic (I–IV, Fall), Gravity (I/II), Ascend, Essential Dignity, Benefic II heal | | ➖ | MP charged by ManaHandler; charges are the client's |
| Benefic | 3594 | ✅ | 15% Enhanced Benefic II (815, 15 s), from 36. |
| Benefic II | 3610 | ✅ | Consumes 815. |
| Combust / Combust II / Combust III | 3599 / 3608 / 16554 | ✅ | Enemy DoT 838 / 843 / 1881, 30 s (Combust II is the lv70 form). |
| Aspected Benefic | 3595 | ✅ | Target regen 835, 15 s; + Neutral Sect barrier 1921, 30 s, while Neutral Sect is up. |
| Helios | 3600 | ✅ | Upgrades the player's Horoscope (1890) on everyone it reaches to Horoscope Helios (1891, 30 s). |
| Aspected Helios / Helios Conjunction | 3601 / 37030 | ✅ | Party (20 y) regen 836 / 3894, 15 s; + 1921 under Neutral Sect; upgrades Horoscope. |
| Lightspeed | 3606 | ✅ | 841, 15 s, param −25, which takes 2.5 s off every cast (the client's own). A spell of 2.5 s or less doesn't spend Swiftcast under it; Ascend does. |
| Synastry | 3612 | ✅ | Self 845 + target 846, 20 s. |
| Collective Unconscious | 3613 | ✅ | Self 848 (18 s), ending on the next action, on an item, or when the Astrologian moves or turns; party (30 y) 849, 10 s; Wheel of Fortune 956, 15 s, on everyone within 8 y, given anew every 3 s while 848 lasts. The Astrologian's own auto-attack ends it too. |
| Divination | 16552 | ✅ | Self + party (30 y) 1878, 20 s; Divining (3893, 30 s) only from 92. |
| Oracle | 37029 | ✅ | Consumes Divining; the other enemies within 5 y take 50% less. |
| Celestial Opposition | 16553 | ✅ | Party (20 y) 1879, 15 s. |
| Earthly Star / Stellar Detonation | 7439 / 8324 | ✅ | Earthly Dominance 1224 (10 s) → Giant Dominance 1248 (10 s). While either is up the button is Stellar Detonation, the client's refusal of it (no star object) is lifted, and it ends either about 1.7 s later. The star goes off where it was put, damage and heal within 20 y: Stellar Burst 7440 (205 / 540) when detonated in its first 10 s, Stellar Explosion 7441 (310 / 720) after that or by itself 20.1 s after it was placed. |
| Astral / Umbral Draw | 37017 / 37018 | ✅ | Deck Balance/Arrow/Spire + Lord, or Spear/Bole/Ewer + Lady; `CurrentDraw` (the draw shown next) flips; restores 20% max MP. A pull starts with the whole Astral hand and Umbral Draw next. |
| Play I / II / III, Minor Arcana | 37019–37022 | ✅ | Clear their slot (base + swapped card ids). |
| the Balance / the Spear | 37023 / 37026 | ✅ | Target 3887 / 3889, 15 s. |
| the Arrow / the Bole | 37024 / 37027 | ✅ | Target 3888 / 3890, 15 s. |
| the Spire / the Ewer | 37025 / 37028 | ✅ | Target 3892 (30 s) / 3891 (15 s). |
| Lord / Lady of Crowns | 7444 / 7445 | ✅ | 400 damage on every enemy / 400 heal on the party within 20 y; clear the arcana slot, whether or not anyone is in range. |
| Celestial Intersection | 16556 | ✅ | Target 1889, 30 s. |
| Horoscope | 16557 / 16558 | ✅ | Self + party (30 y) 1890, 10 s. While the player holds 1890 / 1891 the button is its reading (16558), lifted if the client refuses it; the reading takes both off everyone within 30 y. Its heal shows no number. |
| Neutral Sect | 16559 | ✅ | 1892, 20 s; Suntouched (3895, 30 s) only at 100. |
| Sun Sign | 37031 | ✅ | Consumes Suntouched; self + party (30 y) 3896, 15 s. |
| Exaltation | 25873 | ✅ | Target 2717, 8 s. |
| Macrocosmos / Microcosmos | 25874 / 25875 | ✅ | Self + party (20 y) 2718, 15 s, whether or not an enemy is hit; Microcosmos takes every copy off. |

## Traits
Enhanced Benefic (36), Minor Arcana Mastery (70), Enhanced Divination (92), Aspected Helios Mastery (96),
Enhanced Neutral Sect (100): ✅. Charge / recast traits (68, 78, 88, 98): the client's. The rest → ➖.

## Unverified / not modelled
- Stellar Detonation and Horoscope's reading each wait 1 s after the press that opens them.
- The star's burst comes from the player, not from an object of its own.
- The Balance and the Spear both raise anyone's damage by 6%; the tooltips give 3% on the roles a card isn't for.
- A new Neutral Sect barrier always takes the old one's place; in real play the bigger stays.
- Mitigation numbers (849, 3890, 2717, 3896, barriers) are not in `Mitigation.ByStatusId`.
- Plugin audit (RSR `AstrologianRotation`/`AST_Reborn`/`BeirutaAST`, Wrath `AST`, XIVCombo `AST`): `Cards`
  (`Card1-3`/`DrawnCards`, `DrawnCrownCard`), `CurrentDraw` (`ActiveDraw`) and the statuses are written; no gap found.
