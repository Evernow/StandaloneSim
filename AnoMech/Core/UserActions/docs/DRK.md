# Dark Knight (DRK)

_✅ works · ⚠️ partial · ❌ not simulated · ➖ nothing to simulate (pure damage/heal, or a native game button-swap)._

Covered at the ultimates' sync levels 70 / 80 / 90 / 100 by `DarkKnightRotationTests`. Statuses carry the player as
their source. MP: the client's own cost is spent per press (`ManaHandler`), and the restores below are added.
`DarkKnightStateHandler` holds Darkside, Dark Arts, Blood Weapon's stacks and Living Shadow's timer.

## Actions
| Action | ID | Status | Note |
|--------|----|:------:|------|
| Hard Slash | 3617 | ➖ | Linear combo state handled generically. |
| Syphon Strike | 3623 | ✅ | Combo bonus: +600 MP. |
| Unleash | 3621 | ➖ | AoE combo starter. |
| Grit | 3629 | ✅ | Grit (743), permanent; reuse ends it. The client swaps the button off the status. |
| Release Grit | 32067 | ✅ | Removes Grit (743). |
| Unmend | 3624 | ✅ | From 84 cuts Shadowstride's recast by 5 s (Enhanced Unmend). |
| Souleater | 3632 | ✅ | +20 Blood (combo). |
| Stalwart Soul | 16468 | ✅ | +20 Blood + 600 MP (combo). |
| Flood / Edge of Darkness, of Shadow | 16466 / 16467 / 16469 / 16470 | ✅ | 3000 MP, or Dark Arts in its place; Darkside on the gauge: `DarksideTimer` +30 s, at most 60 s, counted down every frame. No status (751 is the old stance). |
| Blood Weapon | 3625 | ✅ | Below 68 only: Blood Weapon (742, 3 stk) 15 s. |
| Delirium | 7390 | ✅ | Blood Weapon (742, 3 stk) + Delirium (1972, 3 stk) below 96, Delirium (3836, 3 stk) from 96; 15 s. |
| Blood Weapon stacks | — | ✅ | Each weaponskill or spell spends one: +600 MP, +10 Blood from 66. |
| Bloodspiller / Quietus | 7392 / 7391 | ✅ | 50 Blood, or free under Delirium (1972) spending a stack for +200 MP. |
| Scarlet Delirium / Comeuppance / Torcleaver | 36928 / 36929 / 36930 | ✅ | Spend a Delirium (3836) stack; route step 1 / 2 / 0; +200 MP each. No linear-combo marker. |
| Impalement | 36931 | ✅ | Spends a Delirium (3836) stack; +500 MP. |
| The Blackest Night | 7393 | ✅ | 3000 MP; barrier (1178) 7 s on the target. Dark Arts (`DarkArtsState` 1) only when the barrier is used up before it runs out. |
| Shadow Wall | 3636 | ✅ | Shadow Wall (747) 15 s. |
| Shadowed Vigil | 36927 | ✅ | Shadowed Vigil (3835) 15 s + Vigilant (3902) 20 s. |
| Dark Mind | 3634 | ✅ | Dark Mind (746) 10 s. |
| Living Dead | 3638 | ⚠️ | Living Dead (810) 10 s; Walking Dead / Undead Rebirth not simulated. |
| Salted Earth | 3639 | ✅ | Salted Earth (749) 15 s on the player, which Salt and Darkness needs. |
| Salt and Darkness | 25755 | ➖ | Usable off 749. |
| Shadowstride | 36926 | ➖ | Dash, native charges. |
| Abyssal Drain / Carve and Spit | 3641 / 3643 | ✅ | +600 MP. |
| Dark Missionary | 16471 | ✅ | 1894 15 s on the party in 30 y. |
| Living Shadow | 16472 | ✅ | `ShadowTimer` 22 s, counted down every frame; Scorn (3837) 30 s at 100. The simulacrum is a real pet, spawned 0.87 s after the press: six actions (lock 2.2) 2.2 s apart from 6.9 s, Shadowbringer from 90 and Disesteem at 100; gone 22.1 s after its spawn. Each lists its damage from the Dark Knight's stats, Living Shadow's tooltip potencies: 340 (420 from 88), Shadowbringer 570 and Disesteem 620 with 25% falloff. |
| Oblation | 25754 | ✅ | 2682 10 s on the target. |
| Shadowbringer | 25757 | ➖ | Usable off the Darkside gauge timer. |
| Disesteem | 36932 | ✅ | Consumes Scorn (3837). |

## Role actions
Rampart, Reprisal, Arm's Length, Provoke: `Roles.cs`. Low Blow's stun, Interject, Shirk: not simulated.

## Unverified / not simulated
- **MP restores** are The Balance's numbers (the tooltips only say "Restores MP"): Syphon Strike / Stalwart Soul /
  each Blood Weapon stack / Abyssal Drain / Carve and Spit 600, Comeuppance / Torcleaver 200, Impalement 500.
  Scarlet Delirium (no number anywhere) and Bloodspiller / Quietus under the Lv68 Delirium (the EW value) are 200.
- **Dark Arts under the client's cost**: Edge/Flood refund whatever the client charged while Dark Arts held, so it
  is right whether or not the client's own cost already reads Dark Arts.
- **Barrier "used up"**: the sim spends a shield whole on the hit counted against it; a barrier that ends with
  time left on a living holder counts as absorbed.
- **ShadowTimer's 22 s** is the tooltip's duration; whether retail's timer also covers the simulacrum's ~6.8 s
  lead-in is UNVERIFIED. The Balance: "lasts 22 seconds" with a 6.8 s summoning animation; RSR's ChurinDRK burst
  window (`ShadowTime > 2.5 && <= 20`, GCD-adjusted) only makes sense for a timer that starts above 20 s.
- **DeliriumStep** is not reset when Delirium (3836) ends mid-route (the 30 s decay does it); Impalement leaves it.
- Living Dead's Walking Dead / Undead Rebirth; Arm's Length's Slow; Low Blow's stun.
