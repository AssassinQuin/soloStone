# Working in the SoloStone engine repository

For people and coding agents alike. Be direct and brief.

## What this is

A Hearthstone rules engine (modified SabberStone, AGPL) with the Wild league data and tools built on it. The goal is an
advisor for the Wild deck 野猪术 (Boarlock): mulligan and play suggestions, trained on self-play in this engine.

The current round (owner, 2026-12-09) is simulation: Boarlock against the other main Wild decks, games that finish
quickly and correctly, and the engine checked against the owner's real match logs. `sim/league` is a small simulator that
plays deck lists against each other under a greedy, a random, the Boarlock line (`line-boarlock`, a scripted teacher) or a
neural policy, and `tools/league/replay_from_log.py` turns the
owner's local `Power.log` files into anonymous replay records for checking the engine step by step (the engine-side
replayer is still being built).

The advisor's pipeline (2026-12-14): `sim/league/Observation.cs` encodes what a player sees, `Samples.cs` writes every
decision to a sample file, `tools/league/train` fits the policy on those files and exports ONNX, and `NeuralPolicy` plays
that file in the simulator. What the first generation measures is in the tracker's 2.1 and its section on training.

This fork split from upstream SoloStone on 2026-12-09 and keeps its engine only. The game plugin, the installer and the
upstream test suites are gone. Upstream's AI is not used: training and advising are designed here. The rules the owner
set, the measured state and the task list are in [docs/WILD_LEAGUE_TRACKER.md](docs/WILD_LEAGUE_TRACKER.md); read its sections 2.1 (the state table, with the way a group of cards is built) and 2.2 (the engine's hook points) before
you touch the league work, and update the table in 2.1 before you finish; 2.3 is history and is read only where a question points into it.

## Build and test

- .NET SDK **10.0.402** exactly (`global.json` pins it). Python 3.11 with `pip install -r tools/league/requirements.txt`.
- Engine: `dotnet build engine/SabberStoneCore/SabberStoneCore.csproj -c Release` (warnings are errors).
- League proofs: `dotnet run -c Release --project tests/league/LeagueProof.csproj` runs all of them in a few seconds and
    reports every failure; add `-- --<name>-only` for one (several names are allowed). A proof that crashes prints its stack.
- League tools: `python -I -B -m unittest discover -s tests/league-tools -p "test_*.py"`.
- The numbers a commit records (proofs, definitions, tool tests, the gauge's three): `python -I -B tools/league/numbers.py --gauge` prints them; none is copied by hand. On macOS run it with `COPYFILE_DISABLE=1` exported: numbers.py starts its own container.sh calls (a prefix on your call does not reach them), and bsdtar without it writes `._` companions for files with extended attributes into the sync — the volume build then fails on `._X.cs` (CS2015); delete them inside the container (`find /cache/tree-* -name "._*" -delete`) and rerun.
- Simulator: `dotnet run -c Release --project sim/league/LeagueSim.csproj` plays 20 Boarlock mirror games; the options are
    listed at the top of `sim/league/Program.cs`, the interface is in the tracker's section 6.
- Trainer: `python -I -B tools/train_league.py fit|evaluate|parity|winloss …` (`tools/league/train`) reads sample files only and
    never touches the engine. It needs torch, onnx and onnxruntime, which are in a virtual environment under `private/`
    (never committed) and not in the system Python; its tests are part of the league tools' tests and skip what the Python
    they run in lacks. Sample files are written by a simulator run without `--fast`, so that they land under `private/`.
- No SDK on the host: build and run in the container. The root `Dockerfile` builds `solostone-dev`; the run lines are in
  the tracker's 常用命令 table. `bash tools/league/container.sh '<command>'` runs a command in `solostone-dev` with the
  whole repository mounted read-write, so builds, proofs and generated files land on this tree; `--fast` syncs the tree into the container's Linux volume first (3 s) and runs there, which builds, proofs, the simulator and the gauge use (a rebuild with one card's proof is one call of about 20 s); `--head` runs the committed HEAD instead, `--with <file>` adding files of the tree; it takes a lock, one at a
  time. On the macOS host prefix the call with `COPYFILE_DISABLE=1` (the host tar otherwise carries `._*` AppleDouble
  entries into the tree; a stale one once shadowed a real file with truncated content).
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
  How to write one is in the tracker's section 5. A behaviour that belongs to the Wild league registers in
  `Sets/League/LeagueCards.cs`, or, for a card written from 2026-12-12 on, in a file of its own: `Sets/League/<ID>.cs`
  with `[LeagueCard("ID", dbfId, Version = "<fp>", Corrected = …)]` on `static void Configure(Card)`, and its proof in
  `tests/league/Cards/<ID>.cs` (`card-<ID>`). `Version` is the row's `fp`; `league-versions` lists the files whose
  fingerprint is stale. A corrected card (one in `wild-patch.json`) sets `Corrected = true`.
- From 2026-12-14 (the owner's rule) a change to an existing card's behaviour is made on the card in the standard form:
  its own file with `[LeagueCard("ID", dbfId, Version = "<fp>", Corrected = ...)]` and its own proof
  `tests/league/Cards/<ID>.cs`. An old registration (`LeagueCards.cs`, a multi-card class file, an upstream
  `*CardsGen.cs`) is not patched in place. An engine-level fault is fixed in `Actions/<Mechanic>Rules.cs` with a proof
  and no card file changes. The split of the fingerprint into a behaviour one and a numbers one is decided (tracker
  section 9) and not built.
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
  engine's base file with the card table's values gets no row, so there is no fingerprint to pin: it cannot carry `[LeagueCard]`
  (`Version` is required; `league-versions` reports "no definition row"); its file holds the class and `Configure` without the
  attribute and one `register(...)` line goes into `LeagueCards.cs`. Check: `card-ULD_208`, `card-ULD_177`.
- A decision Battlecry's run that leaves a choice open (a cast spell with a plain Discover) holds the next runs until it is answered
  (`DecisionBattlecry.WaitsForChoice`). Check: `decision-play-wait`.
- A counter is `Actions/CounterRules.cs`: an effect arms a card in play (`CounterRules.Arm(holder, CardType)`), a Secret is one by
  declaration (`card.Counters`), and `PlayCard` judges each play: a minion before it enters play, a spell after the play's own triggers.
  Of several, the holder that entered play first goes off; a Secret that must know beforehand whether it is that one asks
  `CounterRules.First`. A card that leaves the game goes through `Generic.LeaveTheGame`. Check: `counter`, `card-AV_113`.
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
  count of named ids at 1452: a new site fails it; a cleanup lowers the number and says so in the commit. The classification
  is in the tracker's G list.

## Pitfalls

Every line here was paid for once. [docs/PITFALLS.md](docs/PITFALLS.md) has the full list with the evidence; read the section
that covers your task before you start. Step on something new: add it there in the same turn and say so in your report.

- Every card gets an assertion of its own in its proof. Being in the batch array, or sharing a path another card pins, is
  not a test.
- Move, swap, transform and choose through the engine's own paths (`SwapRules`, `Generic.*`). A hand-written transfer
  activates triggers twice and crashes on cards that have them.
- "This turn", "next turn", "next spell" cover every source: casts from outside the hand, minions that arrive later, an
  opponent's extra turns. A turn number is not a duration.
- Transform by the current cost, not the printed one. An effect the text ties to a battlecry must end when the minion
  enters without one.
- A card you cannot finish is reported by count with the reason and the missing IDs. An approximation is a `// 近似：`
  comment and a line in the report. Never drop a card quietly.
- Card work stays in `Sets/League/` and the card's proof. A card that needs a new engine-level mechanic is reported as
  blocked, not built on the side: a mechanic goes through the tracker's E list (design first for the owner, then the
  engine in one `Actions/<Mechanic>Rules.cs` with the rule's source in its comment, then the cards, each with a proof).
- Batch commits all touch `LeagueCards.cs`, `tokens.txt`, `wild.json`, `LeagueFactsProof.cs` and the tracker: union the
  registrations and tokens, regenerate the facts, and the card count is the sum. Commit the regenerated `wild.json`
  before pushing.
- One build at a time. `dev-sync: waiting for another dev.sh call` is normal: wait for the notification, do not start a
  second one. Compile once after writing the batch, `| tail -n 30` long output, find with `grep -n` then read line ranges.
- An agent that waited for the container lock with background until-loops is woken again by every stale loop notification
  after it has finished, at about 250k tokens a wake (2026-12-13, the Seek Guidance agent, four wakes): stop it once its
  final report is in, and tell an agent in its brief to end its own background waits before it reports.
- A scratch file never goes under `tests/league/` while another session may build the same tree (the project compiles every
  `.cs` under it): keep it in `private/` and build it from a `git archive HEAD` snapshot unpacked in the container's cache
  volume. Before touching the tree, read `git status --short` and `ps -ef | grep container.sh` for work that is not this
  session's. Evidence: 2026-12-12, `docs/PITFALLS.md`, "Building and proving on this machine".
- One card has one owner. Cards are handed out by card ID and a card is registered exactly once: before writing one, check
  that its ID is not registered on `origin/main` (`git grep -n -F '"<ID>"' origin/main -- engine/SabberStoneCore/src/CardSets/Client/Sets`);
  a taken card is skipped and reported. A second registration of its number stops the whole card table from loading.
- A spell that must have a target is never cast without one. A cast from outside the hand that prefers some targets
  (`LeagueMageCasts.Cast`) chooses among the card's legal targets when none of the preferred ones fits, and lets the engine
  fizzle it when there is none; a cast with a null target reaches tasks that read it and throws. Prove the recast of a
  minion-only spell on an empty enemy board. A spell carved into a minion and cast when the minion is played is cast only at
  a target it accepts; with none the cast does not happen (Battlecry: "If no suitable target is available, the Battlecry simply
  will not occur."). Check: `card-MEND_046`.
- A temporary card is marked before it enters the hand (`TemporaryRules.Make` first, then `Generic.AddHandPhase`): with a
  full hand the card is burnt on its way in and cannot be marked afterwards. Prove it with a full hand while the
  choice is pending.
- A direct `Generic.SummonBlock` does not check for a full board and throws `ZoneException` on one: stop at
  `BoardZone.IsFull` and summon as many as fit (`SummonTask` does this itself). Prove the card with six and with
  seven minions up.
- A Deathrattle that summons: the engine takes the dying minion off the board before its Deathrattle (`Game.GraveYard`), as the real
  game does, so on a full board the slot it left is free; `new SummonTask("<token>", SummonSide.DEATHRATTLE)` puts the token where it
  died (`SummonSide.DEFAULT` puts it on the right). Wrap it in `ComplexTask.Conditional(new SelfCondition(p => p.Controller != null
  && !p.Controller.BoardZone.IsFull), …)`: a Deathrattle triggered on a living minion (N'Zoth's Mastery) with a full board then
  summons nothing and leaks no STOP. A chain built with `ComplexTask.Create` swallows a member's STOP (a random pick with no
  candidate); a bare task as the DeathrattleTask does not. Prove the position, six and seven minions up, and the trigger on a living
  minion. Check: `card-BAR_072`, `card-DMF_533`, `card-REV_251`.
- A drawn card is not always in the hand afterwards: with a full hand it is burnt, a "cast when drawn" card has left
  it. Check `drawn.Zone == controller.HandZone` before moving a drawn card on (Magatha, JAM_036). Prove it with a full
  hand.
- A minion's per-game state (a Titan's used abilities) is a tag on the entity: `Minion.Reset` and `Generic.ChangeEntity`
  clear it, the three board-copy sites carry it over, a resurrect is a new entity. An action offered instead of an attack
  spends the attack budget (`NumAttacksThisTurn`/`CombatRules.AttackLimit`, then `IsExhausted`), and its offering must not
  check exhaustion or the entry turn breaks. Check: `titan`.
- An enchantment grants Taunt with `EffectOperator.SET` (an `ADD` tag write never reaches `HasTaunt`), and with History
  off a plain stat enchant creates no entity: state a card must read back goes in a tag, not `AppliedEnchantments`.
  Check: `titan`.
- A proof's by-hand trigger listener is armed on a detached `Entity.FromCard` owner, never on a board minion (zone removal
  deactivates it and throws), and setting `ActivatedTrigger` alone already activates it. Check: `titan`.
