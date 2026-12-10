# Working in the SoloStone engine repository

For people and coding agents alike. Be direct and brief.

## What this is

A Hearthstone rules engine (modified SabberStone, AGPL) with the Wild league data and tools built on it. The goal is an
advisor for the Wild deck 野猪术 (Boarlock): mulligan and play suggestions, trained on self-play in this engine.

The current round (owner, 2026-12-09) is simulation: Boarlock against the other main Wild decks, games that finish
quickly and correctly, and the engine checked against the owner's real match logs. `sim/league` is a small simulator that
plays deck lists against each other under a greedy or a random policy, and `tools/league/replay_from_log.py` turns the
owner's local `Power.log` files into anonymous replay records for checking the engine step by step (the engine-side
replayer is still being built).

This fork split from upstream SoloStone on 2026-12-09 and keeps its engine only. The game plugin, the installer and the
upstream test suites are gone. Upstream's AI is not used: training and advising are designed here. The rules the owner
set, the measured state and the task list are in [docs/WILD_LEAGUE_TRACKER.md](docs/WILD_LEAGUE_TRACKER.md); read it before
you touch the league work, and update its section 2 before you finish.

## Build and test

- .NET SDK **10.0.402** exactly (`global.json` pins it). Python 3.11 with `pip install -r tools/league/requirements.txt`.
- Engine: `dotnet build engine/SabberStoneCore/SabberStoneCore.csproj -c Release` (warnings are errors).
- League proofs: `dotnet run -c Release --project tests/league/LeagueProof.csproj` runs all of them in a few seconds;
    add `-- --<name>-only` for one.
- League tools: `python -I -B -m unittest discover -s tests/league-tools -p "test_*.py"`.
- Simulator: `dotnet run -c Release --project sim/league/LeagueSim.csproj` plays 20 Boarlock mirror games; the options are
    listed at the top of `sim/league/Program.cs`, the interface is in the tracker's section 6.
- No SDK on the host: build and run in the container. The root `Dockerfile` builds `solostone-dev`; the run lines are in
  the tracker's 常用命令 table.
- Run what covers your change before you commit: a league proof for an engine change, the league tools' tests for a tool
  change. Do not change a proof's expected value to make it pass; find out why it changed.

## Cards

- A card is identified by its card ID only (`SW_075`, `LOOT_017`). Names are for display.
- Card numbers and identity come from the HearthstoneJSON card table in `facts/league/source/` (refresh it with
  `tools/league/fetch_cards.py`). `python tools/gen_league_facts.py` regenerates `facts/league/wild.json` and
  `facts/league/wild-patch.json` from it; the output must match the committed files byte for byte.
- `facts/violet-hold-2026-09.json` is the engine's base card file. It is never edited by hand.
- A card's stats come from `facts/`; its behaviour is written in `engine/SabberStoneCore/src/CardSets/Client/Sets/`.
  How to write one is in the tracker's section 5. A behaviour that belongs to the Wild league registers in
  `Sets/League/LeagueCards.cs`.
- When a card asks a question many cards ask (which minions effects can see, which is left-most), use the engine's shared
  helper (`BoardZone.Interactable` and its `Any`/`Count`/`First`/`LastInteractable` forms), not a loop of its own. If no
  helper exists and the same check is written out in several cards, add one helper and move them onto it.

## Commits

- Work on `main` directly. This fork takes nothing from upstream but the engine, so there is nothing to merge.
- Message style `<type>: <change>; <change>`. Never rewrite pushed history, never `--no-verify`.

## Hard rules

- **No Blizzard files.** Commit no client file, library, art, sound, decompiled code or anything extracted from a client.
  The card data in `facts/` is covered by [NOTICE](NOTICE).
- **No money, of any kind.** Nothing here takes payment or earns income.
- **No servers.** Nothing in this project hosts a server, an online mode or matchmaking.
- Do not commit credentials, keys, tokens, account data, or personal paths and machine names.
- `private/`, `references/` and `evidence/` are never committed.
- **No real match logs.** A `Power.log` holds player names and accounts. It is read only on the owner's machine; neither
  it nor the replay records made from it go into a commit. A script that reads one silences hslog's own logging (it
  prints the raw line) and never prints a packet object (player references carry names). A script that scans logs masks
  the bare names after `Entity=`, and `Player=`, `entityName=` and `GameAccountId=`. Sub-agents do not read logs.

## Where things are

`engine/` rules engine · `sim/league/` league simulator · `facts/` card data · `data/league/` opponent pool ·
`tools/league/` Python tools · `tests/league/` engine proofs · `tests/league-tools/` tool tests ·
`docs/WILD_LEAGUE_TRACKER.md` the progress record.
