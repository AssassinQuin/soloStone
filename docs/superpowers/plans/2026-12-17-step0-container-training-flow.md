# Step 0: training flow on this Mac (container, CPU torch) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Step 0 of the V2-revision path: the existing flow (采样 → `fit`/ONNX 导出 → dump → `parity` → `evaluate`) runs end to end on this Mac inside the `solostone-dev` container, with a CPU-torch venv under `private/`; environment only, no code changes.

**Architecture:** One container lane (the script locks; one call at a time), everything in **mount mode** (no `--fast`) because `private/` must land on the host tree. Five container legs share one run directory `private/train-run-step0/`. The venv is bound to the container image's `python3` (3.12.3, `/usr/bin/python3`, aarch64). The commit at the end is docs-only: tracker 2.1 + the 常用命令 row.

**Tech Stack:** docker `solostone-dev` (dotnet/sdk:10.0.402 + python3), `tools/league/container.sh`, Python 3.12 venv with torch-CPU / onnx / onnxruntime, .NET 10 simulator (`sim/league`), `tools/train_league.py`.

**Spec:** [docs/superpowers/specs/2026-12-17-value-network-v2-revision-design.md](../../superpowers/specs/2026-12-17-value-network-v2-revision-design.md) — path table step 0 («每一步都有输出，`parity` 过»; «环境，不改代码»), 已定 #6 (this machine does flow/small-scale only), 留给 builder 定 («虚拟环境怎么建的命令» → decided here).

## Global Constraints