- A card returned to a hand from a graveyard must still be the card that left (in the graveyard, never in play), and it is
  returned once: Felsoul Jailer's Deathrattle handed back a minion that had been returned, played and killed, and it came in
  at -1 Health. An ongoing effect on a hand card is not always the card's own aura (Bolvar Fordragon's `OngoingEnchant`): open
  `Power?.Aura` only, as `SwapRules.ExchangeHandCards` does. Check: `card-CS3_003`, `league-base-cards`.
- A reproduction names the exact card the failing action named: `CS2_009` in the engine's base file is not `CORE_CS2_009`
  (Core 2026, a `CustomTask`), and a proof with the first passed without the fix. A proof's recipe key registers once (a second
  `new SuspendableTask(key, …)` throws `Duplicate effect recipe`), and a `DiscoverThenContinueTask` with offers leaves the pick
  on the stack (`stack.Playables.Last()`). A proof of several scenarios runs each in a game of its own and reports every failure
  at once (`LeagueDruidProof`). Check: `card-MEND_046`, `turn-trigger-batch`.
- `DeckList.Cards` is dbfId-ascending and `Shuffled = false` keeps it: a recorded game reaches a chosen card only if it
  sorts first (start it in the opening hand), and a meta smoke deck with a hero card crashes when its new hero power is
  unimplemented. Check: `titan`.
