# SoloStone engine: Wild league

A Hearthstone rules engine, kept from [SoloStone](https://github.com/KeyStarr/SoloStone) (a heavily modified
[SabberStone](https://github.com/HearthSim/Sabberstone)), plus the Wild league data and tools built on it. The goal is an
advisor for the Wild deck 野猪术 (Boarlock): mulligan and play suggestions, trained on self-play in this engine.

This fork split from upstream on 2026-12-09. It keeps the engine and nothing else of SoloStone: the game plugin, the
installer and the upstream test suites are gone. Upstream's AI is not used either; training and advising are designed here.

The current round (set on 2026-12-09) is simulation: Boarlock against the other main Wild decks, games that finish
quickly and correctly, and the engine checked against the owner's real match logs. The Boarlock deck plays whole today.
The other deck lists have not been counted again since these cards were added; the last count is in the tracker's
section 3.

## Layout

| Path | What |
|---|---|
| `engine/` | The rules engine: the rules and the behaviour of about 11,000 cards |
| `sim/league/` | The league simulator: plays two deck lists against each other under a greedy or a random policy |
| `facts/` | Card data: the engine's base card file and the Wild league files |
| `data/league/` | The opponent pool: archetypes and deck lists |
| `tools/league/`, `tools/gen_league_facts.py` | Card table, deck code and pool tools, and the tool that turns a `Power.log` into anonymous replay records (Python) |
| `tests/league/` | Engine proofs for the league (C#, a few seconds; one of them plays Boarlock mirror games through the simulator) |
| `tests/league-tools/` | Tests of the Python tools |
| `docs/WILD_LEAGUE_TRACKER.md` | Rules, measured state and task list: the single progress record |

## Build and test

- .NET SDK 10.0.402 exactly (`global.json` pins it); Python 3.11.
- `dotnet build engine/SabberStoneCore/SabberStoneCore.csproj -c Release`
- `dotnet run -c Release --project tests/league/LeagueProof.csproj`
- `pip install -r tools/league/requirements.txt`, then `python -I -B -m unittest discover -s tests/league-tools -p "test_*.py"`
- Nothing needs to be installed on the host: the root `Dockerfile` builds an image with that SDK and Python.

## Run the simulator

`dotnet run -c Release --project sim/league/LeagueSim.csproj` plays 20 Boarlock mirror games with the greedy policy and
prints the results. Options go after `--`, for example `-- --games 30 --policy greedy --opponent-policy random --check`;
`--check` verifies the game's invariants after every action. The full list is at the top of `sim/league/Program.cs`.

## Replay records from a match log

`python -I -B tools/league/replay_from_log.py --out <dir> <Power.log>` writes one anonymous JSON record per game, for
replaying it in the engine and comparing the state after each step. The record format `solostone-replay/1` is documented
at the top of that file. A real `Power.log` holds player names: it is read only on the owner's machine, and neither the
log nor the records are committed. The engine-side replayer is still being built.

## Licence

The engine is GNU AGPL v3 or later (`LICENSE`, `NOTICE`). Card names, text and numbers belong to Blizzard Entertainment and
are here only so the engine can play the cards (`NOTICE`, `facts/README.md`). Not affiliated with Blizzard.
