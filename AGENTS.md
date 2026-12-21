# Working in the SoloStone engine repository

For people and coding agents alike. Be direct and brief.

## What this is

A Hearthstone rules engine (modified SabberStone, AGPL) with the Wild league data and tools built on it. The goal
(owner, 2026-12-17) is a **general Wild deck model, completed by adversarial training**: search self-play trains it
(the network plays itself and the pool through a Monte-Carlo tree search over sampled opponent worlds; the policy head
learns root visits, the value head learns real outcomes), and the tree search stays on at delivery as an optional
amplifier — the recorded shape is model + search. 野猪术 (Boarlock) is the first deck: its line policy stays as teacher
and yardstick, and round 0 trains on the Boarlock mirror before the pool opens.

The pool/cleanup round (owner, 2026-12-20, merged from `exp/card-pool-modes`): card Standard/Wild membership derives from the set via a rotation config (`facts/league/sets.json` — current + prior standard year + Core, wiki-checked; read through `Card.PoolMode` ← `Loader/StandardSets.cs`), `ExcludeFromLegacyRandomPools` is retired (2,209 inline writes deleted; the read-only upstream tag data 2936/4445 stays; legacy pools ask `Cards.InLegacyRandomPools` — tag exclusions + the LeagueFacts added-id ledger + `DeclareLegacyPoolExclusion` for mechanic/VAN/event helpers). Every Wild league behaviour is a single-card file carrying `[LeagueCard]` (936 attributes: 908 versioned + 28 base-file rows without `Version`), auto-registered by `LeagueCardAttribute.Apply`; `LeagueCards.cs` is gone, the `legacy_fp` gate sits at 0 ids, and mechanical card-file changes go through the Roslyn tool `tools/league/cardgen/LegacyConvert` (`--base-rows`, `--prune-consts`, `--rename-single`, `--dry-run`; the Python text-surgery attempt and the whole-class-move variant are PITFALLS entries). Container workflow notes: `--fast` outputs never return to the host tree — tree-mutating conversions run through the resident; the container lock wait prints progress every 30 s.

The optimization/slimming/invariants round (owner, 2026-12-19/20): step 0 (benchmark gauge, disjoint timing segments, memory report) and invariants ③–⑭ are done (overflow decisions measured 0 on the 20-game set, CPU fixture); the slimming plan's Tasks 0–5 are done (trainer split into one head table and one sample decode path, `ReplayPlayer` split into a facade plus `sim/league/Replay/` files, gauge green with line counts recorded in the tracker's 2.1 table); the speed/memory plan's Task 1 profiling points/micro-benchmark and Task 4 Steps 1–2 are done (world-install observation check only on the first successful slot per search, about -26% CPU total), while GPU/S1/S2/S3/S5 and adaptive-search tasks (speed plan Tasks 2–3 and 5–9) remain open as written in `docs/superpowers/plans/2026-12-19-optimization-*.md`.

The current round (owner, 2026-12-17) is value-network V2 on the way to that loop: steps 0–6 are done (opponent belief
in the encoding, sample format 3→4, the evaluator interface + the objectified search in `sim/league/Search.cs` —
no rollouts, policy prior + value truncation — with the pointer-style policy head and the S/M/L sizes; then the sampled-world
design, owner-approved 2026-12-18, and its build: every simulation draws an opponent world (`sim/league/WorldSampler.cs`) and
installs it into its clone through `HiddenZoneRules.Install`, and the search runs its leaves in waves (`WaveSize`, default 32)
through one evaluator call, on the GPU when `SOLOSTONE_ORT_DEVICE=cuda`; then round-0 sampling, 2026-12-18: sample
format 4 (`solostone-samples/4`, `.ls4` — per-game seed, first player, deck ids, final trace; per-labelled-decision
roll-forward outcome cells; a file trailer) and `RolloutLabeler` (`sim/league/RolloutLabels.cs`, clones the position and
replays it with line policies only, budget "labels ≤ games" → `--rollout-every 1040` measured). Steps 7 and 9 are done
(2026-12-19: the trainer rewrite — seven-head network, seed-based holdout, ID-keyed checkpoints, on-disk sample cache,
the full evaluation table — and the simulator reading head sets from ONNX metadata; the advisor entry
(`--advise-record`) works end to end), and the round-1 self-play chain (sample → fit → export → paired A/B)
completed 2026-12-19 — the numbers and the paired win rates live in the tracker's 第 7 步与第 1 轮自训练 row. The
self-play loop's design (step 10) waits for the owner to settle the batch size / simulations / size tier it needs;
the step table is in
`docs/superpowers/specs/2026-12-17-value-network-v2-revision-design.md` (amended by
`docs/superpowers/specs/2026-12-17-value-network-evaluator-design.md`). The encoding, the network and the evaluator's interface are designed in
`docs/superpowers/specs/2026-12-17-value-network-evaluator-design.md`. Alongside the training line runs the replay
restoration campaign (owner, 2026-12-19, **first priority**): 100% real-match replay reproduction in batches on
`main` — without it the engine's correctness and the trained models mean nothing; round 10 (2026-12-20) left 317 diff
places over 47 records and the next batch works the F-class residuals defined from it. `sim/league` is a small simulator that plays
deck lists against each other under a greedy, a random, the Boarlock line (`line-boarlock`, a scripted teacher), a
neural policy or the search policy, and `tools/league/replay_from_log.py` turns the
owner's local `Power.log` files into anonymous replay records for checking the engine step by step (the replayer
replays records step-exact and converts them to sample files).

