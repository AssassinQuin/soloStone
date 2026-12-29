# Working in the SoloStone engine repository

For people and coding agents alike. Be direct and brief.

## What this is

A Hearthstone rules engine (modified SabberStone, AGPL) with the Wild league data and tools built on it. The goal
(owner, 2026-12-17) is a **general Wild deck model, completed by adversarial training**: search self-play trains it
(the network plays itself and the pool through a Monte-Carlo tree search over sampled opponent worlds; the policy head
learns root visits, the value head learns real outcomes), and the tree search stays on at delivery as an optional
amplifier — the recorded shape is model + search. 野猪术 (Boarlock) is the first deck: its line policy stays as teacher
and yardstick, and round 0 trains on the Boarlock mirror before the pool opens.

Card Standard/Wild membership derives from the set via a rotation config (`facts/league/sets.json`, read through `Card.PoolMode`); the retired pool flags and the cleanup ledger are tracker 2.3 history. Every Wild league behaviour is a single-card file carrying `[LeagueCard]`, auto-registered by `LeagueCardAttribute.Apply`, and mechanical card-file changes go through the Roslyn tool `tools/league/cardgen/LegacyConvert` (`--base-rows`, `--prune-consts`, `--rename-single`, `--dry-run`; the Python text-surgery attempt and the whole-class-move variant are PITFALLS entries). Container workflow notes: `--fast` outputs never return to the host tree — tree-mutating conversions run through the resident; the container lock wait prints progress every 30 s.

The optimization/slimming/invariants round's done steps and its open GPU/adaptive-search tasks are as written in `docs/superpowers/plans/2026-12-19-optimization-*.md` and tracker 2.1.

The current round (owner, 2026-12-17) is value-network V2 on the way to that loop: done steps, the step-10 self-play design that waits on the owner, and the measured numbers live in tracker 2.1 and the design specs `docs/superpowers/specs/2026-12-17-value-network-*.md`. Samples are format `solostone-samples/4` (`.ls4`), written by a simulator run without `--fast`; the advisor entry (`--advise-record`) works end to end. Alongside the training line runs the replay restoration campaign (owner, 2026-12-19, **first priority**): 100% real-match replay reproduction in batches on `main` — without it the engine's correctness and the trained models mean nothing; round 10 (2026-12-20) left 317 diff places over 47 records and the next batch works the F-class residuals defined from it. `sim/league` is a small simulator that plays deck lists against each other under a greedy, a random, the Boarlock line (`line-boarlock`, a scripted teacher), a neural policy or the search policy, and `tools/league/replay_from_log.py` turns the owner's local `Power.log` files into anonymous replay records (the replayer replays them step-exact and converts them to sample files).

