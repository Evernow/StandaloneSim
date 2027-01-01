# UserActions coverage — overview

How completely the `UserActions` module resolves each job's **client-observable, non-damage**
behaviour (job gauges, status grants/procs, combo advancement, button swaps, recast cuts, MP, cast
interrupts) at the ultimate sync levels 70/80/90/100. Mitigation is modelled only as far as it decides
whether a hit kills (`Mitigation.cs`).

With the mit plan off, damage and healing numbers are an estimate that moves nobody's HP. With it on, hits,
heals, barriers and what they set off are real (`Core/Game/Health/`), and what a table below calls not modelled
about HP, barriers used up and heals on their own holds only with it off. `ActionResult.cs`: each press, auto-attack
and bot press lists retail's ActionEffect entries per target (Damage with crit / direct-hit flags and the
positional or combo bonus %, Heal, 0x0E gains, the caster's 0x0F gains and MP gain, the combo marker last;
area actions list every enemy hit with the tooltip's falloff), then EffectResults on retail's schedule carry
the HP the sim already holds. The numbers come from the generated tooltip table (`Jobs/Data/Potencies.g.cs`,
`tools/potency_table.py` from the 7.58 tooltips) and retail's formula (`DamageModel.cs`): the player's
`PlayerState` stats clamped to the synced level (a multiplayer peer's own, reported with its DoTs and HoTs),
representative stats for bots and a player whose stats the client doesn't give. The fAP slopes are fit to the Lv100 MNK band; other levels' constants and the
job modifiers are unverified. DoTs and HoTs tick every 3 s as one combined 0x605 / 0x604 per target with its
status list (`PeriodicTicks.cs`). A gain the ActionEffect lists has no separate gain flytext.

Pets' actions (`Core/SimObjects/Pets`, the local player's and the bots') go through the same result:
`PartyPets` opens one per pet action with the pet as source and its owner's job, stats and buffs (a pet
has none of its own), lands what the owner's order put off until the pet acted (fairy orders, Radiant
Aegis: `PetActionEffect` / `FairyOrderEffect`), and the pet's ActionEffect lists the damage, heals and
0x0E gains, with EffectResults after it. The pet's rows are the owner's tooltip labels resolved to the
pet-side action ids (`PET_LABELS` in the generator: Akh Morn, the egis' attacks, Whispering Dawn's regen,
Fey Blessing, Consolation, Volley Fire, Rook Overload, Pile Bunker, the simulacrum's attacks); the owner's
own action then carries none of them (`PetOrders`). Pet actions no owner tooltip gives (Wyrmwave, Scarlet
Flame, Luxwave, Revelation, Exodus, Embrace and Seraphic Veil below 85, Arm Punch, Roller Dash, Crowned
Collider) are remembered pet-action tooltips in `Potencies.Overrides`, unverified. The robots' potency
scales with the battery spent (the tooltips' at 50, double at 100; anyone but the local player at 100).

Three layers resolve a player's own actions:
- **Data tables** (`Jobs/Data/<Job>.cs`, one `JobTable` per job, merged by `JobActions.cs`) —
  per-action gauge writes, status grants (shown as from the player), level gates (`AtLevel` /
  `Below`), linear-combo gates, proc chances, status clears, recast cuts, gauge spends
  (`CostGauges`, keyed on the sheet cost type), passive/decay gauges (`TimedGauges`) and MP rules.
  `Jobs/Data/Roles.cs` holds the role actions.
- **Per-job state handlers** (`Jobs/<Job>StateHandler.cs`) — what a table row can't hold: packed
  gauge bytes and timers, dance steps, routes, channels, statuses that end on movement, party-wide
  rolls. Every job but WAR and RDM has one.
- **Shared handlers** — `ManaHandler` (MP spend on cast end, the 3 s regen tick with the Piety bonus,
  Lucid Dreaming), `CastTimeHandler` (Swiftcast / Triplecast / Dualcast / Acceleration), `ActionEffectHandler`
  (retail per-action animation lock, the combo marker), `PlayerCombo` (which press continues a combo, Meikyo
  included). `/statusoff` and right-click on the player's own status end the sim status, as the server would.

One doc per job in this folder lists every action with a ✅/⚠️/❌/➖ mark and a short list of what
doesn't work. Marks: ✅ works · ⚠️ partial · ❌ not simulated · ➖ nothing to simulate.

## Per-job state

| Job | Remaining gaps |
|-----|----------------|
| PLD | Shield Bash / Low Blow stuns (bosses are immune); Passage of Arms' Arms Up on the party |
| WAR | Holmgang's bind; Primeval Impulse only from Damnation running out, not from hits taken |
| DRK | Living Dead's Walking Dead / Undead Rebirth |
| GNB | Superbolide's HP drop to 50% |
| WHM | Asylum's ground area; Liturgy of the Bell stacks spent by hits taken; Holy's stun |
| SCH | Sacred Soil's ground area; Embrace / Seraphic Veil heal numbers |
| AST | ground-placed actions are centred on the Astrologian; card durations from the job guide |
| SGE | Addersting never generated (needs barrier absorption), so Toxikon is unusable |
| MNK | Earth's Resolve (needs a "player was hit" hook); crits use a fixed 25% base crit rate |
| DRG | none at 70+ (Blood of the Dragon below 70 not modelled) |
| NIN | Ten Chi Jin doesn't grey out a spent mudra; Hyoton's bind; Kunai's Bane / Dokumori hit the main target only |
| SAM | Third Eye / Tengentsu: Kenki and Foresight when hit, and their 10% lasts the full 4 s |
| RPR | Crest of Time Returned works with real HP only |
| VPR | gauge state after the Fourth Generation at 96+ unverified |
| BRD | Leg / Foot Graze; Troubadour's 15% from 98 counted as 10% |
| MCH | Bioblaster's cone width unverified; Tactician's 15% from 98 counted as 10%; combo id after the Heated forms unverified (RSR and Wrath MCH disagree) |
| DNC | Shield Samba's 15% from 98 counted as 10%; party members never roll Esprit (bots press no GCDs) |
| BLM | hearts clearing when the element ends unverified |
| SMN | Aethercharge (below 58) |
| RDM | the dashes don't move the player; Manafication doesn't cancel the combo |
| PCT | landscape party radius (30 y) unverified |

## Proc chances

Every chance is the one in the job's 7.58 tooltip (Hawk's Eye 20/35%, Repertoire 80%, Silken and
feather procs 50%, Firestarter 40%, Verfire / Verstone 50% and 20% from the finishers, Freecure and
Enhanced Benefic 15%, Deep Meditation 80%, Brotherhood 20%). Rolls come from `ActionContext.Rng`, an
unseeded `Random`, so proc tests assert with failure odds of about 1 in 3,000 or better. Two values
are not in any tooltip: MNK's crit rate (25% plus crit buffs), because the Critical Hit stat can't be
read at the sync level, and the party Brotherhood cadence (one roll per member every 2.5 s), because
the bots press no GCDs.

## Recurring open gaps

- **On-hit effects** need real HP (`AutoHeals`): MNK Earth's Resolve, RPR Crest of Time Returned, WHM Liturgy
  stacks, SGE Haima. Gauge gained by being hit (SAM Kenki, SGE Addersting) is not modelled.
- **Pet numbers not modelled** with the plan off — Seraphic Veil's and Consolation's barriers, Everlasting Flight's
  regen (no status lands), Fey Union's heal (its status and HoT stay on the owner's Aetherpact).
