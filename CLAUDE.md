# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

@AGENTS.md

## Environment

- .NET SDK **10.0.402** exactly — `global.json` pins it, `dotnet --version` must report it. Windows is the target platform for the plugin and installer; engine tests and league tools run anywhere.
- Python 3.11 for the wild-league tools: `pip install -r tools/league/requirements.txt` (single dependency: `hearthstone`).
- Nothing needs to be installed on the host: the root `Dockerfile` builds `solostone-dev`, an image with that SDK, Python and mono. Build it from a mirror (`docker build --build-arg REGISTRY=mcr.dockerproxy.net -t solostone-dev .`) and run commands in it with the repo mounted read-only; the run line is in the tracker's 常用命令 table.

## Commands

From the repo root. The full-suite run and the release scan are in AGENTS.md; these are the finer-grained ones:

- Engine build (Release, warnings as errors): `dotnet build engine/SabberStoneCore/SabberStoneCore.csproj -c Release`
- List suites / run one suite: `python3 tests/run.py --list`, `python3 tests/run.py --suite <name>` (repeatable; e.g. `classic-cards`, `native-match-logic`, `goldens`)
- One engine proof: `dotnet run -c Release --project tests/engine-proof/EngineProof.csproj -- --<proof-name>-only`
- League tool unit tests: `python -I -B -m unittest discover -s tests/league-tools -p "test_*.py"`
- Regenerate league card facts (output must match the committed files byte-for-byte): `python tools/gen_league_facts.py`
- Refresh card table / rebuild the opponent pool (network): `python tools/league/fetch_cards.py`, `python tools/league/fetch_pool.py`
- net10 builds that complain about a missing runtime: run `dotnet <path>.dll` instead of the apphost.

## Architecture

SoloStone is an unofficial offline single-player Hearthstone mod: it copies the player's own legally obtained client, cuts the copy off the internet, and `plugin/` drives the client's own screens while matches are simulated by `engine/` (a heavily modified SabberStone). `installer/` builds the launcher and setup. The shipped card set is frozen: the Standard "Violet Hold meta" in `facts/violet-hold-2026-09.json`.

Seams that only make sense across many files:

- **Cards are data + behavior.** Stats and keywords come from `facts/<meta>*.json` (shipped files are frozen — never re-record or edit to make a test pass). Behavior lives in `engine/SabberStoneCore/src/CardSets/Client/Sets/<SET>/<Card>.cs` as `internal static void Configure(Card card)`, registered by dbfId in `EffectModules.Apply` (`CardSets/Client/EffectModules.cs`). Wild-only cards go through `WildModules`, never `[StandardCard]`; the by-card-ID `RegisterId` path for league cards is planned for tracker task T2 (M1 item 4). League cards (`facts/league/wild.json`) are in the registry with no behaviour yet; registering a behaviour makes the card a discover candidate in Wild league games.
- **Per-match card corrections, never global overrides.** Balance changes apply per game via `Loader/MatchDefinitions.Resolve(game, card)` at four call sites (`Entity.FromCard`, `Actions/Generic.cs` twice, `Auras/Aura.cs`); it chains the Classic catalog and the league corrections, so a new per-match correction goes into that chain, not into the call sites. Overriding shipped values globally breaks golden replays, the installer's per-language text hash checks, and card proofs. `engine/SabberStoneCore/src/Loader/LeagueFacts.cs` follows it: the 413 new cards are in the registry and in no pool, and its 41 corrections apply only to games with `GameConfig.WildLeague = true`.
- **Random and discover pools have two entry points**, and both read the match's `OfflinePoolManifest`: legacy `DiscoverType`/random tasks through `MatchRandomPool` (`Model/MatchRandomPools.cs`), scripted recipes through `OfflineCardPools.Candidates`. A new generator goes through one of them; never through `Cards.All`/`Cards.AllWild`. Keep new types out of the auto-discovered namespaces (`SnapshotSchema.Namespaces`: `Model`, `Config`, `Enums`, `Tasks`, …) or append them to its `Extensions` list: a type that sorts into the table renumbers the ones after it and recorded games stop matching. The installed manifest is the Standard pool only. A Wild league match (`GameConfig.WildLeague`, which implies `PoolFormat = Wild`) plays `OfflinePoolManifest.League`, whose members come from one rule in `Loader/LeaguePools.cs`: a card joins when it is collectible, implemented, not a hero card or quest, and has no other printing in the manifest. Registering a behaviour is what puts a league card into that pool.
- **League data is quarantined on purpose.** `facts/league/` and `data/league/` live in subdirectories so code that enumerates `facts/<meta>*.json` (multilanguage loading, plugin resources, installer packaging) does not pick them up.
- **Simulation loop** (how a game is driven in code): fill `GameConfig` (heroes, both deck lists, `FormatType`, `RandomSeed`), `new Game(config)`, `StartGame()`, mulligan via `ChooseTask.Mulligan`, `game.MainBegin()`; then per step answer `game.GetPendingDecisions()` with `game.TryAnswer(...)` if any, else pick from `controller.Options()` and `game.Process(task)`. AI opponents: `BotDriver.Decide(...)` with `GoldenPilot`, any deck through `AutoDeckPlan.Derive(deck)` — deterministic beam search plus lethal solving, not MCTS. `game.CloneForSimulation()` plus per-game seeds gives parallel self-play.
- **New collectible cards** need `ExcludeFromLegacyRandomPools = true`, or proofs that enumerate every card fail; after adding cards, re-run the enumerating proofs listed in WILD_LEAGUE_TRACKER.md §7.
- **Fork additions over upstream SabberStone:** `Model/HistoryFacts` records what happened (the evidence behind the client drop-prediction admission rule — the reason a played-card protocol change also needs a live mouse-drag check) and `Model/Snapshots` saves state for search.

## Where the answers are

- `docs/TESTING.md` — what each suite covers and which to run for which change; `docs/TESTING-GUIDE.md` — how the testing works; `docs/BUILDING.md` — building the plugin, launcher and installer; `docs/adr/` — architecture decision records; `docs/GIT.md` — branch and commit style.
- `docs/WILD_LEAGUE_TRACKER.md` — the fork's wild-league/boarlock advisor work: rules the owner set, measured state, full command table, task list M0–M5. It is the single progress record; update its §2 before finishing a session.