This fork split from upstream SoloStone on 2026-12-09 and keeps its engine only. The game plugin, the installer and the
upstream test suites are gone. Upstream's AI is not used: training and advising are designed here. The rules the owner
set, the measured state and the task list are in [docs/WILD_LEAGUE_TRACKER.md](docs/WILD_LEAGUE_TRACKER.md); read its sections 2.1 (the state table, with the way a group of cards is built) and 2.2 (the engine's hook points) before
you touch the league work, and update the table in 2.1 — and README's milestone table, if a milestone moved — before
you finish; 2.3 is history and is read only where a question points into it.

## Build and test

- .NET SDK **10.0.402** exactly (`global.json` pins it). Python 3.11 with `pip install -r tools/league/requirements.txt`.
- Engine: `dotnet build engine/SabberStoneCore/SabberStoneCore.csproj -c Release` (warnings are errors).
- League proofs: `dotnet run -c Release --project tests/league/LeagueProof.csproj` runs all of them in a few seconds and
    reports every failure; add `-- --<name>-only` for one (several names are allowed). A proof that crashes prints its stack.
- League tools: `python -I -B -m unittest discover -s tests/league-tools -p "test_*.py"`.
- The numbers a commit records (proofs, definitions, tool tests, the gauge's three): `python -I -B tools/league/numbers.py --gauge` prints them; none is copied by hand, and the output of its two container steps (proofs, gauge) lands in `private/logs/gauge/numbers-<stamp>/` (the unified log root, 2026-12-20). The sync tar runs with `--no-xattrs`, so bsdtar can no longer write `._*` AppleDouble companions into the volume tree (the 2026-12-20 CS2015 incident needed a `COPYFILE_DISABLE=1` export before — numbers.py's own inner container.sh calls never saw a prefix on your call; the export is harmless but no longer required). A stale `._*` already in a volume is deleted inside the container (`find /cache/tree-* -name "._*" -delete`) and the run repeated.
- Simulator: `dotnet run -c Release --project sim/league/LeagueSim.csproj` plays 20 Boarlock mirror games; the options are
    listed at the top of `sim/league/Program.cs`, the interface (policies, search diagnostics, `--mcts-wave`, `--deck @`,
    `--profile-search`, roll-forward labels and their intervals) in the tracker's section 6.
    On the GPU: `SOLOSTONE_GPU=1 SOLOSTONE_ORT_DEVICE=cuda bash tools/league/container.sh …` and the run prints
    `ort: CUDA execution provider enabled`. Proofs do not need the GPU; `--fast` cannot see `private/`, so a model kept there
    is run in tree mode.
- Benchmark (the gauge for the speed and memory steps, `docs/superpowers/specs/2026-12-19-optimization-slimming-invariants-design.md`): `SOLOSTONE_GPU=1 bash tools/league/resident.sh start` first (the container needs the GPU at creation), then `bash tools/league/resident.sh exec 'bash tools/league/bench.sh'` — a fixed 20-game set, a 1/3/5/6-process concurrency sweep and a memory-map breakdown; logs under `private/bench/<stamp>/`, about 12 minutes.
- Resident container (long runs — sampling, training rounds): `bash tools/league/resident.sh start|exec|detach|status|stop`
    starts a non-exiting `solostone-dev` holding the same lock as `container.sh` (which then waits); the repository is at
    `/src` (it sees `private/`), commands run with no per-call time cap, `detach` backgrounds them. The unified logging
    (owner, 2026-12-20/21) is defined once in `tools/league/logsetup.py` (Python, not in bash; config in
    `tools/league/logging.conf`): root `private/logs/`, domains `container/replay/train/gauge`,
    `<UTC戳>-<任务>.log`, standard `# <UTC ISO8601> | <域>/<名字> | <命令>` header, every log line prefixed with a UTC
    timestamp, and a closing `# <UTC ISO8601> | exit=<code> | duration=<sec>s` footer. Scripts never format logs: they call
    `python -I -B tools/league/logsetup.py --call <domain> <name> -- <command…>` (runs the task, keeps its stdout raw for
    parsers, writes the log), or `--say <text>` for a standard line; `--root`, `--path`, `--prune`, `--stamp` are the other
    subcommands. The resident's main process (`tools/league/resident_console.sh`) streams every `*.log` under the root into
    stdout, so **`docker logs -f` shows every task**; the files remain the history. One-shot `container.sh` containers are
    `--rm` and leave nothing behind in `docker logs`, so both entries raise a `solostone-logs` sidecar on demand
    (`tools/league/logstream.py`, tail-polls the same files) and **`docker logs -f solostone-logs` shows every task of every
    mode** — no replay of older files, the live stream only. `exec` writes
    `private/logs/container/<UTC戳>-exec.log`, `detach` `<UTC戳>-detach.log`, a `container.sh` call `<UTC戳>-call.log`; long
    jobs write under the root too (training fits use `logsetup.attach`, tqdm progress prints into the job log). A task ends
    cleanly: no container is left behind (a timed-out `container.sh` call removes its labelled container, `replay-round.sh`
    stops the resident it started). Rule (owner, 2026-12-18): everything run inside docker leaves a log file — never let a
    container command's output go nowhere. Stop the resident when done — it blocks every other container call.
- Unified entry `bash tools/league/rc.sh '<command>'` (owner, 2026-12-21): if the resident is running, `exec` into it; if not, start one (the
    resident is kept, only `resident.sh stop` stops it); when the resident is running and the host has headroom (CPU and memory thresholds in
    `tools/league/logging.conf`), it instead goes through the resource lane `container.sh --lane` to run a one-shot call beside the resident in
    parallel, without waiting on the lock (lane build cache `/cache/build-*-lane-<id>`, tree sync `/cache/tree-lane-<id>`; if the lane is busy or
    headroom is lacking, fall back to the resident `exec`).
- `--fast/--head/--with` of `rc.sh` only take effect on the lane call (the resident `exec` runs on the mount); a lane call is a one-shot call and
    carries the 25-minute duration cap — long runs go straight to `resident.sh exec/detach`; the direct usages of `container.sh`/`resident.sh`
    are unchanged (the lane call's log is `private/logs/container/<UTC戳>-lane.log`, the container label `solostone-lane=1`).
- Trainer: `python -I -B tools/train_league.py fit|evaluate|parity|winloss …` (`tools/league/train`) reads sample files only and
    never touches the engine. It needs torch, onnx and onnxruntime, which are in a virtual environment under `private/`
    (never committed) and not in the system Python; its tests are part of the league tools' tests and skip what the Python
    they run in lacks. Sample files are written by a simulator run without `--fast`, so that they land under `private/`
    (they are format `solostone-samples/4`, `.ls4`; the round-0 collection lives under `private/train-run/round0/`).
- No SDK on the host: build and run in the container. The root `Dockerfile` builds `solostone-dev`; the run lines are in
  the tracker's 常用命令 table. `bash tools/league/container.sh '<command>'` runs a command in `solostone-dev` with the
  whole repository mounted read-write, so builds, proofs and generated files land on this tree; `--fast` syncs the tree into the container's Linux volume first (3 s) and runs there, which builds, proofs, the simulator and the gauge use (a rebuild with one card's proof is one call of about 20 s); `--head` runs the committed HEAD instead, `--with <file>` adding files of the tree; it takes a lock, one at a
  time. The sync tar carries `--no-xattrs`, so the host tar can no longer drop `._*` AppleDouble entries into the tree
  (a stale one once shadowed a real file with truncated content — no `COPYFILE_DISABLE=1` prefix needed since 2026-12-21).
- 归一的构建输出（负责人 2026-12-21「编译问题太多，模式太多，简化、归一」的落地）：容器里的构建把 bin/obj 统一落到
  共享卷的 `SOLOSTONE_BUILD_CACHE=/cache/build-*`（根 `Directory.Build.props` 的 ArtifactsPath），宿主挂载的仓库树只留
  源码；树模式用 `/cache/build-src`，`--fast` 每个工作树一份 `/cache/build-tree-<id>`，互不污染。`build_gate.sh`（每次
  调用前的源内容哈希闸）在闸后按机器架构把 ONNX 原生库平铺进输出目录：gpu.linux 包不带 runtime.json（deps.json 没有
  原生条目，运行时只认输出根的平铺探测）且只带 linux-x64——这台 Mac 的 arm64 容器用播种在
  `/cache/libonnxruntime-aarch64/` 的 CPU 版（来自 `private/train-venv` 的 pip onnxruntime；换机或重建卷要重新播种）。
  proofs 在树模式和 `--fast` 都全量可跑；要读 `private/` 的命令（模型、台账、Python 工具的落盘）用树模式（默认）。
- Run what covers your change before you commit: a league proof for an engine change, the league tools' tests for a tool
  change. Do not change a proof's expected value to make it pass; find out why it changed.

## Cards

- A card is identified by its card ID only (`SW_075`, `LOOT_017`). Names are for display, and a Chinese name or card text is
  copied from `facts/league/source/cards.zh.json` (`python tools/league/carddb.py show <ID>` prints the name), never
  translated: card agents wrote 蹂躏 for 毁灭跳击 `SC_004hp` and 改良 for 强化 on 2026-12-13; the old batch files
  held 86 more (观鸟 for 观赏鸟类 and the like), unified the same night. In a comment a card is named by its
  official name; a description goes after it (`官方名（ID，说明）`).
- Card numbers and identity come from the HearthstoneJSON card table in `facts/league/source/`. Refresh it with
  `python tools/league/carddb.py update`: it records what the update changed under `facts/league/db/` and lists the cards
  whose behaviour needs review. `python tools/gen_league_facts.py` regenerates `facts/league/wild.json` from it; the output must match the committed
  files byte for byte.
- `facts/violet-hold-2026-09.json` is the engine's base card file. It is never edited by hand.
- A card's stats come from `facts/`; its behaviour is written in `engine/SabberStoneCore/src/CardSets/Client/Sets/`.
  How to write one is in the tracker's section 5. Every Wild league behaviour lives in its own file:
  `Sets/League/<ID>.cs` with `[LeagueCard("ID", dbfId, Version = "<fp>")]` on `static void Configure(Card)`,
  and its proof in `tests/league/Cards/<ID>.cs` (`card-<ID>`). Registration is automatic: `LeagueCardAttribute.Apply`
  reflects every static `[LeagueCard]` method (there is no central registry file; `LeagueCards.cs` is gone). `Version`
  is the row's `fp`; `league-versions` lists the files whose fingerprint is stale. A base-file card with no definition
  row (see below) writes `[LeagueCard("ID", dbfId)]` without `Version`; the card table (wild) is the single source of
  truth and every card has exactly one definition.
- From 2026-12-14 (the owner's rule) a change to an existing card's behaviour is made on the card in the standard form:
  its own file with `[LeagueCard("ID", dbfId, Version = "<fp>")]` and its own proof
  `tests/league/Cards/<ID>.cs`. An upstream `*CardsGen.cs` registration is not patched in place. An engine-level fault
  is fixed in `Actions/<Mechanic>Rules.cs` with a proof and no card file changes. Mechanical normalization of old card
  files (attribute injection, base-row attributes, unused registration constants, single-card file naming) runs
  through the Roslyn tool `tools/league/cardgen/LegacyConvert` (`dotnet run --project tools/league/cardgen/LegacyConvert
  -- /src` in the resident container; modes `--base-rows`, `--prune-consts`, `--rename-single`, `--dry-run`; idempotent).
  Do not edit mechanical card-file shapes by hand or with ad-hoc text surgery. The split of the fingerprint into a
  behaviour one and a numbers one is decided (tracker section 9) and not built.
- The per-mechanic recipes (which `Rules` file a mechanic lives in, which declaration face a card uses, which proof checks it) are
  tracker §2.2 (the hook-point index) and §5 (the card-writing reference); this file keeps only the rules and does not repeat them.
- Engine code outside a card's own definition never names a card id: a card declares what it is in its own file (`card.<Property>`, a tag,
  `Rules.Declare`), and a rule only one card has is a declared mechanic (`Actions/<Mechanic>Rules.cs`). The `engine-ids` proof holds the
  count of named ids at 489: a new site fails it; a cleanup lowers the number and says so in the commit. The classification
  is in the tracker's G list.
- **注释与文档格式**（负责人 2026-12-21 定：A2 分层/B1 文件头/C1 快照/D1 装载器/E1 单一事实源；**增量执行——改到哪个文件，就把那个文件顺手带到这个格式**，不做专门清扫波次）：
  - 公共 API（跨目录消费的 internal/public）写 `/// <summary>` 中文单句（Microsoft XML doc 规范：一句，补充背景用 `<remarks>`，完整句）；机制内部的读点、不变量、规则出处用 `//` 中文讲「为什么 + 读点在哪」。
  - 注释不写日期戳、批次号、迁移史（git 与 tracker 拥有历史）；不复述模式名（「照 X 模式」不写——helper 本身就是模式）；不重复代码可读的内容。
  - `facts/league/catalogs/*.json` 纯数据，不写字段级注释；目录的说明（谁读、行序语义）放装载器一行中文。
  - 规则文件与单卡文件带 1–3 行文件头（这是什么 + 挂钩点）；单卡文件缺头的随下次触碰补。
  - tracker 2.1 头注只留最新一条（≤3 行）+ 指针，历史全在 2.3；2.1 数字行只保当前值，旧值随历史走。plan 文档收尾后进度块压成一行指针，不与 tracker 双写。AGENTS.md 是唯一规范源。
  - 行文去 AI 味（负责人 2026-12-29 定，口径按 skill `lieflat-less-ai-tone`）：叙述句不写机械句式与填充词（「说白了」「这意味着」类）、分模型指纹（破折号/分号堆叠）能拆就拆；句长节长这类整篇分布特征不逐处造参差；表格/清单型运维文档（binding、lessons、tracker 表行）信息密度优先，散文口径不硬套；skill 的 X 级清单（实测非 AI 味）永不改。增量执行，改到哪个文件顺手带。
- 声明写到哪，按这条线分（2026-12-21 定的惯例）：引擎核心语义读的声明留在 `Card` 的属性上（TitanAbilities、
  RetainedSpellId、BonusKeyword 这批）；机制专属的声明走机制文件自己的注册面（`FamilyRules.Declare(card, …)`、
  `AfterAttackRules.Register(dbfId, …)`、BonusEffects 按附魔声明登记那批）——机制文件拥有自己的声明，`Card`
  不为单个机制长属性。常备策划数据（规则层的卡牌清单/映射表，纯数据无逻辑）不写进引擎：进
  `facts/league/catalogs/<名字>.json`（`Loader.Catalogs` 按名字取，随程序集嵌入，catalogs proof 闸转录错误，
  FabledRules 是样板）；带逻辑的表（ZephrysPool 的 lambda 门、ClassicCardRules 的 switch）留在引擎不拆。单实现的
  静态规则类不抽 C# interface（没有第二个实现，接口只产生跳转成本）。
- 判定与生成的边界（2026-12-21 定）：「引擎已实现」的唯一权威是运行时 `Card.Implemented`——普查与覆盖率工具吃
  `SOLOSTONE_DUMP_IMPLEMENTED` 落的 TSV（`ImplementedDumpProof` 重建），判定二值（完全实现/未实现），不做文本近似；
  卡文件生成走 `cardgen/generate.py`（spec 驱动、只造新文件），改既有卡文件走 Roslyn 的 LegacyConvert；发现配方纯过滤在
  `DiscoverRecipeRules.Declare` + `discover-recipes.json` 目录声明，带逻辑的仍走卡文件 Func。

## Pitfalls

Every line here was paid for once. [docs/PITFALLS.md](docs/PITFALLS.md) has the full list with the evidence; read the section
that covers your task before you start. Step on something new: add it there in the same turn and say so in your report.

- **Writing a card's behaviour** (§ Writing a card's behaviour): move, swap and transform through `SwapRules`/`Generic.*`;
  a spell that must have a target is never cast without one; a card you cannot finish is reported by count with the reason
  and the missing IDs.
