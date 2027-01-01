# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this
repository.

## What this is

AnoMech is a Dalamud plugin that simulates FFXIV ultimate-raid mechanics client-side, so players can
practice them solo or in multiplayer. It spawns fake `BattleChara`s (party doppels and bosses) in an
inn, drives their casts and movement, and renders the real VFX, cast bars, tethers and HUD. 

## Build / run

- Build: `dotnet build` from the repo root. The Dalamud SDK resolves from
  `%AppData%/XIVLauncher/addon/Hooks/dev/`.
- The plugin can't run standalone: it only runs inside the game, loaded by Dalamud.

## Tests

- The user verifies most changes in game; unit tests cover the logic that can run headless.
- NUnit suites: `tests/AnoMech.Tests` and `tests/AnoMech.Relay.Tests`. 
- Scenarios run headless against fakes (`ScenarioCatalogTests`: every strat, random seeds, no
  deaths). `IGameData` in tests (`DataminingGameData`) reads real sheets from
  xivapi/ffxiv-datamining CSVs downloaded into `obj/datamining/<commit>/`; bump `DataminingCommit`
  in `AnoMech.Tests.csproj` for a newer patch, and add a sheet to `DataminingSheet` when `IGameData`
  starts reading it.
- Layout: one test file per concept tested, placed in the directory that mirrors the production
  code it covers (`AnoMech.Relay/Server/` → `tests/AnoMech.Relay.Tests/Server/`). 
  Fakes of a production interface go in a `Fakes/` folder beside that interface's package
  (`AnoMech/Core/Native/Interfaces/` → `tests/AnoMech.Tests/Core/Native/Fakes/`);
- Every test fails if it left any client's player invisible or unable to act, whatever it looks at itself
  (`PlayerTrouble`). Another way the real client can lose them goes into the fakes and is noted there.

## Comments

Write a comment only for what the code cannot say itself — rationale, a non-obvious constraint, why
the obvious approach was avoided. Avoid comments that:
- restate a symbol's name in prose (`// P5 arena state` above `InitP5Arena`);
- restate literals or contract visible at a glance (`// TerritoryId 1363` beside
  `TerritoryId => 1363`);
- narrate what an edit changed (git records that);
- re-explain what an interface member's own doc already says;
- pile on examples for something trivial;
- cite where a value came from — log filenames, pull numbers, capture dates, sample sizes, tool
  invocations (`// Confirmed against 3 real pulls (Network_30208_*.log, pulls 2/3/5)`). State what
  the game does, not how it was measured. Provenance belongs in the session notes, not the source.
  The exception is a caveat that changes how the code should be trusted: mark a value that was never
  observed as UNVERIFIED, and keep a note that an approach was tried and found inert so nobody
  retries it.

When unsure, cut it — sparse and load-bearing beats thorough. Scenario AI strats (`*Ai.cs`) go
stricter: no comments, intent carried entirely by descriptive method names.

**Don't trust comment**. They are often straight up wrong, written based on false evidence, not true in every 
context or just out of date. Always take into consideration that comment might be false,
communicate that with user and try to verify first.

## Architecture

- **Projects.** `AnoMech/` (the plugin), `AnoMech.Relay/` (multiplayer relay library: wire format
  in `Network/`, server in `Server/`), `AnoMech.Relay.Host/` (standalone relay exe + Dockerfile).
- **Frame loop.** `Plugin.OnFrameworkUpdate` → `Natives.Tick` (first, so the zone guard runs even
  when `Game.Tick` is paused or throws) → `RunController.Tick` → `Game.Tick` (`Core/Game/Game.cs`)
  → `Multiplayer.Tick`. `Game.Tick` ticks the `InstanceSession` and checks for falls, then, unless
  paused, ticks `EventScheduler` → `SimWorld.Tick` (map, party + `PartyHud` refresh, children, then
  `EnemyList`) → `ScenarioSession`. All on the Framework thread. `EventTimeScale` scales all three
  of those ticks, so sim-side cast, status and movement timers speed up with it; only the client's
  own animation runs at real time.
