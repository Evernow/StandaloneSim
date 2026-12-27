# Red Mage (RDM)

_✅ works · ⚠️ partial · ❌ not simulated · ➖ nothing to simulate (pure damage/heal/mitigation, or a native game button-swap)._

## Actions
| Action | ID | Status | Note |
|--------|----|:------:|------|
| Riposte | 7504 | ➖ | Enchanted swap is native off the White/Black gauge. |
| Jolt | 7503 | ✅ | +2 W/+2 B; Jolt II from 62, Jolt III from 84. |
| Verthunder | 7505 | ✅ | +6 B; 50% Verfire Ready, certain under Acceleration (spent). Verthunder III from 82. |
| Corps-a-corps | 7506 | ➖ | |
| Veraero | 7507 | ✅ | +6 W; 50% Verstone Ready, certain under Acceleration (spent). Veraero III from 82. |
| Scatter | 7509 | ✅ | +3 W/+3 B; spends Acceleration. Impact from 66. |
| Verthunder II | 16524 | ✅ | +7 B. |
| Veraero II | 16525 | ✅ | +7 W. |
| Verfire | 7510 | ✅ | +5 B; consumes Verfire Ready. |
| Verstone | 7511 | ✅ | +5 W; consumes Verstone Ready. |
| Zwerchhau | 7512 | ➖ | Linear combo; Enchanted swap native off gauge. |
| Displacement | 7515 | ➖ | |
| Engagement | 16527 | ➖ | |
| Fleche | 7517 | ➖ | |
| Redoublement | 7516 | ➖ | Linear combo; Enchanted swap native off gauge. |
| Acceleration | 7518 | ✅ | Grants Acceleration + Grand Impact Ready (from 96). |
| Moulinet | 7513 | ➖ | Enchanted swap native off gauge. |
| Vercure | 7514 | ✅ | Heal. A spell like any other for Dualcast and the Mana Stacks. |
| Contre Sixte | 7519 | ➖ | |
| Embolden | 7520 | ✅ | Embolden (1239) on the player: 10% on their own magic damage, nothing on the physical abilities. 1297 on the party: 5% on everything. Thorned Flourish from 92. |
| Manafication | 7521 | ✅ | Grants Magicked Swordplay (3) + Prefulgence Ready (100) + range buff (1971). Cancels the combo; the Mana Stacks stay. |
| Jolt II | 7524 | ✅ | +2 W/+2 B; Jolt III from 84. |
| Verraise | 7523 | ⚠️ | Raises nobody. A spell like any other for Dualcast and the Mana Stacks. |
| Impact | 16526 | ✅ | +3 W/+3 B; under Acceleration, which it spends, 50 more potency (Dualcast kept). |
| Verflare | 7525 | ✅ | +11 B, −3 Mana Stacks, its MP (cost type 78); Verfire Ready certain if White leads before it, else 20%. |
| Verholy | 7526 | ✅ | +11 W, −3 Mana Stacks, its MP; Verstone Ready certain if Black leads before it, else 20%. |
| Reprise | 16529 | ➖ | Enchanted swap native off gauge. |
| Scorch | 16530 | ✅ | +4 W/+4 B; chained after Verflare/Verholy. |
| Verthunder III | 25855 | ✅ | +6 B, 50% Verfire Ready; certain under Acceleration, which it spends (Dualcast kept). |
| Veraero III | 25856 | ✅ | +6 W, 50% Verstone Ready; certain under Acceleration, which it spends (Dualcast kept). |
| Jolt III | 37004 | ✅ | +2 W/+2 B. |
| Magick Barrier | 25857 | ✅ | 2707 (10 s) on the player and party; 10% magic in Mitigation. |
| Resolution | 25858 | ✅ | +4 W/+4 B; chained after Scorch. |
| Vice of Thorns | 37005 | ✅ | Consumes Thorned Flourish. |
| Grand Impact | 37006 | ✅ | +3 W/+3 B; consumes Grand Impact Ready; leaves Dualcast. |
| Prefulgence | 37007 | ✅ | Consumes Prefulgence Ready. |
| Enchanted Riposte | 7527 | ✅ | −20 W/−20 B via cost path (free under Magicked Swordplay); +1 Mana Stack. |
| Enchanted Zwerchhau | 7528 | ✅ | −15 W/−15 B (free under Magicked Swordplay); +1 Mana Stack. |
| Enchanted Redoublement | 7529 | ✅ | −15 W/−15 B (free under Magicked Swordplay); +1 Mana Stack. |
| Enchanted Riposte/Zwerchhau/Redoublement (Manafication) | 45960-45962 | ✅ | Free under Magicked Swordplay; +1 Mana Stack; combo as their base action. |
| Enchanted Moulinet | 7530 | ✅ | −20 W/−20 B (free under Magicked Swordplay); +1 Mana Stack. |
| Enchanted Moulinet Deux | 37002 | ✅ | Mana spend + 1 Mana Stack; decrements Magicked Swordplay. |
| Enchanted Moulinet Trois | 37003 | ✅ | Mana spend + 1 Mana Stack; decrements Magicked Swordplay. |
| Enchanted Reprise | 16528 | ✅ | −5 W/−5 B; grants no stack (correct). |

## Traits
| Trait | Status | Note |
|-------|:------:|------|
| Dualcast | ✅ | The PvE status 1249, 15 s, granted as a hard cast lands, about 0.5 s before its bar ends; consumed by any non-ability action except an Acceleration-reduced cast and Grand Impact. |
| Mana Stacks | ✅ | Any spell but Verflare / Verholy throws them all away as it lands. Weaponskills, abilities and a dropped cast keep them. |

## Role actions
Addle, Lucid Dreaming and Surecast ✅ (Roles table); Sleep — ➖. Swiftcast ✅ (167 → next spell instant; priority Acceleration → Dualcast → Swiftcast).

## Not simulated / unverified
- Mana imbalance: more than 30 apart before the gain, the lower colour gains half, rounded down (boundary and rounding unverified).
- Corps-a-corps / Displacement movement is not modelled.
