# Dark Knight (DRK)

_✅ works · ⚠️ partial · ❌ not simulated · ➖ nothing to simulate (pure damage/heal, or a native game button-swap)._

Covered at the ultimates' sync levels 70 / 80 / 90 / 100 by `DarkKnightRotationTests`. Statuses carry the player as
their source. MP: the client's own cost is spent per press (`ManaHandler`), and the restores below are added.
`DarkKnightStateHandler` holds Darkside, Dark Arts, Blood Weapon's stacks, Salt and Darkness's hit and Living Shadow's
timer.

A press that hits nobody gives nothing. From an immune enemy the Scarlet Delirium route still goes on, but there is no
MP, Blood, Darkside or cut to Shadowstride's recast. What a press spends is spent either way, except a Blood Weapon
stack.

## Actions
| Action | ID | Status | Note |
|--------|----|:------:|------|
| Hard Slash | 3617 | ✅ | Ends the Scarlet Delirium route. |
| Syphon Strike | 3623 | ✅ | Combo bonus: +600 MP. Ends the Scarlet Delirium route. |
| Unleash | 3621 | ✅ | AoE combo starter. Ends the Scarlet Delirium route. |
| Grit | 3629 | ✅ | Grit (743), permanent; reuse ends it. The client swaps the button off the status. |
| Release Grit | 32067 | ✅ | Removes Grit (743). |
| Unmend | 3624 | ✅ | From 84 cuts Shadowstride's recast by 5 s (Enhanced Unmend). |
| Souleater | 3632 | ✅ | +20 Blood (combo). Ends the Scarlet Delirium route. |
| Stalwart Soul | 16468 | ✅ | +20 Blood + 600 MP (combo). Ends the Scarlet Delirium route. |
| Flood / Edge of Darkness, of Shadow | 16466 / 16467 / 16469 / 16470 | ✅ | 3000 MP, or Dark Arts in its place, when the client's cost is 0; Darkside on the gauge: `DarksideTimer` +30 s, at most 60 s, counted down every frame. What is pressed while it runs does 10% more. No status (751 is the old stance). |
| Blood Weapon | 3625 | ✅ | Below 68 only: Blood Weapon (742, 3 stk) 15 s. |
| Delirium | 7390 | ✅ | Blood Weapon (742, 3 stk) + Delirium (1972, 3 stk) below 96, Delirium (3836, 3 stk) from 96; 15 s. |
| Blood Weapon stacks | — | ✅ | Each weaponskill or spell spends one: +600 MP, +10 Blood from 66. With nobody hit, or the first enemy hit immune, the stack stays. |
| Bloodspiller / Quietus | 7392 / 7391 | ✅ | 50 Blood, or free under Delirium (1972) spending a stack for +200 MP (Bloodspiller) or +500 MP (Quietus). |
| Scarlet Delirium / Comeuppance / Torcleaver | 36928 / 36929 / 36930 | ✅ | Spend a Delirium (3836) stack; route step 1 / 2 / 0; +200 MP each. The step ends 30 s after the route's last action, not with Delirium. No linear-combo marker. |
| Impalement | 36931 | ✅ | Spends a Delirium (3836) stack; +500 MP. Leaves the route's step alone. |
| The Blackest Night | 7393 | ✅ | 3000 MP; barrier (1178) 7 s on the target. Dark Arts (`DarkArtsState` 1) only when the barrier is used up before it runs out. |
| Shadow Wall | 3636 | ✅ | Shadow Wall (747) 15 s. |
| Shadowed Vigil | 36927 | ✅ | Shadowed Vigil (3835) 15 s + Vigilant (3902) 20 s. |
| Dark Mind | 3634 | ✅ | Dark Mind (746) 10 s. |
| Living Dead | 3638 | ⚠️ | Living Dead (810) 10 s; Walking Dead / Undead Rebirth not simulated. |
| Salted Earth | 3639 | ✅ | Salted Earth (749) 15 s on the player, which Salt and Darkness needs. The press itself hits nobody; the patch stays where it was laid and hits every enemy within 5 y (potency 50) 0.76 s after the press, then with each beat of the 3 s tick clock: six times in all. |
| Salt and Darkness | 25755 / 25756 | ✅ | Usable off 749. The hit (25756) is around the patch, wherever the player stands: 500, 25% less for all but the first enemy. |
| Shadowstride | 36926 | ➖ | Dash, native charges. |
| Abyssal Drain / Carve and Spit | 3641 / 3643 | ✅ | +600 MP. |
| Dark Missionary | 16471 | ✅ | 1894 15 s on the party in 30 y. |
| Living Shadow | 16472 | ✅ | `ShadowTimer` 22 s, from 0.8 s after the press, counted down every frame; Scorn (3837) 30 s at 100. The simulacrum is a real pet, spawned 0.87 s after the press: six actions (lock 2.2) 2.2 s apart from 6.9 s, Shadowbringer from 90 and Disesteem at 100; gone 22.1 s after its spawn. Each lists its damage from the Dark Knight's stats, Living Shadow's tooltip potencies: 340 (420 from 88), Shadowbringer 570 and Disesteem 620 with 25% falloff. |
| Oblation | 25754 | ✅ | 2682 10 s on the target. |
| Shadowbringer | 25757 | ➖ | Usable off the Darkside gauge timer. |
| Disesteem | 36932 | ✅ | Consumes Scorn (3837). |

## Role actions
Rampart, Reprisal, Arm's Length, Provoke: `Roles.cs`. Low Blow's stun, Interject, Shirk: not simulated.

## Unverified / not simulated
- **What ends the Scarlet Delirium route**: the single-target combo does in real play; Unleash and Stalwart Soul are
  taken to do the same.
- **Barrier "used up"**: the sim spends a shield whole on the hit counted against it; a barrier that ends with
  time left on a living holder counts as absorbed.
- The heals of Souleater, Abyssal Drain, Carve and Spit and Shadowed Vigil's Vigilant are not shown.
- Living Dead's Walking Dead / Undead Rebirth; Arm's Length's Slow; Low Blow's stun.