- **`Core/SimObjects/`** — in-world entities (`SimWorld` root, `SimCharacter` / `SimEnemy` /
  `SimParty`, `SimCast`, `SimStatus`, `SimTether`, …). Read the rules in the header of
  `ISimObject.cs` before adding a type: spawn through the parent's API (`SimWorld.SpawnEnemy`,
  `SeatParty`, `Tether`, …), never `new` from outside; helpers live in `Core/`, not here.
- **`Core/Game/`, `Core/Map/`, `Core/EnemyActions/`, `Core/UserActions/`** — orchestration (`Game`,
  `EventScheduler`, `Movement`, party creation, AI), arena/map state, boss action definitions, and
  client-side resolution of the player's own actions.
- **`Core/Native/`** — everything that touches the game client. `Interfaces/` is the game boundary
  and the only part of Native that sim code (`Core/SimObjects`, `Core/Game`, `Core/Map`,
  `Scenarios`) may name. Sim code reaches the game through the static `Natives` locator (Plugin
  installs implementations, tests install fakes via `FakeGame.Install`) and per-object proxies
  (`IBattleCharaProxy`, `IEventObjectProxy`). Implementations hold no sim logic. Plugin glue
  (`Plugin.cs`, `RunController.cs`), Windows, Multiplayer and UserActions handlers may use
  `Implementations/` directly. Where Dalamud already
  has a service interface (`IFramework`, `IChatGui`, …), call `Plugin.<Service>` and stand it in via
  `tests/AnoMech.Tests/Support/DalamudServices.cs`; `IGameData` is the exception, because Lumina
  rows can't be built without game files.
- **Native interop** walks `FFXIVClientStructs` types directly. 

## Scenarios

- **Purpose.** A scenario exists to let players practice a mechanic. Match the game where it
  matters for learning it (timing, positions, hitboxes, what you have to read off the screen), and
  simplify or skip the rest. Don't chase 1:1 fidelity that doesn't change how the mechanic is
  played.
- **Keep it simple.** A scenario should read as a plain description of the fight. Logic that more
  than one scenario needs belongs in `Core/`, built once and reused, not copied between scenarios
  or hidden in a family's helper class.
- **Structure.** `IZone` (territory, origin, waymarks) ← `IPhase` (weather, BGM) ← `IScenario`.
  Each scenario points up at its phase, and `ScenarioCatalog` builds the menu tree from that. Register new
  scenarios in `ScenarioCatalog`. A family folder (`Scenarios/Top/`) holds `<Family>Zone.cs`,
  `<Family>Constants.cs` (IDs) and `<Family>Actions.cs` (`EnemyAction` definitions). Each scenario
  folder holds `*Scenario` (timeline, spawns, casts), `*Ai` (party strats) and `*Rolls` (every
  random choice, see Rolls below). Scenarios not yet migrated still have `*State`,
  `*StateOverrides` and `*SettingsWindow` instead.
- **Strats live only in `*Ai`.** `*Scenario` and `*Rolls` describe what the fight does, the same
  for every strat, and never branch on which strat is selected. The one allowed exception is a
  simplification that depends on the strat, e.g. skipping something the selected strat makes
  irrelevant.
- **Tankbusters.** Groups take the same tankbuster in different ways: who goes invulnerable, who
  provokes, whether the tanks stand together. Where that happens, each tankbuster gets its own
  drop-down for what the bot tanks do (`SettingsGrid.BotPlan`, drawn from
  `DrawMultiplayerSettings`; see `FruP1FatebreakerSettingsWindow`), instead of a strat for each way.
  The default is what most groups of the picked strat's region do, counted in real clears, and it
  can depend on the pick before it. Grey out what the other picks rule out, such as an
  invulnerability that isn't back up yet, and give the reason. A way that only one region uses shows
  with that region's strat alone. The picks are the host's, and the lobby lists them for the guests.
  The bots and the wipe analyzer both go by them, and every way must clear the fight.
