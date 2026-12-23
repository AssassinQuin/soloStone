# SoloStone engine: Wild league

A Hearthstone rules engine, kept from [SoloStone](https://github.com/KeyStarr/SoloStone) (a heavily modified
[SabberStone](https://github.com/HearthSim/Sabberstone)), plus the Wild league data and tools built on it.

**The goal (owner, 2026-12-17) is a general Wild deck model, completed by adversarial training.** The adversarial
training is search self-play: the network plays itself and the pool through a Monte-Carlo tree search that samples
opponent worlds, learns the policy head from the search's root visits and the value head from real outcomes, and every
round must beat the last on paired games. The search is the training engine, not an intermediate to throw away — at
delivery it stays on as an optional amplifier (the recorded shape is *model + search*). 野猪术 (Boarlock) is the first
deck: its scripted line (`line-boarlock`) stays as the training teacher and the correctness yardstick, and round 0
trains on the Boarlock mirror before the 37-archetype Wild pool opens up. The PPO plan (V-trace, snapshot pools,
exploiters) is postponed until the loop stalls — the decisions are recorded in the tracker's section 9.

## Milestones

Progress at a glance. Every number behind a row lives in the tracker, `docs/WILD_LEAGUE_TRACKER.md` (state table in
2.1, history in 2.3); a row moves only when its evidence landed in the tracker.

| # | Milestone | What it covers | Status |
|---|---|---|---|
| M1 | The engine plays the Wild pool | Boarlock and the pool lists finish quickly and correctly; every league proof green; no pool card without behaviour | ✅ 2026-12-17 |
| M2 | First-generation pipeline | observation → samples → trainer → ONNX → neural policy; real-match replay step-exact; owner-agreement number in `evaluate` | ✅ 2026-12-17 |
| M3 | Opponent belief in the encoding (V2 steps 0–2) | container training flow; candidate-deck rows + `deck` tensor + Bayesian posterior + activation count; sample format 2; trainer follows | ✅ 2026-12-17 |
| M4 | Value network V2 passes acceptance (steps 2b, 3–9) | search tree with per-decision timing; world-sampling design approved and built; round-0 mirror samples with forward-simulated labels; networks trained side by side; the six acceptance lines | 🔄 steps 0–6 done 2026-12-18; step 7 done 2026-12-19 — seven-head network (M tier), seed-based holdout, ID-keyed checkpoints, on-disk sample cache, three networks fitted side by side on the full round-0 set (v1 0.1752 < v2 0.1805 < value-only 0.1884 ⇒ policy/keep heads help the value head; route head detached for round 1 per the acceptance rule), full evaluation table with the five acceptance lines; step 9 done 2026-12-19 (simulator reads head sets from ONNX metadata, real model plays 3 games with zero fallbacks, dump parity 1e-6); advisor entry (advise-record) end to end; **round-1 self-play chain completed 2026-12-19** — 7 pairings × 4,200 games sampled with search 64 sims (both seats recorded, 42 sample files), fit from the round-0 checkpoint with the route head detached (held-out brier 0.1805 → 0.1655, early stop at epoch 6), aligned export (re-aligned 2026-12-20 to the current 11,570-card engine vocabulary), same-split evaluate brier 0.2345 → 0.0654, paired A/B over round 0 **52.2%** (105:96, first player alternated) and **30.3%** vs the Boarlock teacher (the yardstick stays ahead) |
| M5 | Self-play loop running (steps 10–12) | loop design approved and built; one paired win-rate table per round; interruptible and resumable | ✅ 2026-12-24: round-5 ran the first full post-P0 chain end to end — mirror + multi-archetype matrix A/B (73.6% vs round-4, 56.7% vs teacher), the pin-snapshot line and the HSMonk per-archetype main anchor in place, sampling resumed mid-round across the CPU→GPU switchover, and both red segments (owner-evaluate belief crash, gauge proof GPU pseudo-red) were fixed in-loop |
| M6 | General model over the pool | mirror → cross-play over the playable archetypes (34 of 37 defined; 3 blocked on unimplemented cards — the unimplemented-face census and generation lanes are in tracker G, 2026-12-21); enough is when the owner reads the tables and says so; delivery = model + search | ⬜ |

## Layout

| Path | What |
|---|---|
| `engine/` | The rules engine: the rules and the behaviour of about 11,000 cards |
| `sim/league/` | The league simulator: plays deck lists against each other under a greedy, a random, the Boarlock line, a neural policy or the search policy; encodes observations and writes sample files |
| `facts/` | Card data: the engine's base card file and the Wild league files |
| `data/league/` | The opponent pool: 37 archetypes with real deck lists |
| `tools/league/`, `tools/gen_league_facts.py` | Card table, deck code and pool tools; the trainer (`tools/league/train`); the tool that turns a `Power.log` into anonymous replay records (Python) |
| `tests/league/` | Engine proofs for the league (C#, a few seconds) |
| `tests/league-tools/` | Tests of the Python tools |
| `docs/WILD_LEAGUE_TRACKER.md` | Rules, measured state and task list: the single progress record |
| `docs/superpowers/specs/` | The approved designs; the training line is `2026-12-17-value-network-v2-revision-design.md`, the evaluator (encoding, network, inference interface) is `2026-12-17-value-network-evaluator-design.md` |

## Build and test

- .NET SDK 10.0.402 exactly (`global.json` pins it); Python 3.11.
- `dotnet build engine/SabberStoneCore/SabberStoneCore.csproj -c Release`
- `dotnet run -c Release --project tests/league/LeagueProof.csproj`
- `pip install -r tools/league/requirements.txt`, then `python -I -B -m unittest discover -s tests/league-tools -p "test_*.py"`
- The trainer (`python -I -B tools/train_league.py fit|evaluate|parity|winloss …`) needs torch, onnx and onnxruntime;
  they live in a virtual environment, not the system Python.
- Nothing needs to be installed on the host: the root `Dockerfile` builds an image with that SDK and Python
  (`bash tools/league/container.sh '<command>'` runs one command in it).

## Run the simulator

`dotnet run -c Release --project sim/league/LeagueSim.csproj` plays 20 Boarlock mirror games with the greedy policy and
prints the results. Options go after `--`, for example `-- --games 30 --policy greedy --opponent-policy random --check`;
`--check` verifies the game's invariants after every action. The full list is at the top of `sim/league/Program.cs`.

## Replay records from a match log

`python -I -B tools/league/replay_from_log.py --out <dir> <Power.log>` writes one anonymous JSON record per game, for
replaying it in the engine and comparing the state after each step. The record format `solostone-replay/1` is documented
at the top of that file. A real `Power.log` holds player names: it is read only on the owner's machine, and neither the
log nor the records are committed. The engine-side replayer replays a record step-exact (zero retries on the checked
records) and converts records into sample files tagged `owner-replay`; `evaluate` reports the owner-agreement rate.

## Licence

The engine is GNU AGPL v3 or later (`LICENSE`, `NOTICE`). Card names, text and numbers belong to Blizzard Entertainment and
are here only so the engine can play the cards (`NOTICE`, `facts/README.md`). Not affiliated with Blizzard.