- **Proofs** (§ Proofs): every card gets an assertion of its own; a smoke game is not a regression test; a quoted wiki rule
  counts only after it was read on the page.
- **Simulation** (§ Simulation): a policy needs an idle guard and a stop rule; a stall names its action; death is 0 or less
  Health, not "was damaged".
- **Facts and merging a batch** (§ Facts and merging a batch): one card, one registration — a second breaks the whole card
  table; batch commits conflict by design and resolve by union; commit the regenerated `wild.json` before pushing.
- **Building and proving on this machine** (§ Building and proving on this machine): one build at a time, in the container;
  a scratch file never goes under `tests/league/`; measure from a `--head` snapshot when the shared tree does not compile.
- **Match logs** (§ Match logs): a `Power.log` holds names and accounts — mask every name hslog registers, never print a
  packet object, and convert before the client rotates the log away (six sessions only).
- **Sub-agents and tokens** (§ Sub-agents and tokens): one fresh agent per batch; review by risk and let proofs decide
  numbers; stop an agent once its final report is in.
- **Workflow scripts on this host** (§ Workflow scripts on this host): container work goes through Git Bash by a git alias;
  leave the asks of finished agents byte-identical.
- **Training, samples and the evaluator** (§ Training, samples and the evaluator): the sample's answer is an index inside
  the action rows; what a stop rule reads must be in the observation; a seed is one shuffle of each deck.
