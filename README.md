# SoloStone engine: Wild league

A Hearthstone rules engine, kept from [SoloStone](https://github.com/KeyStarr/SoloStone) (a heavily modified
[SabberStone](https://github.com/HearthSim/Sabberstone)), plus the Wild league data and tools built on it. The goal is an
advisor for the Wild deck 野猪术 (Boarlock): mulligan and play suggestions, trained on self-play in this engine.

This fork split from upstream on 2026-12-09. It keeps the engine and nothing else of SoloStone: the game plugin, the
installer and the upstream test suites are gone. Upstream's AI is not used either; training and advising are designed here.

## Layout

| Path | What |
|---|---|
| `engine/` | The rules engine: the rules and the behaviour of about 11,000 cards |
| `facts/` | Card data: the engine's base card file and the Wild league files |
| `data/league/` | The opponent pool: archetypes and deck lists |
| `tools/league/`, `tools/gen_league_facts.py` | Card table, deck code and pool tools (Python) |
| `tests/league/` | Engine proofs for the league (C#, a few seconds) |
| `tests/league-tools/` | Tests of the Python tools |
| `docs/WILD_LEAGUE_TRACKER.md` | Rules, measured state and task list: the single progress record |

## Build and test

- .NET SDK 10.0.402 exactly (`global.json` pins it); Python 3.11.
- `dotnet build engine/SabberStoneCore/SabberStoneCore.csproj -c Release`
- `dotnet run -c Release --project tests/league/LeagueProof.csproj`
- `pip install -r tools/league/requirements.txt`, then `python -I -B -m unittest discover -s tests/league-tools -p "test_*.py"`
- Nothing needs to be installed on the host: the root `Dockerfile` builds an image with that SDK and Python.

## Licence

The engine is GNU AGPL v3 or later (`LICENSE`, `NOTICE`). Card names, text and numbers belong to Blizzard Entertainment and
are here only so the engine can play the cards (`NOTICE`, `facts/README.md`). Not affiliated with Blizzard.