The advisor's pipeline (2026-12-14): `sim/league/Observation.cs` encodes what a player sees, `Samples.cs` writes every
decision to a sample file, `tools/league/train` fits policy, value and belief heads on those files and exports ONNX,
and `NeuralPolicy` plays that file in the simulator. What the first generation measures is in the tracker's 2.1 and its
section on training.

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
    listed at the top of `sim/league/Program.cs`, the interface is in the tracker's section 6. With `--policy mcts` the summary
    line carries the search's diagnostics (ms per decision, the clone / tree / eval / world segments, voided simulations by
    cause, fault kinds) and a `progress:` line comes every 10 games; `--mcts-wave N` sets the leaves per evaluator call.
    `--mcts-wave N` sets the leaves per evaluator call; `--profile-search` adds one line of CPU hot-path profile totals
    (`keys / steps / legal+encode` ms) to the mcts summary. `--deck @Boarlock` draws each seat's deck list from that archetype's versions by games; `--rollouts K --rollout-policy
    line-boarlock` adds roll-forward labels to sampled decisions (`--rollout-every`, `--rollout-steps`; the summary line
    reports the measured label/game ratio and its suggested interval).
    On the GPU: `SOLOSTONE_GPU=1 SOLOSTONE_ORT_DEVICE=cuda bash tools/league/container.sh …` and the run prints
    `ort: CUDA execution provider enabled`. Proofs do not need the GPU; `--fast` cannot see `private/`, so a model kept there
    is run in tree mode.
- Benchmark (the gauge for the speed and memory steps, `docs/superpowers/specs/2026-12-19-optimization-slimming-invariants-design.md`): `SOLOSTONE_GPU=1 bash tools/league/resident.sh start` first (the container needs the GPU at creation), then `bash tools/league/resident.sh exec 'bash tools/league/bench.sh'` — a fixed 20-game set, a 1/3/5/6-process concurrency sweep and a memory-map breakdown; logs under `private/bench/<stamp>/`, about 12 minutes.
- Resident container (long runs — sampling, training rounds): `bash tools/league/resident.sh start|exec|detach|status|stop`
    starts a non-exiting `solostone-dev` holding the same lock as `container.sh` (which then waits); the repository is at
    `/src` (it sees `private/`), commands run with no per-call time cap, `detach` backgrounds them. Since 2026-12-20 (owner:
    「容器运行需要输出日志；日志统一放统一格式；过期日志定期删除」; 2026-12-21: 日志统一在 Python 维护、所有日志输出到
    docker logs) the unified logging is defined once in `tools/league/logsetup.py` (Python, not in bash; config in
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
  whose behaviour needs review. `python tools/gen_league_facts.py` regenerates `facts/league/wild.json` and
  `facts/league/wild-patch.json` from it; the output must match the committed files byte for byte.
- `facts/violet-hold-2026-09.json` is the engine's base card file. It is never edited by hand.
- A card's stats come from `facts/`; its behaviour is written in `engine/SabberStoneCore/src/CardSets/Client/Sets/`.
  How to write one is in the tracker's section 5. Every Wild league behaviour lives in its own file:
  `Sets/League/<ID>.cs` with `[LeagueCard("ID", dbfId, Version = "<fp>", Corrected = …)]` on `static void Configure(Card)`,
  and its proof in `tests/league/Cards/<ID>.cs` (`card-<ID>`). Registration is automatic: `LeagueCardAttribute.Apply`
  reflects every static `[LeagueCard]` method (there is no central registry file; `LeagueCards.cs` is gone). `Version`
  is the row's `fp`; `league-versions` lists the files whose fingerprint is stale. A corrected card (one in
  `wild-patch.json`) sets `Corrected = true`. A base-file card with no definition row (see below) writes
  `[LeagueCard("ID", dbfId)]` without `Version`.