- **Replay records and the store** (§ Replay records and the store): replay completeness lives in the replayer (plants,
  `deck_out`, hand alignment); a step the record cannot honour fails loudly; the store is local and never committed.
- **Tool usage, not a pitfall** (§ The MCP tools that save tokens here): ctx in JavaScript only, before Bash or Read;
  locate code with `codebase-search`.

## Dispatching agents

The burn is measured now: `python -I -B tools/league/cost_report.py --days 7` reads the local usage store
read-only. The 7 days to 2026-12-15 spent 4.6B tokens, 99.6% of it re-sent context and 98.7% of that read
from cache — the lever is context size times turns, not cache misses. One workflow hole ran nine parallel
write lanes for 1.1B. One card-group session that never rotated ("添加术士五费以上亡语卡") carried a context
that grew to about 390k tokens and paid 154M for it, output only 0.3% of the total; the same work from a
fresh sub-agent with a finished design (E11) cost 57 requests and 4.7M. Rules:

- One session, one group, then a fresh session. A session's cost grows with every card it adds (21.8M, 28M,
  40.1M measured over three cards in one session); the 154M session is that curve run to the end.
- Sequential beats parallel wherever agents write. One agent at a time per file set; parallel lanes only for
  independent reads or disjoint files, each with a stated token budget.