- **Timeline.** Prefer `world.Events.Add` with an absolute time literal from scenario start, kept in
  ascending order, so the scenario reads as the fight's timeline. Avoid offset arithmetic and
  scheduling from inside handlers by default; exceptions are fine where they make the scenario
  simpler 
- **Boss attacks** are `EnemyAction`s. Take cast times and AoE shapes from the Action sheet rather
  than hardcoding them. Use literal coordinates for spawns and moves unless a position really
  changes from run to run.
- **`EnemyAction`s are static.** Each is a `static readonly` field in `<Family>Actions.cs`, built
  once as the class loads; a private builder called with literals, or `with` on another field, is
  fine there. A scenario picks which action to cast (a switch over fields is fine) but never builds
  or alters one at run time: no factory taking a roll or state value, no `new`/`with` in a handler.
  Per-run choices go through the cast (its target, where it's cast from), not into the action, and
  effects read only what `EnemyActionContext` carries. A purely visual cast needs no
  `EnemyAction`: `Cast(actionId)`.
- **Hidden server picks** (the four Deathstorm dooms) are a `Designation` the scenario sets on the
  characters from its roll, and the action filters by (`Targets.Designated`). Anything retail
  shows (status, head marker, tether) is that instead.
- **Sim events** reach the running scenario through its `IWorldEventListener` hooks
  (`OnActionResolved`, `OnStatusAdded`, `OnStatusLost`, `OnTetherEnded`). They are for what retail
  itself does when that happens: a debuff that detonates as it runs out or on its holder's death, a
  tether that snaps, an NPC that breaks when hit, a tower punished when left unsoaked. The timeline
  stays in `Events.Add`, and what an action does to its own targets stays in its `EnemyAction`
  effects. A reaction several scenarios share is a helper each one calls from its hook
  (`HelloWorldFailures`, `Lightsteeped`, `Towers.ResolveTower`). Scheduling the follow-up from a hook
  is fine, and beats storing a cast's result for a later timeline step. Add a new event type only
  when a scenario can't be written cleanly without it.
- **Debuff that goes off when it runs out:** drive it from `OnStatusLost` only when something can
  remove, cleanse or pass the debuff, or when its holder's death changes what happens. A plain
  countdown nothing interacts with stays a timeline step at its expiry time.
- **No end-of-scenario cleanup.** Don't end the timeline with a step that despawns the bosses,
  helpers, props or tethers (`DespawnAll`). `ScenarioSession.End` despawns the whole world when
  the run ends, and the run is judged done once `Events` runs dry, so a trailing cleanup step only
  stretches the run and wipes the arena before the player has looked at it. Despawn mid-fight only
  where retail does (a helper leaving after its warp, a puddle fading out).
- **Avoid scenario state.** Every field a scenario fills mid-run is something to reset, keep in
  sync and reason about. Read what the event already carries instead (a tether's `TetherId`, a
  status's `Stacks`, a resolve's `Origin` and `Hits`), and pass values through the closure of a
  scheduled follow-up. Keep a field only when the fight genuinely needs memory across steps that
  no event can carry.
- **Randomness** comes only from `world.Rng`, through the scenario's rolls, so a seed reproduces a
  run. Every strat in `AiStrats` must clear the fight with no deaths: `ScenarioCatalogTests` checks
  this for every catalog entry.

### Start points

A scenario that plays a whole phase can also start partway in (`IStartPoints`).

1. **Order.** "Whole phase" first, then the mechanic it opens with, at the same second, then the rest
   in the order of the fight.
2. **What gets one.** Each mechanic people practice on its own, never a point in the middle of one.
   Show the user the list with its times before building it.
3. **Names.** What the game calls it, numbered only if the mechanic comes back.
4. **Where it starts.** After the last hit of the mechanic before, and at least 5 seconds before the
   first new one, 8 if a tank has to place the boss.
5. **How it starts.** Everything is as the phase would have left it: who has the boss, debuffs, HP,
   limit break, music and where everyone stands.
6. **Where it ends.** A mechanic played alone ends after its last hit. Repeating it and carrying on
   from it are shared code.
7. **Hover text.** One sentence: what is played, and where it ends.
8. **Settings.** Only those of what is played show, in the menu and in the lobby (`ShowsRoll`).
9. **What it works with.** Every start works with every strat, in multiplayer and with the wipe
   analyzer, and is listed in `MECHANICS.md`.

### The "What happened" window

After a wipe, or a clear with a mistake in it, the wipe analyzer (`*Review`, `Core/Game/Review/`)
tells whoever slipped what went wrong and what to do instead. The rules for its tips, in every fight:

1. One tip per wrong decision, about the moment it went wrong, not the moment someone died.
2. Four short parts: what went wrong, how it killed you, what to do instead, how to work it out next
   time.
3. Say exactly where: a direction or something on the floor, and what decides that spot. Never "move
   one over" or "your usual spot". It's "cardinal" and "intercardinal", not "that kind of direction".
4. What tells the player to move is decided mechanic by mechanic: a cast bar, a debuff running out, a
   marker disappearing, anything else. There is no default.
5. No times off a stopwatch. Count from something visible; exact timing is a last resort.
6. Cover the whole movement the mistake was in, and nothing beyond it.
7. Don't guess. If a spot is simply assigned, say so. If it isn't clear what a player can see, ask
   the user. A different spot that works is never a mistake.
8. The fight's own names are orange and underlined, and hovering over one explains it (`ReviewName`).
   Words every player knows aren't: stack, spread, donut, AoE, tank buster, waymark. The tip makes
   sense without hovering.
9. Walk through the movement: where to start, what is too close or too far, what tells you to go,
   where you end up. Every leg has its own signal, the way back too.
10. The same death from different mistakes gets separate tips.
11. The fix first, then the mechanic. "What to do instead" opens with the one thing to change,
    starting from what they already did right. "How to work it out next time" goes through the
    mechanic in order, as far as that helps see why the fix works. Write it the way you'd say it to a
    friend, with no word limit. Several small moves, or shapes on the floor, get small pictures from
    their own pull with the wrong spot marked (`Picture`).

Before writing a fight's tips, show the user a page with all its movements to approve. Show them a
changed tip old next to new before it's committed. When a tip and the bots disagree, suspect the tip
first.

### Check against a recording

Go through this list when building a scenario and when auditing one, against a recording of the real
fight and over the scenario's whole length. Don't leave any of it for whoever tests it to find.

- **The boss's moves.** Where it appears, whom it walks after, how fast and how close it stops. When
  it turns with its target and when it stands still: most casts hold it until their animation is
  over, some turn with their target. Where it leaps or charges to, and which way it faces afterwards,
  since tanks place it by that. It never walks or turns where the real one doesn't. The same goes for
  its images and adds.
- **Attacks loaded ahead.** The client loads animations, effects and sounds ahead from the lists of
  attacks the server names (`Resident` sheet). An attack on none of them loads only as it's used, so
  it can show late the first time. The zone brings one list by itself. Where that isn't the one with
  the phase's attacks, the phase names its own (`IPhase.Attacks`): the recording has its row in
  DirectorUpdate 0x8000001E (beside the zone's) or 0x8000000E (in place of it).
  `AttacksLoadedAheadTests` fails when another list holds more of the attacks a scenario uses.
- **Where each hit comes from.** Many effects show where the caster stands, not on whoever is hit, so
  for some attacks the server first moves the helper onto the player. Compare the caster's position
  with the boss's and the target's for every attack a helper does. `CastFromHelper` leaves the helper
  on the boss unless told where: when the real one is on the player, pass the player's placement and
  add the attack to `HitsFromAPlayersSpotTests`, which knows only the attacks listed in it.
- **What a status does to its holder.** Some lift them off the ground, hold them, slow them or
  change how they look. The status's param often says how much: without it, someone who should hang
  in the air stays on the floor. Compare it for everyone the status lands on, on every client.
- **What a player can do at each moment.** When they are held in place and let go again, and how far
  a run or a jump begun just before still carries them.
- **What the game's own windows show.** The enemy list with its letters and who has enmity, the party
  list, cast bars, debuff timers and the limit break gauge.
- **Time to get ready.** From every start, whoever has the most to do first, often the main tank
  placing the boss, has the time a player needs for it.
- **Start points.** They follow the rules above, the mechanic the phase opens with included.
- **Bots beside a person.** They stand where players of the strat's region do, set off with a
  person's delay, keep far enough apart to show who has what, and make room when the player stands a
  little off or moves late.
- **Tankbusters.** See above: every way groups take them, with the region's own as the default.
- **The ending.** It ends where it was fought, in that phase's arena, weather and music, never on the
  way into the next one.

What holds for every fight gets a test over the whole catalog (`HangingInTheAirTests`,
`EnemyLetterTests`, `StartPointsTests`, `WholePhaseEndTests`, `AttacksLoadedAheadTests`).

### Real damage and mit plans

With the "Mit plan" option on, hits take real HP, and the bots heal and mitigate by a mit sheet. Every
fight has it, and a new one isn't finished without it.

- **The three modes.** Off, the default: the fight plays exactly as it would without any of this.
  Flexible, the recommended one: real damage decides, and any mitigation that keeps everyone alive is
  right. Strict, still experimental: what the sheet requires also has to be up, or the whole party dies.
- **What a fight brings.** Its zone has `Numbers` (`<Family>Damage.cs`: everyone's max HP, what healing
  a potency is worth, what each shield holds, and each hit's raw damage) and `MitPlans` (`<Family>Plans.cs`). Each scenario has
  `KnownHits` (`<Family>Hits.cs`: when each hit lands and is decided, on its whole run's clock). Where a
  tank hit moves from run to run, or a strat or setting hands it to the other tank or has it taken without
  an invulnerability, `RolledTankHits` says so, with what they press in its place (`Instead`), and `Hear`
  tells a guest's copy. A scenario whose clock doesn't start at 0 from a later start point sets
  `ClockAhead`. Everything else is shared (`Core/Game/Health/`).
- **Boss auto-attacks count too.** Check the fight's against real clears. One the scenario lacks goes in
  with `RealSwings`, which plays it only where hits take real HP. An invulnerability also counts as what
  it turns into: Living Dead becomes Walking Dead, then Undead Rebirth.
- **Raw damage comes from real clears** of the same difficulty: the amount before mitigation, for tanks
  and for everyone else, and per person where a hit is shared. Never lower a number to keep bots alive:
  when one dies in a run without a mistake, find out what the real party does there. Check the number against
  people who had nothing up at all: theirs is the raw damage itself.
- **Every hit rolls high.** Real hits vary by 5% either way; here each one is 3.5% to 5% above its raw number
  (`PartyHealth.Roll`), so nobody lives through missing mitigation on a lucky roll. The raw number stays the real middle.
- **Armour is measured in every fight.** The raw number for everyone but tanks is the middle of what they take.
  Put in `Numbers.Magic` and `Numbers.Physical` how much more or less than that Dragoon and Reaper, the other
  melee with the physical ranged, and casters with healers take, by comparing people hit by the same thing at the
  same moment. Cloth takes less from magic and more from physical hits. Take the same shares out again before
  settling a raw number: one that mostly hit healers comes out too low. Max HP is measured for each job.
- **Shields are measured in every fight.** Whoever makes a fight measures, in real clears of that duty, what
  each ability that shields gives there, as a share of the max HP of tanks, healers, melee and physical ranged,
  and casters, and puts it in `Numbers.Shields`. Never copy another fight's: duties sync differently, so
  the same shield is worth another share, and some duties weaken shields. The number is the plain shield, without
  a crit or anything that boosts it; `Shields` adds those. One too rare to measure is worked out from the tooltip
  and goes under the table's UNVERIFIED comment. `FightShieldTests` fails for a shield the fight has no number for.
- **The party's HP is compared in every fight.** Play the bots with `HealthLab` and set their hits next to the same
  ones in real clears: what gets past mitigation, what shields take, the HP left, how often a healer puts up
  the party shield, and how long after a hit they heal. Real groups skip parts of a sheet and the bots never do, so
  the bots may be left with up to about 12 points more. Beyond that they shield, heal or mitigate more than people do:
  fix that, never the raw damage. A new fight gets its real numbers in `PartyHpTests`.
- **Debuffs that drain HP are damage too** (bleeds, burns, a Nisi). Look for their ticks in real clears and give
  each a row in `Numbers.Bleeds`; a fight that leaves one out keeps people healthier than they would be.
  One that real clears show never taking the last HP is `LeavesOne`.
- **Sheets.** One public sheet players of that region use, as written and linked, or several to pick
  from, the most used one first. A region without its own goes by the most common one, with its own
  clears deciding what is required. A line belongs to a button, not a seat: it goes to whoever has it.
- **Required or recommended.** Required: it is on the sheet, and at least 70% of that region's clears
  that have the button have it up on that hit. Everything else is recommended, always for what isn't on
  the sheet and for what only heals, at once or over time (`OnlyHeals`): how people heal is up to them.
  When sheets disagree, ask for less.
- **What counts.** The effect is up when the hit is decided, whoever pressed it. A shield another hit
  used up counts until it would have run out. A tank's own cooldown counts only on that tank, and one with an
  invulnerability up needs no other. Nothing is asked for in the first seconds after a start
  point, of a button nobody in the party has or can have back, or of one whose owner the mechanic keeps too far
  from the others for as long as it could be pressed.
- **When to press.** `MitSchedule` gives each button its time, for bots and for the player's own list. Two things
  it has to keep: Shake It Off goes before the Warrior's own cooldowns, which it takes off, and a shield goes up
  after the hit before it has landed.
- **Bots** press at the times real players do, with a person's spread, and see only what their own
  screen shows. They never cover for a person. They press all that is on the sheet in every run, to show people
  what to do; what isn't on it (`Extra`) in as many runs as real groups do, or when a hit looks like too much. For hits
  later than the sheet goes they use whatever is ready.
- **Healer bots take their time.** After a hit each one needs a moment that differs every time, drawn from how
  long real healers take (`Mood`), unless the next hit is close. Nobody, healer or not, answers a hit before they can
  have seen it (`NobodyHealsAHitBeforeTheyCanHaveSeenIt`). They still top everyone up. A party shield goes up
  only for a hit that would leave people low, and how low differs by healer and hit. When someone would die, they use
  the first heal that is enough and still lands in time.
  A shield for one person is kept for a tank hit that no full HP holds, and goes up once the tanks' own
  buttons are up, on whoever still falls short. A quick series that hits everyone each time is healed
  through from its first hit on.
  Spare heals skip a tank whose invulnerability has the next hit leave them at 1 HP anyway.
- **Soaks in turns.** Where everyone takes one hit of a quick series, like Stomp-a-Mole, mark its `KnownHits` with
  `InTurns` (`KnownHitsLab` doesn't): nobody is healed for a second one, and the healers don't stop at each.
- **Casting and walking.** On a long walk with nothing to dodge, `stopsToCast` in `SeatWalk` lets them finish a spell
  first, or stop on the way for one, as long as they still make it by `inPlaceBy`.
- **Cut short.** A press or spell that something stops is tried again a moment later, until its hit has passed
  (`ASpellCutShortIsTriedAgain`).
- **Start points** begin with every recast and gauge the plan needs (`PlannedStart`).
- **Healing** is the tooltip's potency through `Healing` and `Kits`. A new job or a changed tooltip gets
  its row in `HealingKitTests`.
- **Measuring.** `KnownHitsLab` writes a scenario's hits for `<Family>Hits.cs`: run it again after a change to
  its timeline. `HealthLab` lists every hit, press and heal of a run, to compare with real clears.
- **Before handing over.** `MitPlanTests` and `MitPlanSessionTests` pass for every scenario of the fight,
  with every job and healer pair; bots live through at least 95% of runs in both modes; HP after each
  hit is close to what real clears show; and the fight's own tests pass with the option off.
- **Words.** Hits are called what the sheets call them. Every new text goes to the user first.

### Rolls

- `<Scn>Rolls : RollsDefinition<<Scn>Rolls>` declares each random choice as a `public static
  readonly` roll; the `extension(Rolls<<Scn>Rolls> rolls)` block under it gives every roll a
  property (`rolls.Kick`) plus pure values derived from them. Nothing else lives there: no timings,
  geometry or mid-run state. The scenario implements `IScenario<<Scn>Rolls>`; Core keeps the pins
  and draws the rolls before `Run`.
- Roll the most specific type: a record with static instances carrying what the scenario needs
  (`DiamondDustKick.Axe.Action`), `IRollValue` for its label; shared ones are `Direction`,
  `RoleGroup`, `PlaystationMarker`. Enums are fine; bool/int only for a real flag or count.
- `Roll<T>` choices are fight-wide (host-set). Anything about which player gets what is an
  `Assignment`: each player can pick their own card. Keep assignments few: cards that never share
  a holder go in one assignment, cards that can overlap in separate ones. A per-player wish that
  rolls nothing (Beyond Defence Force/Avoid) is a `PlayerSetting`.
- Dependencies are declared, never computed at draw time: `Except`/`Among` on an assignment or on
  a single card, or roll the relation itself (`GuerriqueLanding`) and derive the absolute value.
- Cards are dealt in declaration order, each to an equally likely allowed player. A card nobody
  can take throws: write assignments with no dead ends; the catalog test catches the rest.
- Strat logic (lineups, priorities) stays in `*Ai`, never in rolls.
- Pre-roll mid-run randomness that doesn't depend on positions; positional picks stay in the
  scenario on `world.Rng`.
- Check a roll's odds against replays or FFLogs before trusting the old code or its comments.
- Tests pin through `RollPins` (`Pin(roll, value)`, `Pin(assignment, role, card[, index])`). The
  settings panel is generated from `.Ui(...)`; no hand-written settings windows.

## Multiplayer

Being rewritten. Existing code doesn't follow it yet.

- **Keep multiplayer out of Core and Scenarios where possible.** The sim runs once, on the host,
  as it does solo, and multiplayer logic belongs in `Multiplayer/`. Avoid host/peer branches,
  multiplayer-only flags, overloads or mirrored state in Core and Scenarios; add them only when
  there's no other way. Core objects that exist because of multiplayer (e.g. the remote player's
  puppet, `SimNetworkPuppet` / `RemoteMotion`) are fine. Keep them minimal.
- **Broadcast through Natives.** Multiplayer installs its own `Natives` implementations (and
  proxies) that call the real one and forward the call to peers. Peers run no sim; they apply what
  they receive. Spawn ids are deterministic, so most calls replay verbatim; calls aimed at the local
  player (self-only ActorControl, local statuses, knockback, gauge, LB) and per-client views (party
  HUD, enemy list) are routed or rebuilt for each client's own seat.
- **Zone-in and start are separate.** Everyone zones in first; the host starts once all are in.
- **Movement.** Each client sends its own pose every tick; other seats are steered from those
  poses via `RemoteMotion`, like bots and NPCs. Forced moves go to the owning client, which runs
  them itself and reports the result through its poses.
- **Cleanup.** Multiplayer tracks what it spawned on each peer and clears it on run end,
  disconnect or host leave.
