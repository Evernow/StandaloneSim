# Ninja (NIN)

_✅ works · ⚠️ partial · ❌ not simulated · ➖ nothing to simulate (pure damage/heal/mitigation, or a native game button-swap)._

Covered at 70 / 80 / 90 / 100 by `NinjaRotationTests`; Bunshin's shadow by `PetTests`.

The client turns Ten / Chi / Jin and Ninjutsu into their forms itself (`ActionManager.GetAdjustedActionId`, ffxiv_dx11 0x8F9750) from Mudra's (496) and Ten Chi Jin's (1186) params and Kassatsu (497), and allows the mudra forms while Mudra or Kassatsu is up. `NinjaStateHandler` keeps the signs and sends those params as retail does: two bits a sign in press order (Ten 1, Chi 2, Jin 3), the first sign's 6 s kept by the later ones. The test fakes decode them the same way.

A press that hits nobody gives nothing but Doton. An immune enemy still gives Higi and Raiju Ready; Ninki, Kazematoi, Shadow Walker, Shukuchi's reset and the debuffs need one that isn't immune. What a press spends is spent either way.

## Actions
| Action | ID | Status | Note |
|--------|----|:------:|------|
| Spinning Edge | 2240 | ✅ | Ninki +5 |
| Shade Shift | 2241 | ✅ | Shade Shift (488), 20 s; a 20%-of-max-HP shield (Mitigation table) |
| Gust Slash | 2242 | ✅ | combo Ninki +5 |
| Hide | 2245 | ✅ | toggles Hidden (614, param 50), ended by any action but Sprint; restores both mudra charges (30); ends Doton (45) |
| Throwing Dagger | 2247 | ✅ | Ninki +5 |
| Mug | 2248 | ✅ | Vulnerability Up (638), 20 s, on the target; → Dokumori at 66 |
| Trick Attack | 2258 | ✅ | consumes Shadow Walker; Trick Attack (3254), 15 s, on the target |
| Aeolian Edge | 2255 | ✅ | combo Ninki +5 / +10 from 78 / +15 from 84 (Shukiho); with a Kazematoi, in or out of combo, +100 potency and Kazematoi −1 |
| Ten | 2259 | ✅ | mudra; tracked, grants Mudra (496), its param the signs so far; the client shows its mudra form |
| Ninjutsu | 2260 | ✅ | the client decodes Mudra's param into the jutsu |
| Chi | 2261 | ✅ | mudra; tracked |
| Death Blossom | 2254 | ✅ | Ninki +5 |
| Assassinate | 2246 | ➖ | |
| Shukuchi | 2262 | ➖ | |
| Jin | 2263 | ✅ | mudra; tracked |
| Kassatsu | 2264 | ✅ | grant; the first sign is already its mudra form (no charge), any ninjutsu consumes it; the client makes Katon/Hyoton Goka/Hyosho from 76 |
| Hakke Mujinsatsu | 16488 | ✅ | combo Ninki +5 |
| Armor Crush | 3563 | ✅ | combo Ninki by Shukiho as Aeolian Edge; Kazematoi +2 |
| Dream Within a Dream | 3566 | ➖ | three hits on the target, each its own number |
| Hellfrog Medium | 7401 | ✅ | Ninki −50 (native cost); → Deathfrog Medium under Higi with 50 Ninki (handler swap) |
| Dokumori | 36957 | ✅ | Ninki +40, once; Dokumori (3849), 20 s, on every enemy in the cone; from 96 grants Higi |
| Bhavacakra | 7402 | ✅ | Ninki −50 (native cost); → Zesho Meppo under Higi with 50 Ninki (handler swap) |
| Ten Chi Jin | 7403 | ✅ | TCJ + Tenri Jindo Ready set; TCJ's param the jutsu spent, from which the client steps Ten/Chi/Jin through its three jutsu; a spent mudra is its plain mudra again and signs nothing |
| Meisui | 16489 | ✅ | Ninki +50; Meisui (2689) from 88; dispels Shadow Walker |
| Bunshin | 16493 | ✅ | Ninki −50; Bunshin ×5 + PK Ready; calls the shadow (a pet, row 19, `PartyPets`), which answers each weaponskill but Phantom Kamaitachi with its own action (17413-17420, 25878, 25879), each spending a stack; +5 Ninki as each hit lands. A weaponskill that hits nobody, or only an immune enemy, spends its stack with no shadow and no Ninki |
| Phantom Kamaitachi | 25774 | ✅ | Ninki +5, and +5 as the shadow's 25775 lands; the damage is the shadow's; consumes PK Ready |
| Forked Raiju | 25777 | ✅ | Ninki +5; consumes Raiju Ready |
| Fleeting Raiju | 25778 | ✅ | Ninki +5; consumes Raiju Ready |
| Kunai's Bane | 36958 | ✅ | consumes Shadow Walker; Kunai's Bane (3906), 15 s, on every enemy hit |
| Deathfrog Medium | 36959 | ✅ | Ninki −50; consumes Higi (3850). |
| Zesho Meppo | 36960 | ✅ | Ninki −50; consumes Higi |
| Tenri Jindo | 36961 | ✅ | consumes Tenri Jindo Ready |
| Fuma Shuriken | 2265 | ➖ | requires mudra to cast |
| Katon | 2266 | ✅ | resets Shukuchi (Enhanced Shukuchi, 64); → Goka Mekkyaku under Kassatsu from 76 |
| Raiton | 2267 | ✅ | resets Shukuchi; from 90 a Raiju Ready stack, up to 3; Forked/Fleeting Raiju spend one, any other melee weaponskill (not Throwing Dagger or Phantom Kamaitachi) ends them all |
| Hyoton | 2268 | ⚠️ | resets Shukuchi; its Bind isn't applied (bosses are immune) |
| Huton | 2269 | ✅ | grants Shadow Walker |
| Doton | 2270 | ✅ | Doton (501), 18 s, on the ninja; the patch hits as it appears, 1.3 s after the press, then with every 3 s beat while the status is up. From 86 Phantom Kamaitachi, Katon, Goka Mekkyaku and a combo Hakke Mujinsatsu set off Hollow Nozuchi (25776) on it |
| Suiton | 2271 | ✅ | grants Shadow Walker |
| Goka Mekkyaku | 16491 | ➖ | Kassatsu-only, from 76 (below, Kassatsu's Katon stays Katon) |
| Hyosho Ranryu | 16492 | ➖ | Kassatsu-only, from 76 |

## Traits
| Trait | Status | Note |
|-------|:------:|------|
| Enhanced Raiton (90) | ✅ | one Raiju Ready stack per Raiton, up to 3 |
| Enhanced Kassatsu (76) | ✅ | Goka Mekkyaku / Hyosho Ranryu |
| Shukiho (62 / 78 / 84) | ✅ | combo finisher Ninki 5 / 10 / 15 |
| Enhanced Meisui (88) | ✅ | Meisui (2689) |
| Enhanced Shukuchi (64) | ✅ | Katon / Raiton / Hyoton reset Shukuchi |
| Enhanced Hide (30 / 45) | ✅ | mudra charges / Doton |

## Role actions
Bloodbath, Feint, Arm's Length, True North: see Roles. Second Wind, Leg Sweep: ➖.

## A broken mudra
- Mudra's param 255 is what the client's decode turns into Rabbit Medium. Any action but a mudra or Ninjutsu while the signs are open shows it, on a fresh 5 s.
- A fourth sign shows it too, and the clock runs on.
- A repeated sign closes the sequence: later signs and other actions change nothing until Ninjutsu is used or the time runs out.

## Not simulated
- **Ten Chi Jin doesn't grey out a spent mudra.** The client's own decode turns only the remaining mudra, so a spent one is plain Ten / Chi / Jin and pressing it signs nothing. The sim can't refuse it (its usability hook only grants), so whatever the client answers for plain Ten under Ten Chi Jin stands. UNVERIFIED: retail's exact icon and refusal code for a spent mudra.
- **Bunshin's shadow** spawns without the copies of its owner's buffs retail's carries, and its ActionEffects list no Ninki gauge entry (0x3E), as the player's own don't. Retail's ActorControl 0xEF after Phantom Kamaitachi and the shadow's 3 s counter packet aren't sent.
- **Hyoton's Bind** isn't applied (ultimate bosses are immune).

## Unverified (decided on the best evidence)
- The client refreshing its button forms on a param-only Mudra or Ten Chi Jin update (the sim sends the same status lists retail does).
- Bunshin's shadow: the extra DisplayFlags bits retail's spawns carry by owner (0x40, 0x800, 0x100000) are left out; what ActorControl 0x69 on its exit does; whether retail sends the owner 260 for it.
- Ten Chi Jin's Katon / Raiton / Hyoton resetting Shukuchi; Goka / Hyosho not.