- The main agent builds the tasks and the briefs and owns every build, test and fix at the end; a sub-agent only produces files inside
  its own disjoint file set — no container, no commits, no shared documents (owner, 2026-12-15 and 2026-12-17: it is what avoids lock
  contention and conflicting edits).
- One agent per group of cards, never one per card. The brief carries: scope (files, card IDs), pointers
  (tracker 2.1/2.2, the PITFALLS section), the ctx and codebase-search rules, the budget, and "end your own
  background waits before you report".
- Whole file in one Write; many small Edits are many turns (3,299 Edits and 3,291 Reads in those 7 days,
  each turn re-billing the whole context). Grep, then read ranges; never re-read what a report stated.
- Deterministic gates decide numbers (`numbers.py --gauge`, the proofs); review by risk; no reviewer and
  checker on one deliverable; documentation goes to an agent as finished text.
- Two or three fix rounds on one thing is the limit: report what is looping instead of continuing
  (owner, 2026-12-13).
- The dispatcher stops a sub-agent once its final report is in (TaskStop): a stale background wake costs
  about 250k tokens.
- AGENTS.md, docs/ and everything an agent already holds stay byte-stable while it runs: an edit invalidates
  its cache and re-bills the whole prompt. Volatile reminders go through PITFALLS-NOTE.txt, never into this
  file mid-run.