- From 2026-12-14 (the owner's rule) a change to an existing card's behaviour is made on the card in the standard form:
  its own file with `[LeagueCard("ID", dbfId, Version = "<fp>", Corrected = ...)]` and its own proof
  `tests/league/Cards/<ID>.cs`. An upstream `*CardsGen.cs` registration is not patched in place. An engine-level fault
  is fixed in `Actions/<Mechanic>Rules.cs` with a proof and no card file changes. Mechanical normalization of old card
  files (attribute injection, base-row attributes, unused registration constants, single-card file naming) runs
  through the Roslyn tool `tools/league/cardgen/LegacyConvert` (`dotnet run --project tools/league/cardgen/LegacyConvert
  -- /src` in the resident container; modes `--base-rows`, `--prune-consts`, `--rename-single`, `--dry-run`; idempotent).
  Do not edit mechanical card-file shapes by hand or with ad-hoc text surgery. The split of the fingerprint into a
  behaviour one and a numbers one is decided (tracker section 9) and not built.
- A minion's Spellburst is `Trigger = SpellburstRules.Trigger(task)` (`Actions/SpellburstRules.cs`); the rules it encodes
  and where the engine already provides them are in that file's comment. "After you cast a spell" fires for spells played
  from hand only, which is the retail rule.
- A hand action on a card in hand (Forge) is `card.ForgeTarget = "<forged id>"` (`Actions/HandActionRules`, `HandActionTask`);
  Corrupt is `HandProgressMode.HigherCostPlayed`, Infuse `FriendlyDeaths`, Blossom `OwnerTurnEnds`; Miniaturize and Gigantify are
  `card.OnPlayAdds`. A spell that discovers continues through `DecisionSpellTask` and `DiscoverThenContinueTask`.
- A deck-building card's sideboard (E.T.C.'s band, Zilliax's modules) is `Actions/DeckbuildingRules.cs` (`HasSideboard`, `Validate`,
  `StartingCard`, `TakeFromBand`); the simulator carries it from the meta file (`DeckList.Sideboards`), a deck string does not hold one.
  A minion composed of two parts (Zilliax) goes through `GeneratedDefinitionRules.Compose`; its template joins `SplitsAuras`.
- A Titan is `card.TitanAbilities = new[] { "<ability 1>", … }` in card order (`Actions/TitanRules`, `TitanTask`, `PlayerTaskType.TITAN`);
  its ability tokens are 0-cost spell cards with their own `[LeagueCard]` in the Titan's file. An ability is not a spell cast: no
  after-cast event, no spell counters, no spell-damage. Titans stay out of every random and discover pool (`DeckbuildingRules.NeverGenerated`).
- 「每当本随从攻击时」读不到被打目标：AFTER_ATTACK 的事件只有攻击者，走 `AfterAttackRules.Register(dbfId, 步骤)`
  （`Actions/AfterAttackRules.cs`，TheLeviathan 同一条路）——触发里挂它返回的任务，步骤在攻击结算完之后跑，
  `stack.Number1` 是被打目标的实体号。Check: `card-TTN_330`, `card-TOY_100`.
- A Starship Piece is a card whose definition row carries tag 3568 (`StarshipRules.IsPiece`): a dead piece is recorded on its owner, and
  launching is a player action (`Actions/StarshipRules.cs`, `LaunchStarshipTask`, `PlayerTaskType.LAUNCH_STARSHIP`, 5 mana). "Also
  triggers on launch" is `card.StarshipLaunchTask = <task>`; "Transforms if you launched a Starship this game" is
  `card.TransformAfterLaunch = "<id>"`.