- Every command runs via `bash tools/league/container.sh '<命令>'` (mount mode). **Never `--fast` in this plan**: `private/` is git-ignored and does not travel with `--fast`.
- One container call at a time (the script enforces it; a call is capped at 25 min, `exit 124` means it hit the cap).
- Start any call that may exceed ~10 min (Tasks 1, 3, 4) as a background command and read its output when it finishes; never inside ctx_execute (30 s cap).
- The venv lives at `private/train-venv` (host path; `/src/private/train-venv` in the container). Torch comes from the CPU wheel index only; `torch.cuda.is_available()` must be False.
- Python tools run with the venv interpreter and `-I -B` (repo convention; `-I` keeps the venv's site-packages).
- Nothing under `private/` is ever committed; the only commit of this plan is docs (`docs/WILD_LEAGUE_TRACKER.md`).
- No file outside the tracker changes: at commit time `git status --short` must name only `docs/WILD_LEAGUE_TRACKER.md`.
- Facts already verified on this Mac (2026-12-17): Docker 29.9.2 arm64, image `solostone-dev:latest` present, lock free, container Python 3.12.3 aarch64, pypi.org + download.pytorch.org reachable (HTTP 200).

## Review Focus

- **The 25-minute container cap**: the torch download or the first tree-mode build runs past `timeout 1500` and the call dies (`container:` timeout message, exit 124). Expected behavior: report it, split or re-run that one call; never assume partial state survived.
- **`--fast` used for a private/-touching step**: the volume tree does not carry `private/`, so files "disappear". Expected behavior: every step here runs in mount mode; each task's check reads the files back on the **host** path.
- **Two container calls overlap**: the second waits ("waiting for another container call") and gives up after 25 min. Expected behavior: strict sequence — one call finished before the next starts.
- **Venv ABI breaks after an image rebuild**: the venv symlinks the image's `/usr/bin/python3`; a rebuilt image with a different Python fails imports loudly. Expected behavior: recreate the venv (Task 1) rather than debug.
- **Slow mirror/network on the torch wheel**: expected behavior: retry the CPU index; use `pypi.tuna.tsinghua.edu.cn` only for onnx/onnxruntime/requirements; never plain PyPI torch on Linux (pulls ~800 MB of CUDA deps).

---

### Task 1: CPU-torch venv under `private/train-venv`

**Files:**
- Create (not committed): `private/train-venv/`

**Interfaces:**
- Produces: `private/train-venv/bin/python` — the interpreter Tasks 3, 5, 6 run the trainer with (Tasks 2 and 4 are simulator calls and need no venv); inside the container the same path via `/src`.

- [ ] **Step 1: Create the venv and install (one container call, background)**

```bash
bash tools/league/container.sh 'python3 -m venv private/train-venv \
  && private/train-venv/bin/python -m pip install --upgrade pip \
  && private/train-venv/bin/pip install torch --index-url https://download.pytorch.org/whl/cpu \
  && private/train-venv/bin/pip install onnx onnxruntime -r tools/league/requirements.txt'
```

Run as a background command. If the call dies on the 25-min cap, split: venv + pip upgrade first, torch second, the rest third.

- [ ] **Step 2: Verify the imports and CPU-only torch**

```bash
bash tools/league/container.sh 'private/train-venv/bin/python -c "import torch, onnx, onnxruntime, hearthstone, hslog; print(torch.__version__, onnx.__version__, onnxruntime.__version__, torch.cuda.is_available())"'
```

Expected: version line ending in `False`. An ImportError here means the venv is stale (image rebuilt) — recreate from Step 1.

- [ ] **Step 3: Trainer's tests under the venv (the AGENTS.md gate for this environment)**

```bash
bash tools/league/container.sh 'private/train-venv/bin/python -I -B -m unittest discover -s tests/league-tools -p "test_*.py" 2>&1 | tail -n 3'
```

Expected: `OK` (test_train.py runs for real, not skipped-for-missing-torch). Background if slow; `${PIPESTATUS[0]}` says the real exit code.

### Task 2: 采样 — line-boarlock mirror writes sample files

**Files:**
- Create (not committed): `private/train-run-step0/samples/games-1-seat1.ls1`, `games-1-seat2.ls1`

**Interfaces:**
- Consumes: nothing new (current code).
- Produces: a `*.ls1` pair in `private/train-run-step0/samples/` that Task 3's `fit --samples` and Task 6's `evaluate --samples` read.

- [ ] **Step 1: Run the teacher mirror with sampling (background; first mount-mode build of engine+sim takes minutes — do not interrupt)**

```bash
bash tools/league/container.sh 'dotnet run -c Release --project sim/league/LeagueSim.csproj -- --games 100 --seed 1 --policy line-boarlock --samples-dir private/train-run-step0/samples'
```

Defaults are already the Boarlock mirror (`db69f7397791` vs itself); both seats record (default `--sample-seats both`); answers come from the line policy itself, no `--labeler`. Never add `--fast` here.

- [ ] **Step 2: Check the run and the files on the host**

Expected console tail: `finished 100 of 100`, exit 0. Then on the host: `ls -la private/train-run-step0/samples/` shows two non-empty `.ls1` files named `games-1-seat1.ls1` and `games-1-seat2.ls1`. Record the summary line (finished count, ms per game) for the tracker.

### Task 3: `fit` — train and export ONNX

**Files:**
- Create (not committed): `private/train-run-step0/boarlock.pt`, `boarlock.onnx`, `boarlock.json`

**Interfaces:**
- Consumes: Task 2's samples dir.
- Produces: `boarlock.pt` (Tasks 6, 7), `boarlock.onnx` (Task 4), `boarlock.json` (fit summary, quoted in the tracker).

- [ ] **Step 1: Fit (background)**

```bash
bash tools/league/container.sh 'private/train-venv/bin/python -I -B tools/train_league.py fit --samples private/train-run-step0/samples --out private/train-run-step0/boarlock.onnx --device cpu'
```

Defaults kept: 12 epochs, holdout every 10th game, batch 256, dim 64. ~100 games → 90 train / 10 hold.

- [ ] **Step 2: Check the RESULT line and the three files**

Expected: one `RESULT {...}` line (best epoch, held-out agreement, Brier) and `boarlock.pt`/`boarlock.onnx`/`boarlock.json` on the host. If the call hits the 25-min cap, re-run with `--epochs 6` and say so in the tracker. Copy the RESULT line's numbers for the tracker.

### Task 4: 网络在模拟器里打 + parity dump

**Files:**
- Create (not committed): `private/train-run-step0/parity-dump.json`

**Interfaces:**
- Consumes: Task 3's `boarlock.onnx`.
- Produces: the dump file Task 6 reads (`--dump`).

- [ ] **Step 1: Neural seat 1 vs greedy seat 2, dump 200 decisions**

```bash
bash tools/league/container.sh 'dotnet run -c Release --project sim/league/LeagueSim.csproj -- --model private/train-run-step0/boarlock.onnx --dump-model private/train-run-step0/parity-dump.json --games 20 --seed 1'
```

- [ ] **Step 2: Check the dump line**

Expected: `dumped N decisions of M (F fell back to greedy) to ...` with N ≥ 1 (a few fallbacks are normal — unseen cards / illegal picks). File exists on the host.

### Task 5: `parity` — the step-0 completion gate

**Interfaces:**
- Consumes: Task 3's `boarlock.pt`, Task 4's dump file.

- [ ] **Step 1: Compare C# ONNX Runtime vs torch vs Python onnxruntime**

```bash
bash tools/league/container.sh 'private/train-venv/bin/python -I -B tools/train_league.py parity --model private/train-run-step0/boarlock.pt --dump private/train-run-step0/parity-dump.json'
```

Expected: exit 0 with max action-score diff ≲1e-5 (first generation measured 8×10⁻⁶ / 5×10⁻⁷ / 5×10⁻⁶; value 5×10⁻⁷; Python-side 8×10⁻⁶). **This is the path's completion criterion («parity 过»).** Copy the printed diffs for the tracker.

### Task 6: `evaluate` — agreement vs the teacher

**Interfaces:**
- Consumes: Task 3's `boarlock.pt`, Task 2's samples.

- [ ] **Step 1: Evaluate on the sampled games**

```bash
bash tools/league/container.sh 'private/train-venv/bin/python -I -B tools/train_league.py evaluate --model private/train-run-step0/boarlock.pt --samples private/train-run-step0/samples --device cpu'
```

Expected: a `RESULT {...}` block (agreement overall and per phase, Brier, line stats, decisions that fit the network). Numbers are recorded, not judged — step 0 is small scale; the acceptance lines are Task 8 of the path, not this.

### Task 7: Tracker + docs-only commit

**Files:**
- Modify: `docs/WILD_LEAGUE_TRACKER.md` (2.1 header paragraph; 常用命令 table)

- [ ] **Step 1: Update tracker 2.1**

Prepend a dated sentence to the «最后一次：…» paragraph: step 0 done on this Mac (2026-12-17) — venv `private/train-venv` (container Python 3.12.3 aarch64, torch-CPU `<version>`, onnx `<version>`, onnxruntime `<version>`), line-boarlock mirror 100 games finished 100/100, `fit` RESULT (agreement/Brier/best epoch), dump line (decisions, fallbacks), parity max diffs, `evaluate` RESULT highlights; 25-min cap and tree-mode-only notes if they bit.

- [ ] **Step 2: Add the 常用命令 row**

One row: 训练的虚拟环境（CPU）— creation and use commands as run in Tasks 1/3/4/5/6 (`private/train-venv`, bound to the image's `/usr/bin/python3` — recreate after an image rebuild; mount mode only).

- [ ] **Step 3: Commit docs only**

Check `git status --short` names only `docs/WILD_LEAGUE_TRACKER.md`, then:

```bash
git add docs/WILD_LEAGUE_TRACKER.md
git commit -m "docs: step 0 on this Mac — the training flow runs in the container on CPU (private/train-venv torch-CPU, line-boarlock mirror 100 games, fit+export, parity <diff>, evaluate); tracker 2.1 and the 常用命令 table take the commands and the run's numbers; no code changed"
```

Push only if the owner asks.