## Commits

- Work on `main` directly. This fork takes nothing from upstream but the engine, so there is nothing to merge.
- Message style `<type>: <change>; <change>`: one line that says what changed; the details are written once, in the tracker. Never rewrite pushed history, never `--no-verify`.

## Hard rules

- **No Blizzard files.** Commit no client file, library, art, sound, decompiled code or anything extracted from a client.
  The card data in `facts/` is covered by [NOTICE](NOTICE).
- **No money, of any kind.** Nothing here takes payment or earns income.
- **No servers.** Nothing in this project hosts a server, an online mode or matchmaking.
- Do not commit credentials, keys, tokens, account data, or personal paths and machine names.
- `private/`, `references/` and `evidence/` are never committed.
- **No real match logs.** A `Power.log` holds player names and accounts. It is read only on the owner's machine and never
  goes into a commit; the store's per-game split logs stay local under `private/replay-store/` too. The anonymized replay
  records themselves (solostone-replay/1: numbers, card IDs, zones; players are Player1/2, accounts zeroed) are committed
  under `data/replay-records/` since 2026-12-23 (owner's call) so other environments can replay and diff the engine — the
  flow is `replay_store.py update`, then copy `records/*.json` and `index.json` into `data/replay-records/`. A script that
  reads one silences hslog's own logging (it
  prints the raw line) and never prints a packet object (player references carry names). A script that scans logs masks
  the bare names after `Entity=`, and `Player=`, `entityName=` and `GameAccountId=`. Sub-agents do not read logs.

## Where things are

`engine/` rules engine · `sim/league/` league simulator · `facts/` card data · `data/league/` opponent pool ·
`tools/league/` Python tools · `tests/league/` engine proofs · `tests/league-tools/` tool tests ·
`docs/WILD_LEAGUE_TRACKER.md` the progress record. Proof-side gotchas live in `docs/PITFALLS.md` § Proofs.