- A facts row holds tag numbers, read by name: `HEALTH` is 45, `ATK` 47, `COST` 48. Take numbers through the engine
  (`card.Cost`, `card[GameTag.ATK]`, `card[GameTag.HEALTH]`) or `python tools/league/carddb.py show <ID>`, never by
  position in the row.
- When a card asks a question many cards ask (which minions effects can see, which is left-most), use the engine's shared
  helper (`BoardZone.Interactable` and its `Any`/`Count`/`First`/`LastInteractable` forms), not a loop of its own. If no
  helper exists and the same check is written out in several cards, add one helper and move them onto it.
- A card taken out of the setaside zone is removed first: `Generic.RemoveFromZone(controller, card)` then `Generic.AddHandPhase`. The
  engine's `Add` never detaches a card from its old zone. Check: `league-neutral-1`, "MarinTwice". The same holds for a minion
  summoned out of the deck (`SummonTask` removes it; Madam Goya's old swap once left a minion on the board and in the deck list):
  the `Runner` reports a card that a hand or deck lists while it is elsewhere. Check: `league-base-cards`, `runner-invariant`.
- A collectible card outside the opponent pool gets its definition row by being listed in `facts/league/tokens.txt` (the generator's
  only extra list) together with its tokens; regenerate, then take `fp` from the new row. A card whose definition is already in the
  engine's base file with the card table's values gets no row, so there is no fingerprint to pin: its file carries
  `[LeagueCard("ID", dbfId)]` without `Version` (`LeagueCardAttribute.Apply` rejects a missing `Version` only when
  `LeagueFacts.HasCardTableRow` finds a row; `league-versions` counts the 28 base-row files separately, while a
  versioned file with no row still reports "no definition row"). Check: `card-ULD_208`, `card-ULD_177`.
- A decision Battlecry's run that leaves a choice open (a cast spell with a plain Discover) holds the next runs until it is answered
  (`DecisionBattlecry.WaitsForChoice`). Check: `decision-play-wait`.
- A counter is `Actions/CounterRules.cs`: an effect arms a card in play (`CounterRules.Arm(holder, CardType)`), a Secret is one by
  declaration (`card.Counters`), and `PlayCard` judges each play: a minion before it enters play, a spell after the play's own triggers.
  Of several, the holder that entered play first goes off; a Secret that must know beforehand whether it is that one asks
  `CounterRules.First`. A card that leaves the game goes through `Generic.LeaveTheGame`. Check: `counter`, `card-AV_113`.
- What the opponent may know about a hidden card is a mark in `Actions/HiddenZoneRules.cs`, kept on `Game.HiddenInfo` by entity
    id and carried by clones and snapshots: `SetKnownToOpponent` (a minion returned from the board to the hand, a card a public
    effect fixes into the enemy deck), `SetPositionKnownToOpponent` (its slot is known too; `Install` never redraws or moves such
    a slot), and `SetProvenance` on every generated entity (opening, fixed, discover, random card, from hand, from deck, summon,
    transform) so the simulator's world sampler redraws it from the real pool (`Actions/ProvenancePools.cs`). A reveal that fixes
    the card declares `ChangeEntityTask.RevealsTarget`. Check: `league-hidden-zones`, `league-provenance`.
- Honorable Kill is `card.HonorableKillTask = <task>` on the source card (`Actions/HonorableKillRules.cs`); it is judged where
  damage settles (`Character.TakeDamage`): the source's controller's turn, a target that was alive and lands exactly on 0.
  Check: `honorable-kill`, `card-AV_200`.
- A hero card needs no card code beyond its own text: `PlayCard.PlayHeroCore` keeps the old hero's health base and damage, adds the
  armor and installs the row's HERO_POWER; a multi-class hero keeps the class. A `$` number in a Hero Power's text is Hero Power
  Damage (`Hero.HeroPowerDamage`), not Spell Damage. Check: `card-SC_004`.
- "Refresh this" on a Hero Power is `Trigger = HeroPowerRefreshRules.AfterFriendlyMinionAttack()` (`Actions/HeroPowerRefreshRules.cs`;
  only the power in the slot is refreshed). "Your hero attacks this game" is a game counter, `GameCountersRules.HeroAttacks`,
  written where `Actions/Attack.cs` commits an attack: one that dealt no damage counts, being attacked does not.
  Check: `hero-power-refresh`, `hero-attack-counter`, `card-AV_204`.
- A restriction on what a player may play from hand ("can only play their left- and right-most cards") is
  `Actions/HandLockRules.cs`: the enchantment declares itself (`HandLockRules.Declare(card)`) and removes itself at the end
  of its controller's turn (`HandLockRules.Expiry()`); `BlocksPlay` is asked in `Options`, `IsPlayableByPlayer` and
  `PlayCardBlock`. Check: `hand-lock`, `card-MAW_014`.
- "Your hero can only take N damage at a time" is a declaration on the holder (`DamageCapRules.Declare(card, n)`): a minion's
  aura or an enchantment on the hero; `DamageCapRules.HeroCap` is asked once in `Character.TakeDamage`, before Armor and
  before the predamage triggers. Check: `damage-cap`, `card-REV_504`.
- "Secrets can't be revealed" is `card.SecretsCantBeRevealed = true` on the minion (`Actions/SecretRevealRules.cs`): both
  players' Secrets stay shut while it is in play and not silenced. Check: `secret-reveal`, `card-MAW_032`.
- "After you Trade this" is `card.AfterTradeTask = <task>` (`Actions/TradeRules.cs`): it runs on the traded card in its deck
  once the trade has resolved. Check: `after-trade`, `card-DED_527`.
- "After you Discover a card" is `Trigger = DiscoverRules.AfterDiscover(task)` (`Actions/DiscoverRules.cs`,
  `TriggerType.AFTER_DISCOVER`), raised where a Discover completes and judged by who discovered (a pick from the
  opponent's hand is your Discover too). A card whose text says "Discover" marks its pick as a Discover, whatever its
  recipe: a Func recipe passes `DiscoverRealRules.PrepareDiscover` as the second argument (fixed offers: the first), a
  choice among existing entities declares `LeagueChoices.DiscoverPick(card)`; a choice whose text does not say Discover
  raises nothing. `league-discover-event` scans every Discover-text league card for an unmarked recipe. Check:
  `after-discover`, `league-discover-event`, `card-GDB_841`.
- "Craft a custom 1-Cost Potion" is `PotionCraftRules.Craft("<potion id>")` (`Actions/PotionCraftRules.cs`: Kazakus's
  1-Cost ingredients, two picks). Check: `potion-craft`, `card-VAC_523`.
- "Damage your hero has taken this turn" is `Hero.DamageTakenThisTurn`, cleared for both heroes at every turn end.
  Check: `card-GDB_125`.
- A questline's stages are `QuestDefinition` rows: the middle ones with `QuestRewardKind.NextStepIntoPlay` and the
  next stage's id, the last one with the reward that goes to the hand. A completed stage puts the next one into the quest
  slot at once (`QuestRules.InstallNextStep`: no hand, no mana, no play or cast event, and the completing event does not
  count for it). A line in the slot refuses every other line and every quest (`QuestRules.CanInstall`). Check:
  `questline-step`.
- A cost floor ("Cards can't cost less than (N)") is a cost aura with `EffectOperator.FLOOR` on `AuraType.HANDS`; it is clamped
  where the actual cost leaves (`CostRules.AtLeast`), never on the hidden cost. Check: `cost-floor`.
- A Choose One card declares its option cards in its own file: `card.ChooseOne = true; card.ChooseOneOptions = new[] { "<option>", … }`
  in the order of its text (the loader reads the declaration before the table left to upstream cards). "Set your maximum Mana to N" is
  `Generic.SetMaxMana(controller, n)`. Check: `choose-one-options`, `mana-cap`.
- A card of a family the card table has no tag for (the StarCraft factions Zerg, Protoss, Terran; the Librams) declares it in its own file:
  `FamilyRules.Declare(card, CardFamily.Protoss)`, tokens included, and engine code asks `FamilyRules.Is`. A reduction for a family is
  `FamilyRules.CostLess(family, amount, cardType?, zone)` on an enchantment attached to the controller
  (`AddEnchantmentTask("<id>e", EntityType.CONTROLLER)`), removed by `FamilyRules.RemovedWhenPlayed(family, cardType?)` when the next
  such card is played; "this turn" is the enchantment's `TAG_ONE_TURN_EFFECT`. Check: `family`.
- Engine code outside a card's own definition never names a card id: a card declares what it is in its own file (`card.<Property>`, a tag,
  `Rules.Declare`), and a rule only one card has is a declared mechanic (`Actions/<Mechanic>Rules.cs`). The `engine-ids` proof holds the
  count of named ids at 530: a new site fails it; a cleanup lowers the number and says so in the commit. The classification
  is in the tracker's G list.
- **注释与文档格式**（负责人 2026-12-21 定：A2 分层/B1 文件头/C1 快照/D1 装载器/E1 单一事实源；**增量执行——改到哪个文件，就把那个文件顺手带到这个格式**，不做专门清扫波次）：
  - 公共 API（跨目录消费的 internal/public）写 `/// <summary>` 中文单句（Microsoft XML doc 规范：一句，补充背景用 `<remarks>`，完整句）；机制内部的读点、不变量、规则出处用 `//` 中文讲「为什么 + 读点在哪」。
  - 注释不写日期戳、批次号、迁移史（git 与 tracker 拥有历史）；不复述模式名（「照 X 模式」不写——helper 本身就是模式）；不重复代码可读的内容。
  - `facts/league/catalogs/*.json` 纯数据，不写字段级注释；目录的说明（谁读、行序语义）放装载器一行中文。
  - 规则文件与单卡文件带 1–3 行文件头（这是什么 + 挂钩点）；单卡文件缺头的随下次触碰补。
  - tracker 2.1 头注只留最新一条（≤3 行）+ 指针，历史全在 2.3；2.1 数字行只保当前值，旧值随历史走。plan 文档收尾后进度块压成一行指针，不与 tracker 双写。AGENTS.md 是唯一规范源。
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
- **No real match logs.** A `Power.log` holds player names and accounts. It is read only on the owner's machine; neither
  it nor the replay records made from it go into a commit. A script that reads one silences hslog's own logging (it
  prints the raw line) and never prints a packet object (player references carry names). A script that scans logs masks
  the bare names after `Entity=`, and `Player=`, `entityName=` and `GameAccountId=`. Sub-agents do not read logs.

