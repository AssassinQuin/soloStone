# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

@AGENTS.md

## Environment

- .NET SDK **10.0.402** exactly — `global.json` pins it, `dotnet --version` must report it. Python 3.11 for the league
  tools: `pip install -r tools/league/requirements.txt` (single dependency: `hearthstone`).
- Nothing needs to be installed on the host: the root `Dockerfile` builds `solostone-dev`, an image with that SDK and
  Python. When the official registry is slow, build it from a mirror
  (`docker build --build-arg REGISTRY=mcr.dockerproxy.net -t solostone-dev .`; the mirror that works changes, test
  before use) and run commands in it with the repository mounted read-only. The run lines are in the tracker's 常用命令 table.

## Commands

From the repository root:

- Engine build (Release, warnings as errors): `dotnet build engine/SabberStoneCore/SabberStoneCore.csproj -c Release`
- League proofs, all or one: `dotnet run -c Release --project tests/league/LeagueProof.csproj -- [--<name>-only]`
- League tool unit tests: `python -I -B -m unittest discover -s tests/league-tools -p "test_*.py"`
- Regenerate the league card files (output must match the committed files byte for byte): `python tools/gen_league_facts.py`
- Refresh the card table / rebuild the opponent pool (network): `python tools/league/fetch_cards.py`, `python tools/league/fetch_pool.py`
- net10 builds that complain about a missing runtime: run `dotnet <path>.dll` instead of the apphost.

## Architecture

`engine/` is a heavily modified SabberStone. Seams that only make sense across many files:

- **Cards are data + behaviour.** Stats and keywords come from `facts/*.json` (the base file `facts/violet-hold-2026-09.json`
  is never edited by hand). Behaviour lives in `engine/SabberStoneCore/src/CardSets/Client/Sets/<SET>/<Card>.cs` as
  `internal static void Configure(Card card)`, registered by dbfId in `EffectModules.Apply`
  (`CardSets/Client/EffectModules.cs`). Wild-only cards go through `WildModules`, never `[StandardCard]`. League cards
  (`facts/league/wild.json`) are in the registry; they get a behaviour in `Sets/League/LeagueCards.cs`, registered after the
  league corrections exist (`Loader/CardContainer.cs`), which also makes the card a discover candidate in Wild league games.
- **Per-match card corrections, never global overrides.** Balance changes apply per game via
  `Loader/MatchDefinitions.Resolve(game, card)` at four call sites (`Entity.FromCard`, `Actions/Generic.cs` twice,
  `Auras/Aura.cs`); it chains the Classic catalog and the league corrections, so a new per-match correction goes into that
  chain, not into the call sites. A corrected card shares the shipped card's `Power` instance, so a league behaviour for it
  assigns a new `Power` and never mutates the shared one. `engine/SabberStoneCore/src/Loader/LeagueFacts.cs`: the 415 new
  cards are in the registry and in no legacy pool, and its 41 corrections apply only to games with `GameConfig.WildLeague = true`.
- **Random and discover pools have two entry points**, and both read the match's `OfflinePoolManifest`: legacy
  `DiscoverType`/random tasks through `MatchRandomPool` (`Model/MatchRandomPools.cs`), scripted recipes through
  `OfflineCardPools.Candidates`. A new generator goes through one of them; never through `Cards.All`/`Cards.AllWild`. A Wild
  league match (`GameConfig.WildLeague`, which implies `PoolFormat = Wild`) plays `OfflinePoolManifest.League`, whose members
  come from one rule in `Loader/LeaguePools.cs`: a card joins when it is collectible, implemented, not a hero card or quest,
  and has no other printing in the manifest.
- **Snapshot schema.** `Model/Snapshots/SnapshotSchema.cs` numbers types by full name for the namespaces `Model`, `Config`,
  `Enums`, `Tasks`, `Tasks.SimpleTasks`, `Enchants`, `Auras`, `Triggers`, `Conditions`, `Kettle`, `Model.*`. A new type (or a
  new field on a type) there renumbers what follows it. Nothing in this repository keeps a snapshot across engine versions,
  so the order only has to be the same within one run.
- **League data is quarantined on purpose.** `facts/league/` and `data/league/` live in subdirectories and are loaded only by
  `Loader/LeagueFacts.cs` and the league tools.
- **Simulation loop** (how a game is driven in code): fill `GameConfig` (heroes, both deck lists, `FormatType`, `RandomSeed`,
  `WildLeague`), `new Game(config)`, `StartGame()`, mulligan via `ChooseTask.Mulligan`, `game.MainBegin()`; then per step
  answer `game.GetPendingDecisions()` with `game.TryAnswer(...)` if any, else pick from `controller.Options()` and
  `game.Process(task)`. `game.CloneForSimulation()` plus per-game seeds gives parallel self-play. The engine has no AI of
  its own: whoever drives a game picks the move.
- **Fork additions over upstream SabberStone:** `Model/HistoryFacts` records what happened in a game, and `Model/Snapshots`
  saves state for search.

## Where the answers are

- `docs/WILD_LEAGUE_TRACKER.md` — the Wild league / Boarlock advisor work: rules the owner set, measured state, full command
  table, task list. It is the single progress record; update its §2 before finishing a session.
- `facts/README.md`, `facts/league/README.md` — the card data files and where they come from.