- **MP for non-MP cost types** — `ManaHandler` charges sheet cost type 3. Spells whose sheet cost
  type is another MP form (BLM Flare / Despair / Paradox, RDM finishers, SMN aspected spells, PCT
  hues, SGE Eukrasian spells) are charged by their own job's table or handler.
- **Cast-time enablers** — Swiftcast, Triplecast, Dualcast (PvE 1249) and Acceleration are granted
  and consumed by `CastTimeHandler`; one is consumed per spell in priority order Acceleration →
  Dualcast → Swiftcast. The client ignores a granted Dualcast for cast time, so `CastTimeHandler`
  answers `GetAdjustedCastTime` with 0 for the next spell itself. Trait-instant spells (Foul from 80,
  Despair at 100) are never treated as hard casts.
- **NIN mudras resolve natively** — the sim sends retail's Mudra (496) and Ten Chi Jin (1186) params;
  the client's own `GetAdjustedActionId` turns them into the Ninjutsu and mudra buttons, so a plugin's
  hook sees the native answer whatever the load order. Whether the client redraws the buttons when only
  the param changes is unverified in game.
- **Handler gauge encodings unverified in-game** — the state handlers write documented ClientStructs
  fields, but some packed values the client's `GetAdjustedActionId` reads can't be confirmed without
  running the client (SMN Solar gauge order, AST card sets, MNK blitz window, VPR `SerpentComboState`
  layout, PCT creature cycle, DNC step array).