## Where things are

`engine/` rules engine · `sim/league/` league simulator · `facts/` card data · `data/league/` opponent pool ·
`tools/league/` Python tools · `tests/league/` engine proofs · `tests/league-tools/` tool tests ·
`docs/WILD_LEAGUE_TRACKER.md` the progress record.
- A proof's `MechanicProof.Registered` takes league-registered cards only: a classic filler passed to it fails
  `is registered exactly once` (upstream-implemented, not in the league registry); the dummy (`CS2_120`,
  `CS2_029`) is only for scenarios. A minion's `ZonePosition` is 0-based. An entity's cost is `entity.Cost`;
  `entity.Card.Cost` is the definition's and cannot see a cost aura. Check: `card-GDB_321`, `card-SCH_147`.
- `ComplexTask.Create(ConditionTask, …)` chains unconditionally; the gate is `ComplexTask.Conditional(SelfCondition, task)`.
  A weapon's "+N Durability" writes the base tag (`weapon[GameTag.DURABILITY] += N`); the `Durability` setter drops
  accumulated DAMAGE. Permanent cost enchants need typed `Cost.Effect(ADD, n)`; `CostRules.AddModifier` rejects CAP.
  A Discover task hidden inside a CustomTask lambda is invisible to `league-discover-event`'s Power-graph reflection —
  put condition and discover into the task tree. Check: `card-MAW_028`, `card-MIS_101`, `card-DRG_315`, `card-WON_066`.
- Proof gotchas from the six-group round: a hero-attack lifesteal assertion counts the defender's riposte (it swings
  before death processing); `CS2_231` in the base file is a Wisp (0 cost), not Deathwing; `SetHand` with two copies of
  an id makes `MechanicProof.InHand` (Single) throw — use `HandZone.First`; scenario mana should cover the pool
  (`Mana(player, 10)`), the assert is playability not the cost. Check: `card-DED_522`, `card-DRG_315`, `card-LEG_CS3_033`, `card-SC_004`.