- A quoted rule counts only after it was read on the page. E12a's `TitanRules` cited a sentence that is not on the wiki's Titan
  page and says the opposite (the page: a Titan prevented from attacking can't use its abilities), and the code followed the quote.
  Download the page once (`curl` with a browser User-Agent gets wiki.gg; `WebFetch`'s model rewrites sentences) and check every
  quotation in a rule comment, yours or a sub-agent's, against its text: read its Notes too, not the lead alone, and search the
  quotation in the page (lower case, letters and digits only; 3 of 36 were off on 2026-12-13). Check: `titan`, "PreventedFromAttacking".
- A policy needs an idle guard: a card that can be replayed and changes nothing visible (a 0-cost "Repeatable this
  turn" spell with nothing to hit) is played until the turn's action cap. The greedy policy drops such a card for the
  rest of the turn.
- The idle guard does not catch a card that comes back to the hand and changes its target each time (Infinite Banana
  `TIME_042t`): the greedy policy plays such a card at most `GreedyPolicy.RepeatablePlays` times a turn. It neither reads a
  card's text nor chooses a target (the one listed first wins), so a 0-cost Banana went to the opponent's minion while its
  player had seven of its own: open, the owner's call (tracker section 9). Check: `league-selfplay`.
- A stall names its action: the `Runner` stops after thirty identical actions in a row and says which. An attack the
  engine lists but that changes nothing, or a minion at zero health that the engine does not treat as dead, is the
  card's fault: fix it in `Sets/League/` and pin it with a direct scenario. Do not bisect the smoke deck, and do not
  change the policy or the engine.
- The invariant the `Runner` checks after each step accepts two kinds of wait for a minion at zero health that is flagged
  to be destroyed: an effect suspended in `Resolution`, and an open choice (`Controller.Choice`). Frost Strike `RLK_025`
  opens its discover before the death cleanup (retail order), so the dead minion stays on the board until the answer. Before
  changing a card for "keeps … on the board at 0 health", print the target's `ToBeDestroyed` and the pending offers. Check:
  `runner-invariant`.
- Never call `PlayerTask.ToString()` after the action was processed: it throws once the source has left its zone.
  Describe an action before it runs.
- A deck list with a deck-building card carries the sideboard the meta file records (`DeckList.Sideboards`); without
  it the engine refuses to build the game.
- A smoke game is not a regression test: its random pools change whenever unrelated cards join the league table, so the same
  seed plays a different game after the next merge. A path that failed once is pinned by a direct scenario in the proof.
- A direct scenario that counts what a random pool produced is pool-dependent too (Gorgonzormu's cheese counted five
  2-cost minions after the next merge, because the pool then dealt Khadgar first). Fill the board until exactly as many
  slots remain as the card fills, and assert the count and the property of what came in.
- The coverage gauge (`tools/league/coverage/cardcov`) plays games: one run was killed by the container's 25-minute cap (exit
  code 124) and produced nothing. It answers "how many deck lists load", not "which cards have behaviour"; a tool that needs the
  latter asks the registry in the engine's own process.
- Save tokens with the ctx MCP, and only in JavaScript. For anything longer than a few lines, before Bash or Read, use
  `mcp__context-compress__execute` with `language: "javascript"` and print only what you need: `fs` to read a file,
  `child_process.execFileSync("git", …)` for git, Git's `bash.exe` and the `dev.sh` wrapper (with `cwd` inside the repository) for
  a build or a proof. Pass `intent` when the output may be long: you get section titles, then `search` for `FAIL`, `error` or `PASS`.
  Its shell and python languages, `batch_execute`, `execute_file` and `index` fail on this host.
- Find code with `codebase-search`: `search_codebases` with `language: "csharp"` and no `codebaseName` returns the file and
  line range only; read those lines with the ctx MCP (`fs`, print the range). Do not use `get_chunk_content`: it does not see
  the indexes of `tests/league` and `engine/SabberStoneCore/src` (added after the MCP server started), and an engine path is
  relative to `engine/SabberStoneCore/src`. Ignore a result whose path is not in this repository (the `plugin` index is of
  deleted code). Without the language filter a search also reaches `hs_game_bot`, whose index holds real match logs. A miss
  means "not indexed": fall back to the ctx MCP and say so once.
- `[LeagueCard]` goes on the `Configure` method, not the class (CS0592); its named arguments must be public read-write
  properties (CS0617).
- A tag's number is not its position: `HEALTH` is 45 and `COST` is 48. Troubled Mechanic (`GDB_463`) is 2 mana 2/1.
- An effect-cast spell raises no "after you cast" event and no Spellburst. A Spellburst minion that dies during its spell
  does not fire; one an after-cast Secret kills does; a Counterspelled spell neither fires it nor uses it up. No such
  Secret is implemented, so a proof builds that listener by hand.
- `git stash` without `-u` keeps modified files but leaves new ones out of the stash. Park work with `-u` or with a patch.
- A keyword decided when the card is played (Finale, Manathirst, Quickdraw) is judged in `Actions/KeywordRules.cs` only, and its
  targeting follows it: `KeywordRules.ManathirstTarget(card, n)` or `KeywordRules.QuickdrawReplacesTarget(card)` with
  `REQ_TARGET_IF_AVAILABLE`. `Card.TargetingAvailabilityPredicate` sees the controller only; a condition on the card itself goes on
  `Card.SourceTargetingAvailabilityPredicate`.
- A discover pool is only as large as the cards that have a behaviour: Stick Up (`WW_411`) finds one card today, and nothing reports a
  small pool (`OfflinePoolAdmission` has no caller here). Print the pool in the card's proof and name a thin one in the tracker.
- A ready-made `DiscoverType` is not the same effect: `LEGENDARY_MINIONS` discovers with `ChoiceAction.SUMMON` (Zarog's Crown). A "Discover
  a X" whose pick lands in the hand uses the criteria constructor with `ChoiceAction.HAND`. Check a type's choice action before reaching for it.
- `SetHand` does not run an aura update: after a proof rearranges the hand, settle the auras once (`DeathProcessingAndAuraUpdate`) before
  reading costs — a drawn card keeps its printed cost until the next aura update too.
- A Titan ability's targets are `Controller.GetTargets(ability)` plus the card's `SourceTargetingPredicate(titan, target)`, applied where
  the abilities are listed. `REQ_NONSELF_TARGET` on a `[LeagueCard]` only says the card needs a target; it never excludes the source.
  "Another minion" and "non-Titan minion" each write that predicate (`Sets/League/TTN_800.cs`, `TTN_429.cs`). Check: `titan`.
- A printed number is read before it is written down: the number of choices a discover offers is not the size of its pool (E12b
  reported Aman's Legendary pool as 3; it is 493), and a comment's tag list is copied from the definition row, not from memory.
- An interrupted `tools/league/container.sh` run can leave `.git/solostone-container.lock` behind without a `pid` file, and every later
  call then waited 25 minutes for a lock nobody held (2026-12-12). The script now reclaims a lock directory that is empty and 30 seconds
  old; if a container command still waits, read that directory before removing it.
- A build or a proof run does not fit in one ctx call: measured on 2026-12-13, `mcp__context-compress__execute` stops after 30 seconds
  whatever `timeout` it is given. Start those as a background command and read its output when it finishes. With `container.sh --fast` one rebuild with one card's proof fits a call (about 20 s); the full suite (about 28 s) stays one.
- A host script that starts `tools/league/container.sh` finds Git's bash itself (`numbers.git_bash`): the `bash` Windows resolves from Python is the WSL one, which has no docker. Check: `test_numbers.py`.
- `container.sh --fast` touches only the tree's own files that changed: a `find` over the whole volume directory stamps `bin/` and `obj/`
  from the last build with the same timestamp as the changed sources, MSBuild skips the compile and the runner reports
  `no league proof is named card-<ID>` after seven seconds. A container call that prints nothing with exit code 0 stopped in the sync
  (`set -euo pipefail`): begin a test of the sync with `echo reached`. Check: the `--fast` block of `tools/league/container.sh`.
- A control build (the fix swapped out to show that a proof fails) edits the container's copy, which never reaches the tree, and
  the tree's file is then not newer than the last sync: `touch` it on the host, or the next `--fast` skips its compile and the dll
  stays in the control state. Swap back with the same replacement, counted on what the first swap made; never `git checkout` a
  file with uncommitted work. A statement commented out after an unbraced `if`, a `;` or `if (false)` does not compile under
  warnings-as-errors (CS1023, CS0642, CS0162): keep the statement (`_ = x;`) or invert the condition. A control swaps out
  everything the fix changed (half a fix leaves the proof passing), and names a text that occurs once.
- A stopped background `container.sh` or `matrix.sh` run goes on orphaned with the lock held, and nothing reports when it ends:
  let a run finish, or wait until its `container.sh` process has gone before another is started.
- A multi-class card answers `Class == INVALID` and carries `MULTIPLE_CLASSES` (476; the StarCraft cards have no `CLASS` tag): assert the
  tag value, and ask `CardClassRules.IsAllowedInDeck(card, class)` wherever "is a X card" is a property, over pool output too. The live
  Death Knight pool holds every card a Death Knight deck may run, Zerg cards included. `EffectContext.Controller` is internal: a task
  that needs it is a `CustomTask` that builds its own context. Check: `card-SC_010`, `league-facts`, `league-mage`.
- A proof reads `Power.Aura` through `IAura`: `Type` and `EnchantmentCard` are on `Aura`, so cast first. Four CS1061 in a card proof
  stopped the E13 build.
- A summoned minion gets its own stats before the summon, not after it: a 0/0 in play is dead to any death settlement a summon trigger
  runs (`StarshipRules.Launch`). Check: `starship`.
- `CustomTask` takes a void lambda only; a minion's battlecry is `PowerTask` (`Power` has no `BattlecryTask`).
- A proof needs a source to deal damage or give armour (`TakeDamage(null, n)` throws, `ArmorTask` without a source does nothing): use
  `tests/league/MechanicProof.cs` (`Damage`, `Armor`, `Mana` before every play that needs an amount, `Answer`, `PendingOptions`, which
  skips the always-present options decision). Look a classic card's ID up before using it as a dummy: `CS2_120` is River Crocolisk, a Beast, and `EX1_295` is Ice Block (Brann Bronzebeard is `LOE_077`).
- The greedy policy does not forge and rarely corrupts in smoke games: pin such a mechanic with direct scenarios, and read a smoke game
  only as "the games finish".

- A composed minion has more than one home: the Zombeast template was named by hand in four places. A new composition joins
  `GeneratedDefinitionRules.SplitsAuras` (read by `MultiAura` and `Playable.ResetCost`); with a site missed, playing it with a hand
  cost aura crashes in `AdaptiveCostEffect.Update`.
- A stat enchantment uses the typed effect (`ATK.Effect(EffectOperator.MUL, 2)`, `Effects.Attack_N(1)`); `new Effect(GameTag.ATK, ...)`
  writes the tag and the minion's Attack never reads it.
- "Has a behaviour" is asked in the engine's own process: old cards live in the engine's base file with upstream behaviours, so a
  script over the league facts called 85 of 87 bands unplayable where the engine lacks 4 picks.
- A Hero Power that carries a trigger removes it when it is replaced: `Zone.Remove` removes an entity's trigger, the setaside zone
  it moves to does not, so a replaced power keeps firing. Its task checks `c.Hero.HeroPower == s`. Count the powers a turn end
  creates. Check: `swapping-hero-power`.
- A `$` number in a hero power's text is Hero Power Damage, and a split adds it once to the total: a hit sent through `DamageTask`
  adds it to every hit. Check: `card-SC_004`.
- A proof over the league card registry passes alone with nothing checked: the registry is built the first time the card table is
  loaded. Build it and check the count first, and read the number in the PASS line. Check: `league-versions`.
- The power in the Hero Power slot is offered with id 0, so its task has no `Source`: find it by type and target and read
  `task.Source ?? task.Controller.Hero.HeroPower`. Check: `card-WW_0700`.
- The coverage gauge skips Zilliax's cosmetic pieces (`TOY_330t5` to `TOY_330t12`, `DeckbuildingRules.IsZilliaxArt`): they never
  enter a game. A count of cards without behaviour comes from the gauge, not from adding up batch reports (44 reported, 38 measured).
- `SetHand` moves the dealt cards to the deck's bottom: read the top card from `DeckZone` after arranging and assert on entity ids.
  Check: `card-SCH_259`.
- A proof arms a player only inside that player's turn. Check: `card-SCH_259`.
- The start of a turn waits for a choice and resumes from the stage it stopped in (`Game.TurnStartWaiting`); a start-of-turn choice is
  a suspendable recipe in the trigger. No card poses a choice in an objective's tick, so that stage is reached by hand only.
  Check: `turn-start-choice`.
- A crash in a smoke game names its turn, step, action and the top engine frames. When the shared tree does not compile (another
  session's work), build a snapshot: `git archive HEAD` unpacked under `/cache/<name>` in the container with a tar of your own changed
  files over it. Anchor an inserted line on a whole statement, never on a `if` line, and read the site back. Check: `game-counters`.
- "The first one" is the order of play: order holders by `OrderOfPlay` (stamped when a minion enters the board, a Secret its zone),
  never by board position. A smoke expectation over plays lists every way the play can end (an Okani mirror counters its own Okani:
  no Battlecry, no choice). Check: `counter`, `card-TSC_032`.
- A cost bound is clamped at the exits of the cost, never on the hidden cost (the cap and the floor are mirrors; read
  `CostManager` before building a cost rule). A card's patch list is read from its page to the end: the last entry is the
  version to build. Check: `cost-floor`.
- A phrase of a card's text is matched after its whitespace is collapsed; a gain is checked against the cap at that moment; the power
  in the slot after a hero card is asserted as "not the previous one" unless the card pins it. Check: `card-AV_205`, `mana-cap`.
- The client keeps only its last six sessions of `Power.log` (2026-12-13: the five sessions of the 12-10 trial were gone and only
  their 8 records were left). A record holds no deck list and none of the opponent's unrevealed cards, so after playing run
  `tools/league/replay_store.py update private/replay-store --logs <the Logs directory>`; the store is local and never committed.
- A log's players are not always numbered 1 and 2 (2026-12-12: local 1, opponent 3, no game type, 12 `GAME_RESET` blocks). Such a
  game makes no record (`player_numbers_not_1_and_2`): the replayer knows seats 1 and 2 only.
- A replay reports one record's first mismatch and stops (19 records: 177 of 1092 steps compared). One record gives one finding;
  read it, fix it, run again. Keep each run with `--replay-report` and `replay_store.py index`, never by re-reading output.
- A deck-top list moved a deck-bottom option (2026-12-11 game: offers `[WW_441, UNG_830, MIS_027]`, the fuel drew the other
  `UNG_830`; deck 22 against 21). The choice step reserves the bottom segment first. Check: `league-replay`, "BottomOffersStayPut".
- Skin heroes and skin Hero Powers answer `missing` / `no-behaviour` under `--cards`; the replayer swaps them for the base hero, so
  they are not gaps. Count collectible cards only.
- A record with a sideboard card (`ETC_080`, Zilliax) used to make the replay throw `Missing sideboard selections`; fixed
  2026-12-16: the replayer attaches a default sideboard that passes `Validate` (`DefaultSideboards`, Zilliax's first two
  modules, the band filled from the card table with cards the main deck does not hold); the record's real selection stays
  unknown, so a pick from the band still reports as its own mismatch. Check: `game-2026_12_10_09_03_57-07` walks all 161 steps.
- One player has two names in a `Power.log` (the `PlayerName=` display name and the battletag): mask every name hslog
  registers for the player (`replay_from_log.PlayerNames`), and prove a trimmed log by rebuilding the record from it.
- `--replay-continue` resets the visible state to the record after each divergence, so each line of its report is that
  step's own; weapons do not survive the reset and a rebuilt hand loses its cost enchantments (2026-12-13). Lines naming
  only `weapon` / `hero.atk`, or only `costs` all by one amount, are the replayer's, not a card's.
- A play whose target is a card of the player's own hand (`CATA_490`) is not a play target in the engine: the engine asks
  by a choice after the play. The replayer answers it with the record's target; a play-time hand target is a mechanic for
  the E list, not a card gap.
- Another session's half-finished engine edits break every build of the shared tree: measure from a private snapshot
  (`git archive HEAD` unpacked in the container's `/cache`, own files copied over) before believing a proof failure.
  `container.sh --head --with <file>` does it in one call: name only your own files (the proof project depends on `sim/league`, so a
  half-edited file there breaks the proofs too), and `numbers.py` runs `--fast`, so on such a tree run its proof and gauge commands
  by hand on the same snapshot (2026-12-14).
- Another session can move `HEAD` in the shared working tree while your unit is uncommitted (2026-12-13: nine commits, the
  uncommitted edits carried over): read `git log -1` before a count or a number is written down, and take the last ones after
  your last merge (E22 was taken by the other session while this one planned to use it). `git apply --3way --stat` applies
  nothing: `--stat` only prints the diffstat; and `git apply --3way` prints `Applied … cleanly` for every file it could apply
  and then, when one file of the same patch fails, applies none of them: read `git status --short` for the files the patch
  names after every call, and `--exclude` the files already edited by hand.
- A reading that keeps the engine's old behaviour against the card's text or a quoted rule is a bug to fix, not a reading
  to record (2026-12-13: `DamageTakenThisTurn` was cleared for one hero only; a damage redirector bypassed the cap where the
  rulebook says the cap goes first). Prove the cross-turn and the combination cases. Check: `card-GDB_125`, `damage-cap`.
- A flag declared on a card definition is not an aura to Silence: a declaration that stands for one asks `IsSilenced` where
  it is read. Check: `card-MAW_032`.
- `LeagueCardsProof.NewGame` deals the same game every time (its seed is fixed): a proof that needs a different random result
  builds its own `GameConfig` with a seed. Check: `potion-craft`.
- In a ctx JavaScript call `String.raw` keeps the tool's `\uXXXX` escapes as literal text: write file content with plain
  template literals and search the file for `\u` escapes afterwards.
- An ability is proved on the targets the owner's own games use, among them the one that dies to its own effect: Mastery of
  N'Zoth on Explosive Sheep is three blasts in the owner's log and two in the engine, so the loop that equips the Sword
  stops after one cycle (until 2026-12-13). Check: `league-boarlock-sword-loop`.
- A greedy-vs-greedy matrix is not deck strength (Boarlock reads 1.4 against Pirate Warrior where the ladder reads 71 for
  the class): four of the seven fully simulatable archetypes are combo decks and the greedy policy keeps no piece. Each
  archetype needs a policy that can assemble its own line; a matchup table stands beside HSMonk's page for the archetype,
  and a guide is dated and read on its own page before it is cited.
- In a Power.log an Old God's activation is a PLAY block on the Old God with a `SubOption` index that shifts after each
  use: read the ability from the blocks it triggers, and the turn from `TAG_CHANGE Entity=GameEntity tag=TURN`. A record's
  step holds the state before its action.
- The container lock is taken in the main repository's git dir (`--git-common-dir`): inside a worktree `--absolute-git-dir`
  answers its own directory, and two worktrees built at once. *Rule:* when an option written a minute ago is refused, compare the
  mtimes of the source and of the dll before reading the code again (a `--fast` sync once gave both one timestamp).
- A doubled Battlecry that hangs a trigger on the hero must hang an ancillary one. Check: `league-deathknight`.
- Death is 0 or less Health, not "was damaged": `DeathCreationRules.MarkWounded` runs at the start of `GraveYard`. Check:
  `league-base-cards`.
- A resurrect passes the definition the dead entity carried (`EffectContext.Summon(Card)`), never the id, and an effect that
  draws chosen cards draws entities (`Generic.DrawFromDeck`), not deck positions. Check: `league-base-cards`.
- A countered minion raises no "played" event and cancels its validation (`Trigger.CancelValidation`); `Options()` lists only
  plays the engine accepts. To see why a listed play is refused, print at each `return false` of `PlayCardBlock`,
  `Game.Process` and `CommitPayment`. Check: `counter`.
- A turn's triggers are a batch that waits: a trigger that leaves a decision pending holds the queued tasks and the later
  triggers, and with them the rest of the turn, at a turn's start and at its end (`Game.ProcessBatch`, `GameEventBus.RaiseBatch`,
  `Game.ResumeHeld`; `Actions/TurnStartChoiceRules`). A resume runs after an answer only (`ChooseTask`), and a task of a batch
  runs alone, since one can call `game.ProcessTasks()` itself. A copy maps the event's sender with `Game.CopyOf`: a controller
  is not in `IdEntityDic`. Check: `turn-trigger-batch`, `turn-start-choice`.
- A policy that loops needs a stop rule that holds when the loop makes no progress: the Boarlock line's cycle is bounded by
  boar deaths, and in games where no boar had died it spun to the 300-action cap (404 of 4,100 games). Count a turn's
  cycles and stop at two when nothing died, and take the Old God's activation out of the greedy fallback, which played what
  the line policy had declined. Check: `league-boarlock-line-policy`.
- The seed is not the first player: `GameSpec(deck1, deck2, seed, first)`. A proof that passed the seed as the first player
  crashed in `StartGame` on a line that pointed elsewhere (Release). `Runner.NewGame` refuses anything but 1 and 2; a proof
  uses `seed % 2 + 1`. Check: `league-neural-policy`.
- ONNX Runtime's .NET tensors: `Tensor<T>.Create` and the `(T[], bool, params int[])` constructor do not exist;
  `new DenseTensor<T>(array, new[] { 1, rows }, false)` is row-major (the last argument false), and the run's outputs are an
  `IDisposableReadOnlyList` (a `using var`). Check: `league-neural-policy`.
- A CHOOSE row carries the picked option in `Card` and the card that asked in `Card2`; the other way round a model cannot
  tell a Mastery target from a Discover pick. The proof builds an observation by hand and reads every row back. Check:
  `league-observation`.
- `--vs` names a deck that must also be in `--matrix`: with the anchor left out the matrix has no pair and reports nothing
  wrong.
- The replay-to-sample converter samples only the replayer's adopted path: the retry walks (`TryRetry`/`TryForcedSummon`/`TryDeckOuts`) collect their decisions and fire them only when that walk is adopted, each carrying a clone taken at the decision point; the answer must come from the same legal list the observation was built from (option tasks are regenerated by every `Runner.Legal`); the record's keep list has no coin, so a keep match that ties between with-coin and without takes the larger. Check: `league-replay-samples`.
- A sample file holds each decision's 48-byte head and then its rows, decision by decision. A reader that takes all the
  heads first passes a file written by hand from the same misunderstanding and fails on the simulator's: read a real file
  and check that its games end at the file's last byte (`samples.read`). Check: `test_train.py`.
- The answer in a sample is the index inside the action rows, not the row of the input: a loss or an argmax over whole rows
  compares an index with a row offset. `Batch.start` carries where the action rows begin. Check: `test_train.py`.
- `import onnxruntime` crashes in a Python whose own folder carries an old `MSVCP140.dll` (anaconda's is 14.27): the System32
  one is loaded by full path before torch is imported (`tools/league/train/vc_runtime.py`). After torch it is too late; the
  old one is already in the process. Check: `test_train.py` on this host.
- `torch.onnx.export` takes a tuple of inputs, not a generator, and has its `dynamo` argument only in newer torch: `export`
  passes it when the signature has it.
- A host command piped into `tail` hides a crash: `python … | tail` printed nothing for a segmentation fault. Write to a log
  and read `${PIPESTATUS[0]}`.
- A clone of a looping policy has no "stop". The line policy's stop rule reads a count of a turn's cycles that the
  observation does not carry, so the same position was labelled "go" and "stop": the first generation stalled in 401 of
  4,100 games (a turn over 300 actions, all in N'Zoth's loop). `NeuralPolicy.RepeatLimit` (24 of one action a turn) takes
  the action away instead. What a stop rule reads goes into the observation, or the guard stays. Check:
  `league-neural-policy` (`RepeatGuard`).
- A seed is one shuffle of each deck: 25 seeds against 205 opponents are 5,125 games and 25 opening orders of the
  Boarlock deck. Every n-th game held out is a handful of shuffles (5 of 25 reached the Sword in 5% of the games, the rest
  in 17%): read line statistics over all the games and say which seeds a number comes from.
- A plain battlecry that opens a choice holds the play's tail until the answer (`Actions/PlayTailRules.cs`): a decision
  battlecry and a spell already had that gate, `LeagueChoices.PickExisting` from a plain one did not, and the after-play
  triggers ran a recipe over the open choice ("Cannot start a suspendable effect over an existing choice", which now
  names the recipe and both choices; a crash report also prints what is pending). Check: `play-tail-choice`.
- Destroying Mana Crystals takes the spent part down with them and `UsedMana` has a floor of 0
  (`Generic.ChangeManaCrystal`): Living Mana at 6 crystals with 5 spent recorded -1 and gave one phantom Mana.
  Check: `living-mana`.
- A stall where both minions keep coming back is the policy's, not the card's: read the card page's patch list before a
  card is changed for a stall (Masked Reveler 26.4.0.175913, "not this minion"), print the pool the Deathrattle draws
  from, and give the policy the stop rule (`GreedyPolicy`: a shape of this turn seen again drops the last action). The
  card table's Reveler is 6 mana 4/4; the loop runs on its 2/2 copies. Check: `league-selfplay`.
- `container.sh --head --with <a tracked file>` listed the file twice, and the next run's cleanup deleted it from the
  volume ("The name 'X' does not exist" on a HEAD snapshot): the two lists are deduplicated before `comm`.
- The recorder's "a summon-when-drawn card that left the deck is a draw" rule caught an Imp that Fracking destroyed: an
  offer leaves the deck from the bottom segment and is tagged `bottom`. Check: `league-replay`.
- A proof that fails at one check may never reach its later ones: `league-replay`'s continue-mode checks were written
  against one recorded game and held only until a policy change gave the game another path. Every step compared is now
  clean, reported or redone (`ReplayReport.RedoneSteps`); the unknown-card check skips a step that draws, because
  continue mode cannot rebuild the hand after it (open, the owner's call).
- The local replay store archives every client session's raw Power.log under `raw-logs/` (`replay_store.py update`
  does it automatically; the owner's rule: all local game logs are kept as training material). Names are allowed only
  inside raw-logs/; the store tests enforce that.
- Replay completeness lives in the replayer: hidden draws get candidate plants, `deck_out` cards are planted back at
  the deck's bottom, the local hand is aligned to the record before every compare (`AlignLocalHand`,
  `AlignHandCosts`). The remaining per-game divergence lines are the report's, not a card's, when they name cards the
  engine does not have or machinery still unmapped (Old God activations from real logs).
- When every docker call hangs after a reboot, Docker Desktop is up without its socket: end `Docker Desktop.exe` and
  `com.docker.backend.exe`, `wsl --shutdown`, start it again, and remove the lock directory the stopped run left.
- While another session has half-written cards in the shared tree the suite does not build there and `numbers.py`
  reports `league proofs MISSING`: run the suite and the gauge by hand on `container.sh --head --with <your own files>`
  and commit only your own files.
- 衍生物的 dbfId 只从卡表读（`cards.en.json` 的 dbfId、生成后 wild.json 行的 `dbf`）：号猜错了整张卡表加载不了
  （`Effect module identity mismatch`，全红）。Check: `card-YOP_004`。
- 「每当本随从攻击时」的被打目标走 `AfterAttackRules.Register`（见 Cards 一节）；离线池的清单只收可收集且已实现的卡，
  固定衍生池直接随机取（`game.Random` + `OnRandomHappened`），不登记 OfflinePool。Check: `card-YOP_004`。
- 快照的 `Materialize()` 只有数值没有 Power，行为按 dbf 回注册表拿（`Cards.FromAssetId`）；复生是 1 点血回来；
  Choose One 的打出每个选项一条打法（`Finds`），不是打出后再 Answer；proof 的 `Mana` 封顶 10。Check:
  `card-GDB_131`, `card-RLK_592`, `card-YOP_004`, `card-TOY_524`.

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
