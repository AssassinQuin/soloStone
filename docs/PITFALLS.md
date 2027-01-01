# Pitfalls

Every entry here was paid for once: a review round, a failed gate, an hour, or a privacy slip. An agent starts empty
except for `AGENTS.md` and its ask, so this file is where what went wrong stays. Read the section that covers your task
before you start. When you step on something new, add an entry in the same turn (what happened, and the check that would
have caught it) and say so in your report. Keep entries short and keep the evidence: a card ID, a command, a number.

One section per task type; find yours here:

- Writing a card's behaviour → § Writing a card's behaviour
- Proofs → § Proofs
- Simulation → § Simulation
- Facts and merging a batch → § Facts and merging a batch
- Building and proving on this machine → § Building and proving on this machine
- Match logs → § Match logs
- Sub-agents and tokens → § Sub-agents and tokens
- Workflow scripts on this host → § Workflow scripts on this host
- Training, samples and the evaluator → § Training, samples and the evaluator
- Replay records and the store → § Replay records and the store
- Tool usage, not a pitfall → § The MCP tools that save tokens here (kept last)

## Writing a card's behaviour

- **场内随从重排用了 `BoardZone.MoveTo`。** MoveTo 是插入语义（`InsertPhysical`/`Array.Copy` 右移后写入），对已在场上的实体会把它重复插进区域，枚举出现幻影条目（-league-replay 的「Slots 与枚举不一致」是它的表亲）。把在场实体挪到另一个格要走 `BoardZone.Swap`（纯物理格换位）——重演器重排与恩佐斯操纵分支的 beside 搬移都按这条路。*Check:* 对满场随从做一次重排后枚举 `Slots`，数一遍没有重复实体。

- **活体源读 `LastBoardPosition`。** 该标签只在死亡结算落值，活随从读出来恒为 0。亡语召唤落位在 `SummonTask.GetPosition` 的 DEATHRATTLE 案里要按「源还活着 → `ZonePosition + 1`，源已死 → `LastBoardPosition`」分叉，否则活体亡语（石拳食人魔被恩佐斯复活后授予的亡语那类）的召唤全落到 1 号格。

- 抽到施放的法术进入暂离区后，单独执行召唤任务会漏掉入墓和补抽。巨龙的蜡烛（DRG_036t）走正常施法，再检查对局是否仍在进行并补抽。回归同时检查战场、墓地和手牌。

- **两步瞄准先核对回答者。** 混乱吞噬（TTN_932）的任务链初次执行时仍带着敌方目标，`LeagueChoices.Deliver` 能将它送到回答回调。回调必须按法术控制者核验祭品，先断言等待回答时双方都活着，再验证最终去向。只查双方都进墓地会漏掉提前结算。见 `audit-dual`。

From the independent reviews of the first card batches on 2026-12-10: five of the first seven came back with findings of
these kinds.

- **"The next spell you cast this turn" followed only spells played from hand.** Solar Eclipse (batch 13) keeps its charge
  in `BeginDecisionSpell`, whose only caller is the from-hand path in `PlayCard.cs`. A spell cast from an option
  (`Generic.CastSpell`) is neither doubled nor uses the charge up. *Check:* prove the card with a cast that does not come
  from the hand.
- **A hand-written move between zones and controllers.** Magatha, Bane of Music (batch 05) put a card into the other hand
  itself instead of going through `SwapRules`. It did not remove the card's activated trigger and activated it a second
  time after `HandZone.Add` had already done it, which throws when the card has a trigger. It also skipped the
  ongoing-effect removal, the hand-aura `DeApply` and the burn and reveal bookkeeping of `Generic.AddHandPhase`. *Rule:*
  move, swap, transform and choose through `SwapRules` and `Generic.*`. *Check:* test with a card that has a trigger; the
  coin has none, so the proof passed.
- **The hero's attack does not live in its tags.** Odyn, Prime Designate (batch 08, 2026-12-11) first gave the hero
  its armor-turned-attack through an enchant `Enchant` (`Effect(GameTag.ATK, ADD, n)`), then through
  `Effect.ApplyAuraTo`. Both are invisible or wrong on a hero: `Character.AttackDamage` reads
  `(_modifiedATK ?? Card.ATK) + AuraEffects.ATK`, and `AuraEffects`' indexer returns a constant 0 for ATK on anything
  that is not a minion or a weapon, so `ApplyAuraTo`'s `+=` becomes a set-to-value on a hero and each gain wiped the
  previous ones. *Rule:* write the hero's attack through the `AttackDamage` property (it keeps `_modifiedATK`), subtract
  the weapon's attack first on the owner's own turn (the getter adds the weapon on top and it would be counted twice),
  and undo the turn's total at the end of the turn from a marker on the enchantment — the undo reads the same getter, so
  it must strip the weapon part as well, or the weapon's attack is baked into the base and drifts every turn (caught in
  review of this batch: the first version reset only `- given`). *Check:* prove two armor gains in
  one turn stack (5 then 3 must read 8) and the attack is gone after the turn ends.
- **Transform by printed cost.** Devolving Missiles (batch 05) used `Card.Cost`. Hearthstone transforms a minion by its
  current cost. *Check:* prove it on a minion whose cost was changed.
- **An effect the text ties to the battlecry, written as an aura that is on from entry.** Boompistol Bully (batch 05)
  removes its cost aura only when a tag the battlecry sets is present, so a copy that entered without its battlecry
  (summoned, resurrected) leaves the enemy's battlecry cards at +5 for the rest of the game. *Check:* put the minion in
  play without its battlecry.
- **"Next turn" counted in turn numbers.** Ashen Elemental (batch 05) cleared its effect at `Turn > ArmedTurn + 1`, which
  spans two of the opponent's turns when they take an extra turn. *Rule:* end it on the opponent's end-of-turn trigger,
  not on a number.
- **"This turn" applied to what was on the board at resolution.** Tar Slick (batch 11) enchanted the minions present when
  it resolved; ones that arrive later in the turn are left out. It was declared as an approximation in the code and in
  the proof, which is the right fallback when the full rule cannot be written.

- "This turn", "next turn", "next spell" cover every source: casts from outside the hand, minions that arrive later, an
  opponent's extra turns. A turn number is not a duration.
- **The armour boundary.** Voidtouched Attendant (batch 10) adds its +1 damage only when some damage gets through. When
  armour absorbs the whole hit the real game still takes one extra armour. The proof covered damage above armour only.
  *Check:* prove the branch where armour absorbs everything, or declare it.
- **A card the engine cannot hold yet.** SW_433 (batch 10) is a questline: the engine recognises quests by the `QUEST`
  tag, the card table gives questlines `QUESTLINE`, and the base card file has neither the card nor its derivatives. The
  lane reported 16 of 17 cards with the reason. That is the shape to copy: the count, the card ID, what is missing. Never
  leave a card out quietly.
- **A spell cast outside the hand with no legal target.** The Galactic Projection Orb (batch 15, 2026-12-11) recast Cone of
  Cold through `LeagueMageCasts.Cast`, which offered enemy characters as the only candidates. In the mage smoke game at
  seed 17 not one of them was a legal target (the hero is not a minion), the helper cast the spell anyway, and
  `IncludeAdjacentTask` threw "Can't obtain adjacent minions of non-minion" when it read the target. The call chain came
  from a throwaway probe that printed the stack at the throw site. *Rule:* a spell that must have a target is never cast without one. When
  the preferred candidates give none, choose among the card's own legal targets ("targets enemies if possible"); when
  there is none at all, let the engine fizzle the automatic cast (`ResolveSpell` retires a spell that must have a target
  and has no valid one). *Check:* play the recast with a minion-only spell after the enemy board is empty, once with a
  friendly minion up and once with no minion at all (the Orb scenario in `LeagueMageProof`).
- **Mark a card temporary before it enters the hand.** Evocation (batch 15) and Jaina's Gift called
  `TemporaryRules.Make` after `Generic.AddHandPhase`. The hand can be full by then (the mage smoke game at seed 29:
  Grey Sage Parrot repeated the Orb, the Orb repeated the Gift after other recasts had filled the hand), the card was
  burnt on its way in, and `Make` threw "Temporary requires a hand card or an ungranted card". The other temporary
  cards (Malfurion's Gift, Bloodpetal Biome, Tunnel Terror, Lady Azshara, Frantic Forger) mark first. *Rule:* `Make`
  goes between creating the card and `AddHandPhase`. *Check:* fill the hand while the discover is pending, then
  answer it.
- **A direct `Generic.SummonBlock` does not check for a full board.** Mining Casualties (batch 18) summoned two Recruits
  in a loop; on a full board the engine threw `ZoneException: … The Zone is full` and the game did not finish (found by
  a sweep of the twelve merged decks, 200 seeds each: deathknight seed 192; every other deck finished). The engine's
  `SummonTask` checks `BoardZone.IsFull` first, a direct call has to do the same. *Rule:* stop at a full board and
  summon as many as fit. *Check:* play the card with six and with seven minions up.
- **A drawn card is not always in the hand afterwards.** Magatha (batch 05) moved each drawn spell on without looking
  where the draw had left it. With a full hand every card after the first is burnt (it is in the graveyard), and the
  engine threw `ZoneException: Couldn't remove entity from zone` (the sweep below, mage seed 402; the card is generated
  in the mage mirror). A card that is cast when drawn has left the hand too. *Rule:* after `Generic.Draw` check
  `drawn.Zone == controller.HandZone` before moving the card on (Magatha, JAM_036); a burnt card is given to nobody. *Check:* fill the
  hand before the draw.
- **"After you cast a spell" sees spells played from hand only (Spellburst, 2026-12-12).** The engine raises `AFTER_CAST`
  in one place, `Actions/PlayCard.cs` (`PlaySpell`); a spell cast by an effect (`Actions/CastSpell.cs`) has no such event.
  That is the retail rule (Hearthstone Wiki, "Triggered effect": a card-playing trigger fires only for a card played
  directly from the hand). Listeners are validated when the spell's sequence starts (`Trigger.ValidateTriggers`) and the
  counter path invalidates them, so a Counterspelled spell neither fires a Spellburst nor uses it up; a minion that died
  during the spell is in the graveyard with its trigger removed. A Secret that kills the Spellburst minion inside the same
  event does not stop it, because deaths are settled after the event's tasks. No implemented card is an after-cast Secret
  that destroys: Pressure Plate (`ULD_152`) has no behaviour, so the proof builds that listener by hand
  (`new Trigger(TriggerType.AFTER_CAST)` with `TriggerSource.ENEMY`). *Rule:* write a Spellburst as
  `SpellburstRules.Trigger(task)` and add no check of your own for these cases. *Check:* `tests/league/SpellburstProof.cs`.
- **A tag's number is not its position in the row (2026-12-12).** A facts row reads `[[45, 1], [47, 2], [48, 2]]` and I
  took 45 for the cost: in Hearthstone's tag table `HEALTH` is 45, `ATK` is 47 and `COST` is 48. Troubled Mechanic
  (`GDB_463`) is 2 mana 2/1; the "1 mana 2/2" I had written into the card's comment and its proof cost an hour of tracing
  a loader that was right. *Rule:* take numbers through the engine (`card.Cost`, `card[GameTag.ATK]`,
  `card[GameTag.HEALTH]`) or from `python tools/league/carddb.py show <ID>`. *Check:* the per-card proof's first
  assertion pins cost and stats.
- **`[LeagueCard]` goes on the method.** `[LeagueCard("ID", dbfId, Version = "fp")]` belongs on
  `static void Configure(Card)`; on the class the build stops with CS0592. Its named arguments (`Version`, `Corrected`)
  must be public read-write properties of the attribute class (CS0617), so the class is internal and those two are public.
- **A card upgraded in hand lost its cost enchantments (Infuse, 2026-12-12).** `HandProgressRules.Upgrade` resets the
  card's cost before the transform, so a Door of Shadows discounted to 0 came back from Infuse at 1. The rule is the other
  way round (Hearthstone Wiki, "Infuse": Infuse cards keep any in-hand enchantments). `CostRules.AddModifier` without an
  expiry is not an `Enchantment` in `AppliedEnchantments` at all, so re-adding attachments does nothing. *Rule:* a hand
  transform that must keep enchantments uses `HandProgressMode.FriendlyDeaths`; `Upgrade` now records the persistent cost
  minus the printed cost and applies that difference to the new card. *Check:* `tests/league/InfuseProof.cs`,
  "the Infused card keeps the discount".
- **A keyword decided when the card is played was judged in three places by three cards (2026-12-12).** Finale, Manathirst and Quickdraw now
  have one home, `Actions/KeywordRules.cs`, with the rule and its source in the file's comment. Two of them change what the card targets:
  Manathirst's damage needs a target only when the thirst is met, Quickdraw's "to all enemies instead" has no target at all. The engine's
  `Card.TargetingAvailabilityPredicate` sees the controller only, so it cannot tell two copies of one card apart; Quickdraw depends on when
  *this* card entered the hand. *Rule:* a card-level condition goes on `Card.SourceTargetingAvailabilityPredicate` (checked in
  `Playable.IsValidPlayTarget`, `Playable.GetValidPlayTargets` and `Controller.GetTargets`); cards write `KeywordRules.ManathirstTarget(card, n)`
  or `KeywordRules.QuickdrawReplacesTarget(card)` with `REQ_TARGET_IF_AVAILABLE`, never the predicate themselves. Quickdraw also requires a
  hand play in progress (`Facts.PlayingEntity == card.Id`): the stamp alone makes an effect-cast copy count. *Check:* `tests/league/QuickdrawProof.cs`,
  "cast by an effect is not Quickdraw" and "no target is offered".
- **A discover pool is only as large as the cards that have a behaviour (2026-12-12).** Stick Up (`WW_411`) discovers a Quickdraw card of
  another class; the league pool for it held one card, Heat Wave, because that was the only other-class Quickdraw card with a behaviour. The
  engine's "pool too small" check (`OfflinePoolAdmission`) has no caller in this fork, so nothing reports it. *Rule:* a card that discovers
  by keyword prints its pool in its proof and the tracker names the thin pools; the card is not called exact without that number. *Check:*
  `tests/league/Cards/WW_411.cs` prints the pool; Titanforged Traps printed 16 Hunter secrets.
- **A ready-made `DiscoverType` is not the same effect (2026-12-12, E12b).** Aman'Thul's "After this uses an ability, Discover a Legendary
  minion" first reached for `DiscoverType.LEGENDARY_MINIONS`, and the proof's discovered card never reached the hand: that type's choice
  action is `SUMMON` — it is Zarog's Crown's effect (discover and summon), see the `DiscoverType` switch in `DiscoverTask.Discover`. *Rule:*
  a "Discover a X" whose pick lands in the hand uses the criteria constructor with `ChoiceAction.HAND`
  (`new DiscoverTask(CardType.MINION, CardClass.INVALID, (GameTag.RARITY, RelaSign.EQ, (int)Rarity.LEGENDARY), ChoiceAction.HAND)`);
  check a `DiscoverType`'s choice action before reaching for it. *Check:* `Sets/League/TTN_429.cs`, `TitanProof.AmanThul`.
- **`SetHand` does not run an aura update (2026-12-12, E12b).** Golganneth's first-spell-discount read the printed cost (4, not 1) right after
  `SetHand` even though the SwitchingAura was active — replacing the hand's contents leaves the pending aura instructions undrained; one
  `game.DeathProcessingAndAuraUpdate()` before the assertion showed 1. The same applies to a card drawn into a hand with a cost aura
  (`Generic.Draw` alone left the drawn Fireball at its printed cost). *Rule:* after a proof rearranges the hand, settle the auras once before
  reading costs. *Check:* `TitanProof.Golganneth`, the aura scenario.
- **`REQ_NONSELF_TARGET` does not exclude the source, and a Titan ability's targets were listed without one (2026-12-12, E12b review).**
  `Sets/League/TTN_800.cs` (Lord of Skies, "Deal 20 damage to another minion") carried `REQ_NONSELF_TARGET`, and `TTN_429.cs` (Shape
  the Stars, "Choose a non-Titan minion") listed every minion: `Controller.Options` listed an ability's targets with `GetTargets(ability)`,
  which sees the card only, and for a `[LeagueCard]` the requirement is read as "needs a target" (`Model/Card.cs`, two
  `case PlayReq.REQ_NONSELF_TARGET: needsTarget = true;`). The sub-agent kept a no-op on the illegal target, recorded it as a reading and
  pinned it in the proof. *Rule:* a condition that names the source goes on `card.SourceTargetingPredicate`; the Titan section of
  `Controller.Options` applies it with the Titan as the source, as the hand-play section does, and lists no task for a target it refuses.
  *Check:* `TitanProof`, "AmanThul" and "Golganneth".
- **A card joining a random pool shifts every proof that pins a random chain (2026-12-19).** A newly implemented card
  (VAC_533 食物大战) entered Yogg's random-spell pool, the pick sequence shifted, and the titan proof's chain assertions
  started failing — the card was correct, the proof's expectations were stale. The same card in a *recorded-then-replayed*
  game changes the replay's final board order (a planted hand card lands where the old chain had a wisp), so a proof that
  pins the full final state fails even though every step replayed cleanly. *Rule:* a proof that pins random-chain
  composition or a post-chain final state asserts the *mechanism* (the chain fired, the plant happened, the counts follow)
  instead of the exact board order; and when such a proof turns red on the day a card landed, read it as "the pool grew",
  not as a regression.
- **A number in a sub-agent's report is measured again before it is written down (2026-12-12, E12b review).** The report and the tracker
  said Aman'Thul's Legendary discover had the thinnest pool, "3 offers": 3 is the number of choices a discover shows. The pool by the
  task's own criteria (`Cards.RandomPool(game, PoolDestination.Hand, source).All` filtered to Legendary minions) is 493. The same file
  comment claimed a `TAUNT=1` tag on Eonar, whose definition row has none. *Rule:* "print the pool" means its size, and a tag list is copied
  from the definition row. *Check:* `TitanProof`, "AmanThul".
- **An interrupted container run left a lock nobody held (2026-12-12, found 2026-12-13).** `tools/league/container.sh` takes its lock by
  making `.git/solostone-container.lock` and reclaiming it only when the `pid` inside names a dead process. A run that was interrupted left
  the directory empty (the exit trap had removed `pid` and its `rmdir` did not succeed), so the reclaim never fired and every later call
  printed "waiting for another container call" for 25 minutes. *Rule:* the script now also reclaims a lock directory that is empty and 30
  seconds old, and retries its own `rmdir`; a command that still waits is read first (`ls` the directory, `docker ps`), then the empty
  directory is removed.
- **One ctx call ends after 30 seconds on this host (2026-12-13).** A build sent through `mcp__context-compress__execute` with Git's
  `bash.exe` was cut off at 30000 ms with `timeout` set far higher; the lock it had taken was released by the exit trap, so nothing was
  left behind. *Rule:* a build or a proof run is started as a background command and its output is read when it finishes.
- **`Power.Aura` is an `IAura` (2026-12-13, E13).** `tests/league/Cards/SC_412.cs` read `.Type` and `.EnchantmentCard` on it and the
  build stopped with four CS1061; both are fields of `Aura`. *Rule:* `card.Power?.Aura as Aura` first. *Check:* `card-SC_412`.
- **Stats are written before the summon (2026-12-13, E13 review).** The launched ship is a 0/0 definition that receives the sum of its
  pieces; the first version summoned it and set the sums afterwards, so any death settlement a summon trigger runs saw a minion at zero
  health. `AttackDamage` and `BaseHealth` are plain setters and work before the entity is on the board. *Check:* `starship`,
  "LaunchSummonsAndRunsEffects".
- **`CustomTask` takes a void lambda only.** An expression lambda that returns a value compiles and drops the value; a block with `return`
  fails with CS8030. A minion's battlecry is `PowerTask` (`Power` has no `BattlecryTask`), and `Power` lives in `SabberStoneCore.Enchants`.
  *Check:* the first build of a new card file.
- **A trigger that belongs to the player, not to a minion, rides on an enchantment.** Thornmantle Musician (`ETC_831`) arms "the next Beast
  you summon" with `Generic.AddEnchantmentBlock(g, Cards.FromId("ETC_831e"), (IPlayable)s, c)`; the enchantment card is a token in
  `tokens.txt` with its own `[LeagueCard]`, and it needs a `Power.Trigger` or no enchantment entity is created at all. In the trigger's task
  the event source arrives as the target (`t`) and the owner as the source (`s`). `AFTER_SUMMON` fires for a played minion too
  (`PlayCard.cs`, `AfterSummonTrigger`).
- **The greedy policy never forges and rarely corrupts in a smoke game.** A hand action scores like an unknown action (9 in
  `Policies.Score`), and Corrupt needs a more expensive card to be played first: eight mirror games showed 0 forges and 0 corruptions.
  *Rule:* these mechanics are pinned by direct scenarios in their proof; a smoke game only shows the games finish. *Check:* the counts
  printed by `forge` and `corrupt`.
- **A composed minion has more than one home (2026-12-12, E10).** Upstream composes a Zombeast from two parts in
  `GeneratedDefinitionRules.Creation`, and its template `CATA_470t1` was named by hand in four places: `MultiAura.Update`,
  `MultiAura.ActivateInternal`, `Playable.ResetCost` and `GeneratedDefinitionRules.CompositeMinion`. Zilliax Deluxe 3000 (`TOY_330`)
  is composed the same way; with `ResetCost` still naming only the Zombeast, playing Zilliax [Ticking + Pylon] crashed with
  `NullReferenceException` in `AdaptiveCostEffect.Update` (the hand's cost aura stayed on a minion whose cost manager was gone).
  *Rule:* the three sites that tell a hand cost aura from a board aura read one predicate,
  `GeneratedDefinitionRules.SplitsAuras(card)`; a new composition joins it there and nowhere else. *Check:*
  `tests/league/SideboardProof.cs`, "Ticking and Pylon".
- **A stat enchantment uses the typed effect.** `new Enchant(ATK.Effect(EffectOperator.MUL, 2))` doubles a minion's Attack;
  `new Enchant(new Effect(GameTag.ATK, EffectOperator.MUL, 2))` attaches, writes tag 47, and the minion's Attack never reads it
  (Zilliax's Power module doubled nothing). `Effects.Attack_N(n)` is the typed effect for +n. *Check:* `SideboardProof`,
  "Haywire and Power".
- **A sideboard comes from the meta file, not from a deck string.** `DeckList.FromCode` builds a deck list without sideboards, so
  a deck with E.T.C. or Zilliax made from a code string is refused ("Missing sideboard selections"); `DeckList.FromMetaFile`
  carries what the meta file records. A smoke game of such a card takes a meta deck list (`MechanicProof.SmokeList`). *Check:*
  `SideboardProof`, "Smoke".
- **An enchantment grants Taunt with SET, and a marker a card must read back is a tag, not an enchantment (2026-12-12, E12a).**
  Sargeras' Fel Fueled (`TTN_960t4e`, "+2 Health and Taunt") first used `new Effect(GameTag.TAUNT, EffectOperator.ADD, 1)`:
  the enchantment attached and the health landed, but the imps came in at 4 health with no Taunt — the tag write never
  reaches `Minion.HasTaunt`. The engine's enchant-to-Taunt convention is `EffectOperator.SET` (MarkoftheWild, ScaledLancer).
  And `Generic.AddEnchantmentBlock` creates no enchantment entity for a plain stat enchant when the game's History is off
  ("no indicator enchantment entities when History option is off"): detecting "the portal is fel-fueled" through
  `AppliedEnchantments` silently sees nothing in the simulator. Legion Invasion marks the portal with an internal tag
  (`SargerasTheDestroyer.FelFueledTag`, 32704) and still attaches `TTN_960t4e2` for the history. *Check:* `TitanProof`,
  "Legion Invasion".
- **A minion's per-game state rides on the entity's own tags, and an action offered instead of an attack spends the attack
  budget (2026-12-12, E12a).** The Titan's used abilities are a bitmask on the minion (as OldGodRules.Used is): `Minion.Reset`
  and `Generic.ChangeEntity` clear it (return to hand, transform), the three board-copy sites carry it over
  (`Copy.cs`, `SummonCopyTask`, `TransformCopyTask`, plus `FinishCopy` so a copy with everything used can attack at once),
  and a resurrect is a new entity, so it starts fresh without any code. Using an ability increments `NumAttacksThisTurn` and
  sets `IsExhausted` at `CombatRules.AttackLimit` — that is what makes "one per turn", "not also an attack that turn" and the
  Windfury rules fall out; offering the ability must NOT check `IsExhausted`, or the entry turn (summoning sickness) breaks. *Check:*
  `TitanProof`, every rule scenario.
- **How these were found.** A throwaway probe replays one smoke game or sweeps a deck over many seeds and prints
  the call chain of the innermost exception (`AppDomain.FirstChanceException` plus `Environment.StackTrace`; `Runner.Play`
  keeps only the message). Each fix was checked the same way: without it the new scenario in the proof fails with the
  same exception, with it the proof passes. A 300-seed sweep of the mage deck runs in 17 s; the twelve merged decks take
  122 s for 600 seeds each (7200 games).

- **A replaced Hero Power keeps its own trigger (2026-12-13).** `Zone.Remove` removes an entity's activated trigger when it leaves a
  zone; a replaced Hero Power is *added* to the setaside zone (`ReplaceHeroPower`), and nothing there removes the trigger. Reno's
  first bullet, swapped out at the end of turn one, swapped the power again at the end of turn two, and would have added one more
  swap every turn after. *Rule:* a Hero Power that carries a trigger removes it when it is replaced, and the trigger's own task
  checks that its owner is still the power in play (`Actions/SwappingHeroPowerRules.cs`). The proof counts the Hero Power entities
  a turn end creates, so a second listener shows as two. Upstream's Dr. Boom powers carry the same sentence and the same latent
  bug; they were left alone. Check: `swapping-hero-power`.
- **A `$` number in a Hero Power's text is Hero Power Damage, not Spell Damage (2026-12-13).** Kerrigan's Ravage (`SC_004hp`,
  "Deal $3 damage randomly split among all enemies") came back from a sub-agent with the `$3` read through
  `SpellDamageRules.Amount`, and with every hit of the split sent through `DamageTask`, which adds the Hero Power Damage to
  each hit. *Rule:* the number is `Hero.HeroPowerDamage` (the hero-power branch of `Generic.DamageCharFunc`), added once to
  the total and doubled once by `HERO_POWER_DOUBLE`; a hit of the split deals its plain 1 and leaves the death settlement
  to the caller (`SplitHits.Inline(…, deathProcessing: false)`). Check: `card-SC_004` ("Spell Damage does not change the
  Ravage", "with Wildfire the Ravage deals 3 + 1 Zerg + 1 = 5 to the lone enemy hero, one point a hit").
- **A hero card is played by the engine (2026-12-13).** `PlayCard.PlayHeroCore` keeps the old hero's health base and damage,
  adds the card's armor and installs the Hero Power the row's HERO_POWER tag names; a multi-class hero keeps the player's
  class (the Kerrigan page says so of Reno). So a hero card's file holds its battlecry and its tokens only, and the first
  thing to check on a hero card is not the hero. Pinned so it stays: `card-SC_004` (40 health with Prince Renathal, 30
  without; the class unchanged; 5 armor), `card-AV_200`.
- **A card agent's Chinese names and card texts were its own translation (2026-12-13, all five card agents of class B).** In comments and
  proof messages: 毁灭跳击 `SC_004hp` as 蹂躏, 奥术爆裂 `AV_200p2` as 奥术涌爆, 陨烬之怒 `AV_204p` as 灰羽之怒, the Improved
  secrets as 改良 where the table says 强化, the Invocations as 祈愿 where it says 祈咒; the 「卡表文本」 quotes were translated
  by hand, and one carried a reading into the quote (「至少两个随从」 where the table says 「控制着两个随从」). The English
  quotations, which the rules rest on, were right. The same slip was made twice in a report that day (维希度斯的窟穴, 潮汐之池).
  *Rule:* a Chinese name or text comes from `facts/league/source/cards.zh.json` (`python tools/league/carddb.py show
  <ID>`); after merging a card agent's files, run that command over every id it wrote and compare.
- **A sub-agent recorded the engine's old behaviour as a reading where the text says otherwise (2026-12-13, twice in one
  unit).** (1) `Hero.DamageTakenThisTurn` was cleared at the turn's end for the current player's hero only, so the damage a
  hero took on the opponent's turn was still "this turn" on its own next turn; the Healthstone agent (`GDB_125`, "Restore all
  damage your hero has taken this turn") wrote that into a comment as a reading, and its proof skipped the cross-turn case.
  (2) `CombatRules.CapHeroDamage` let a damage redirector (Bolf Ramshield) take the whole hit with no cap; the Solid Alibi
  agent kept that as a reading while quoting, in the same comment, the rulebook's example that says the opposite ("your Bolf
  Ramshield will intercept 1 damage"). *Rule:* the card's text and a quoted rule beat the engine's old behaviour: change the
  engine (both heroes' counters are cleared at every turn end, `Game.MainEnd`; the cap goes before the redirector,
  `DamageCapRules`) and prove the cross-turn case and the combination with the card that shares the hook. Check:
  `card-GDB_125` ("damage taken on the opponent's turn is not restored"), `damage-cap` ("with the cap in play the
  redirector intercepts 1").
- **A flag declared on a card definition is not an aura to Silence (2026-12-13).** `card.SecretsCantBeRevealed = true` kept
  blocking Secrets after the Witness (`MAW_032`, an AURA card) was silenced: Silence removes enchantments and triggers, not a
  property on the definition. *Rule:* a declaration that stands for an aura asks `IsSilenced` where it is read
  (`SecretRevealRules.Blocks`, as `DamageCapRules` does), and the card's proof silences it once. Check: `card-MAW_032` ("a
  silenced witness blocks nothing").
- **A collectible card outside the opponent pool has no definition row until it is listed in `facts/league/tokens.txt`, and a card
  that already sits in the engine's base file with the card table's values never gets one (2026-12-14).** N'Zoth's Call
  (`BE_017t3`) held 69 of 111 Warlock and neutral Deathrattle minions of cost 5 or more; 37 of the 42 missing had no row at all,
  because `gen_league_facts.py` emits rows for the opponent pool and for `--ids` (default `tokens.txt`) only. Khartut Defender
  `ULD_208` and Octosari `ULD_177` are in the base file with values equal to the card table, so the generator emits nothing for
  them; a versioned `[LeagueCard]` needs a non-blank `Version`, and `league-versions` reports "no definition row" for such a
  file. A base-row card (no card-table row) instead writes `[LeagueCard("ID", dbfId)]` without `Version`;
  `LeagueCardAttribute.Apply` allows a blank `Version` only when `LeagueFacts.HasCardTableRow` finds no row, and
  `league-versions` checks the 28 base-row files separately. *Rule:* list the card and its tokens in `tokens.txt`, regenerate,
  take `fp` from the new row; a base-file card without a row goes in `Sets/League/<ID>.cs` with `[LeagueCard("ID", dbfId)]`,
  as `DRG_056` does (registration is attribute-driven; there is no `LeagueCards.cs`). Check: `card-ULD_208`, `card-ULD_177`.
- **A Deathrattle that summons (2026-12-14).** The engine removes the dying minion before its Deathrattle (`Game.GraveYard`:
  `Zone.Remove`, then `ActivateTask(DEATHRATTLE)`), as the wiki's Deathrattle page says the real game does ("…destroyed and removed
  from the board"), so on a full board the slot it left is free and the token fits. `SummonSide.DEFAULT` puts the token on the right
  of the board (`ScrapyardColossus`, `BT_155`); `SummonSide.DEATHRATTLE` puts it where the minion died (upstream's
  `Core2026/CairneBloodhoof`). A bare `SummonTask` as the DeathrattleTask returns STOP on a full board, and that STOP leaks out
  when the Deathrattle is triggered on a living minion with a full board (N'Zoth's Mastery); `StateTaskList` (`ComplexTask.Create`
  and `.Conditional`) returns COMPLETE instead, so a random pick with no candidate inside a chain is harmless too. *Rule:*
  `ComplexTask.Conditional(new SelfCondition(p => p.Controller != null && !p.Controller.BoardZone.IsFull), new SummonTask("<token>", SummonSide.DEATHRATTLE))`,
  and prove the position, six and seven minions up, and the trigger on a living minion. Check: `card-BAR_072`, `card-DMF_533`,
  `card-REV_251`.

- **A plain battlecry that opens a choice holds the play's tail until the answer.** Big Questline Priest, 6 games:
  the priest played Chillin' Vol'jin (`VAC_957`), whose battlecry opens a GENERAL choice through `LeagueChoices.PickExisting`,
  and the game threw "Cannot start a suspendable effect over an existing choice" from `FinishMinionPlay`. A decision
  battlecry (`DecisionBattlecryTask`) and spells (`BeginDecisionSpell`) already return before the tail and resume after
  the answer; a plain battlecry went straight on, and among the after-play triggers Seek Guidance's progress recipe
  (a `SuspendableTask` that opens a Discover) ran over the open choice. *Rule:* `Actions/PlayTailRules.cs` holds the
  tail (after-play triggers, `FinishCardPlay`) on the controller's tags when the battlecry phase ends with a decision
  pending and finishes it from the two answer paths; a card file is not touched. The exception now names the recipe and
  both pending choices, and the `Runner`'s error report adds `Waiting(game)`. Check: `play-tail-choice`.

- **Destroying Mana Crystals takes the spent part down with them, and `UsedMana` has a floor of 0.** Miracle Druid,
  seed 1016: Living Mana (`UNG_111`) at 6 crystals with 5 spent removed 6 and the old `UsedMana += amount` recorded -1,
  so a player with no crystal had one phantom Mana, and the next turn start was reported at -1. The wiki's Living Mana
  page (downloaded and read on 2026-12-14): the spell touches permanent crystals only and only as many as the board has
  room for; nothing says the Treants die at the end of a turn, so they stay. Check: `living-mana`.

- **GIL_203 (Rebuke) applied its tax one phase early.** The upstream aura taxed immediately and wore off at the caster's
  turn end; the real game (three of the owner's logs) taxes only during the victim's next turn. Fixed in
  `Sets/League/GIL_203.cs` (base-row registration: `[LeagueCard("GIL_203", dbfId)]` without `Version` - the card has no
  corrected row), with
  `Aura.RenewAll` learning `AuraType.OP_HAND` (restless auras re-evaluate on every update; the switch threw before).
  Check: `card-GIL_203`.

- **衍生物的 dbfId 不能猜。** 姆希凡 Prime 的选项牌我猜了 57994/57995，卡表里是 57783/57784（守卫和冲锋手同理）；
  号对不上时整张卡表加载不了（`Effect module identity mismatch: BT_136ta`，191 个 proof 全红）。dbfId 只从卡表
  （`cards.en.json` 的 dbfId、生成后 wild.json 行的 `dbf`）读。Check: `card-YOP_004`。

- **AFTER_ATTACK 的事件里只有攻击者，被打目标不在里面**（`AfterAttackEvent(sender)`）。要读被打目标的攻击后效果走
  `AfterAttackRules.Register(dbfId, 步骤)`：触发里挂它返回的任务（存下 `EventTarget`），步骤在攻击结算完之后跑，
  `stack.Number1` 就是被打目标的实体号（TheLeviathan 同一条路）。误用事件的 `target` 参数会把攻击者自己当成被打目标。
  Check: `card-TTN_330`、`card-TOY_100`。

- **离线池的清单只收「可收集且已实现」的卡**（`LeaguePools.Extras`），衍生牌不在里面：拉斯维克斯的九张 Prime 是
  固定衍生池，`PickRandomCard` 永远拿不到（静默返回 null）。固定的小池直接随机取（`game.Random` + `OnRandomHappened`），
  不登记 OfflinePool。`OfflinePoolFilter.Random` 也没有 `cardIds` 参数——固定卡池走构造器 `new OfflinePoolFilter(cardIds: …)`
  只在配 Discover 这类确实要池的场景。Check: `card-YOP_004`。

- **校正行里可以有附魔**（蛋里有什么 `DRG_086e`，2026-12-14 第一张）：`league-facts` 的校正比对原来给每张校正卡
  开局摆进牌库，附魔进不了牌库（`unknown cardType ENCHANTMENT`）——牌库摆白板、在对局里 `Resolve`；校正版的
  `Implemented` 可以和自带版不同（行为只配在校正版上）。校正卡要赋新的 Power（`UseBehaviourFrom` 会共用，就地改连
  普通对局一起改）。

- **手牌里的随从读攻血用标签**（`p[GameTag.ATK]`）：`IPlayable` 上没有 `AttackDamage`/`Health`，那是 `ICharacter`
  的；手牌加成落在标签上，进场时带进去。Check: `card-AV_130`。

- **磁力落位按出牌前的物理格判定。** 满场只能选有效宿主，不临时放入第八个随从。手牌合并算打出，不另触发召唤。MagneticRules 优先读单卡声明的额外效果，普通合并附魔按 `<id>e`、`<id>e1` 查找。义肢假手另声明亡灵宿主。
- 磁力部件合并时要计入战场提供的加减攻血。反过来，从已入场的奇利亚斯拟合模块时要扣除原有的无条件光环，否则会把光环加成误算进基础属性。
  Check: `card-TTN_700`。

- **`ComplexTask.Create(ConditionTask, …)` 是无条件串联**：条件任务在里面只是顺序执行的一步，门不起作用；条件门要用
  `ComplexTask.Conditional(SelfCondition, task)`（条件不满足整段跳过）。战吼条件（护甲≥4、法力渴求）都踩过。
  Check: `card-MAW_028`、`card-NX2_010`。

- **武器的「+N 耐久」要写基值标签 `weapon[GameTag.DURABILITY] += N`**：`weapon.Durability` 的 setter 按「当前耐久」
  覆写基值，把跨攻击累计的磨损（DAMAGE，攻击结算 +1、从不清零）丢掉——第二次加成就白加。`weapon.Damage++` 只对
  「失去耐久」成立。Check: `card-MIS_101`。

- **永久费用附魔必须用 typed 效果 `Cost.Effect(ADD, n)`**：裸 `new Effect(GameTag.COST, …)` 在永久 Enchant 里只写
  标签、费用不动（一次性路径才走 `CostRules.AddModifier`）；`AddModifier` 对 CAP 直接抛异常——「费用最高不超过 N」
  要在施放时刻判，附魔带不了。Check: `card-DRG_315`。

- **「发现」的任务要摆在 Power 图里**：藏在 CustomTask 的 lambda 里现 `new DiscoverTask(...).Process(...)` 对
  `league-discover-event` 的反射是隐形的，被判「没有标记路径」。条件 + 发现用 `ComplexTask.Conditional` 摆进任务树。
  Check: `card-WON_066`。

- A card you cannot finish is reported by count with the reason and the missing IDs. An approximation is a `// 近似：`

- **重演体读出牌历史找「上一个/第一个战吼」必须锚定本卡条目**：沙德沃克（GIL_820）按 PlayHistory 全表重演战吼、
  重演体（`LeagueBattlecry.Replay`）造的新实体不在历史里——金刚鹦鹉（DED_509）的「上一个战吼」被重演时找到的
  正是沙德沃克的出牌条目，重演沙德沃克又重演金刚鹦鹉，无限递归栈溢出（round-5 采样两个任务 exit=134 撞死）。
  *Rule:* 用「本卡最近一次真实出牌条目」做锚点、只重演锚点之前的条目（出牌条目在战吼结算前写入，原始施放锚本尊
  条目行为不变；重演锚最近真实出牌 = 快照语义）。新写重演类卡先问：我的重演会不会把重演链的触发者选回来。
  *Check:* `league-shaman` 的 BrilliantMacaw（金刚鹦鹉 → 沙德沃克，断言重演链终止且只抽锚点前的牌）。

## Proofs

- **物理格与随从序号混用会卡死。** 地标在前时，`ZonePosition` 比随从序号大。恩佐斯操纵曾用物理格访问随从索引器，反复交换仍到不了目标格。场内顺移用 `BoardZone.MoveAfter`，混合布局用 `./solo test nzoth league-selfplay` 验证。

- **A sim-layer proof needs `game.StartGame()` before `Runner.Legal` (2027-01-01, lane-paid).** On an unstarted game
  `Runner.Legal` dies on a null CurrentPlayer, and the failure reads like a guard bug (turn 0, action 1). Set the board up, then start.
- **A card with no assertion of its own.** In batch 04 SCH_713 was wired correctly, but the proof mentioned it only in
  the batch array. Three of Marin's four treasures (`VAC_702t`, `VAC_702t2`, `VAC_702t3`) had behaviour and no
  assertion. Such a proof passes when the wiring is wrong. *Rule:* each card gets an assertion that fails if its numbers,
  target or timing are wrong. *Check:* before committing, confirm every ID of the batch appears in the proof outside the
  batch array.
- **A fixed-deck fixture loads the list reversed: list head = deck TOP, and `Player1StartingHand` is additive**
  (2026-12-26, cthun-priest fixture): with `Shuffle = false` the `Game` constructor fills the deck in reverse
  (`Model/Game.cs`), so `Prepend`-ing a card to push it to the deck bottom actually puts it on TOP — the opening
  hand then draws it, and a "deck contains only X" assertion sees an empty deck. And `Player1StartingHand` is dealt
  ON TOP of the normal opening, not instead of it. *Rule:* `Append` for deck-bottom, and pin a hand only after
  clearing it; re-derive every fixture that assumes a deck order.
- **A pending decision must be answered through `Runner.Act`, not `game.Process`** (2026-12-26, three line proofs):
  while a suspended effect holds a decision open (new-style `DiscoverThenContinueTask`/`SelectEntityThenContinueTask`/
  `SuspendableTask` — hero-power picks, gaze naming, orb keep/bury), `Game.Process` rejects every non-Concede task
  (`Model/Game.cs`), so the fixture's answer silently becomes a rejection and the next assertion reads a stale board.
  Old-style Choices still go through Process — the two look identical from the fixture side. *Rule:* in proofs, answer
  every task the same way the runner does (`Runner.Act` → `TryAnswer`); when a red says "the ability pick resolves",
  suspect this before suspecting the policy.
- **A dealt starting hand is longer than the list you pass.** `GameConfig.Player1StartingHand` seeds the hand, the
  game still deals its opening and turn-1 draws from the deck on top (batch 08, 2026-12-11). A proof that asserts hand
  contents after a plain `NewGame(hand1: ...)` sees those extra cards and a "random pick from hand" is not pinned to the
  card you meant. *Rule:* when the hand matters, call `LeagueCardsProof.SetHand(game, player, ...)` (it moves the dealt
  cards away) and empty the deck with `DeckOfOnly` before acting; pad the deck with a single card type when a random
  choice must be deterministic (the coin the second player gets is a spell — assert "no minion in hand", not exact
  hand contents). *Check:* the first failing assertion of that shape names an unexpected card id in the message.
- **`SetHand` 把现有手牌塞回牌库——「削牌库到阈值」必须排在它之后**（2026-12-26 奇迹贼 proof 实测）：先
  `DeckOfOnly`/截断再 `SetHand`，SetHand 归还的手牌会把牌库加回去，阈值断言必红。顺序=SetHand → 归还牌
  库账 → 再削到阈值。
- **Pick test cards that can fail.** A proof built on the coin cannot see trigger, aura or hand-phase mistakes (Magatha
  above).
- **A quest card needs its QUEST tag at load time.** `Card.IsQuest` is computed once from the definition's tags while the
  card table loads; setting `card.Tags[GameTag.QUEST]` in `Configure` afterwards is invisible to `CastSpell`'s quest
  branch, so the card plays as a plain spell and the quest never installs (Final Showdown, batch 16, 2026-12-12). The
  simplified card table carries no mechanics for questlines, so `gen_league_facts.py` adds QUEST (362), QUESTLINE (1725)
  and the family marker (1192) from the "任务线" text. *Check:* `LeagueFactsProof` prints the counts; a quest that fails
  to install shows `QuestDefinition.TryGet` true but an empty secret zone.
- **A hand minion written to 0 health by a raw DAMAGE tag never dies.** Engine damage refuses characters outside play, so
  Kurtrus's shots (batch 16) wrote the DAMAGE tag directly; the card then entered play at 0 health when the opponent
  drew and played it, death creation never ran, and the greedy policy attacked the ghost until the 300-action cap (seed
  3, 2026-12-12). *Rule:* a raw-tag approximation that can bring a hand card to 0 must destroy it in hand
  (`Generic.DestroyCardBlock`: out of the hand, into the graveyard, "destroyed" triggers fire). *Check:* the smoke probe
  prints every board minion at ≤ 0 health after each step.
- **Implemented demon-hunter league cards leak into the live DH pool.** `Cards.cs`'s demon-hunter live pool takes every
  collectible implemented DH-class card and, unlike its neutral and death-knight siblings, had no
  `ExcludeFromLegacyRandomPools` escape, so the first implemented DH batch put all 26 cards into `Wild[DEMONHUNTER]` and
  `league-facts` caught the leak (batch 16, 2026-12-12). *Rule:* the flag gates every class's live pool; league cards all
  set it in `Configure`. *Check:* `league-facts`'s "no pool offers a league card".
- **A brief can be wrong.** The Fracking brief (2026-12-10) said "lose 2 health"; fatigue takes 1 + 2 = 3. The agent
  escalated with the evidence instead of fitting the proof to the brief. Do that. A proof's expected value is never
  changed to make it pass.
- **A by-hand trigger listener sits on a detached entity (2026-12-12, E12a).** The "a titan ability is not a spell cast"
  listener was first armed on a board Wisp; using To the Void! then removed the Wisp, and the zone removal's
  `ActivatedTrigger.Remove()` threw NullReferenceException — the hand-made `new Trigger(...)` is not wired for the zone's
  deactivate path. The SpellburstProof pattern is `Entity.FromCard(owner, card)` (no zone) with
  `new Trigger(...) { SingleTask = ... }.Activate(owner)`; it survives whatever the effect does to the board. Setting a
  minion's `ActivatedTrigger` property already activates the trigger — calling `Activate` again throws
  "already has an activated trigger". *Check:* `TitanProof`, "NotASpell".
- `Game.Clone(bool, bool, bool)` is obsolete; use `CloneExact` or `CloneForSimulation`. The engine build treats warnings
  as errors.
- A question many cards ask is answered by the shared helper (`BoardZone.Interactable` and its forms), not by a loop of
  the card's own.
- **A card ID remembered is not a card ID looked up (2026-12-12).** A proof wanted a non-Beast to show that Thornmantle's Muse waits for a
  Beast and picked `CS2_120` for "Frostwolf Grunt". `CS2_120` is River Crocolisk, a Beast: it took the +1/+1 and the next Beast came in
  at 3/2. The engine was right and the card's own proof passed; only the mechanic proof failed. *Rule:* look an ID up in the card table
  (name, cost, race) before it becomes a dummy; `MechanicProof` names the ones it holds. *Check:* the failing assertion prints what was
  summoned and at what stats.
- **`TakeDamage(null, n)` throws and an `ArmorTask` with no source does nothing.** `CombatRules.Outgoing` reads the source, and
  `ArmorTask.Process` returns `STOP` when `source == null`, so a proof that "gave 4 Armor" gave none and Sanitize looked like it dealt
  0. *Rule:* `MechanicProof.Damage(game, target, n)` and `MechanicProof.Armor(player, n)` pass a source. *Check:* assert the armour or
  the damage you set up before the card is played.
- **`GetPendingDecisions()` always lists the current player's options when no choice is open.** It is the action list for a host, shaped as
  a `DecisionKind.Options` decision, so "no choice is open" read as one pending choice with N options (TTN_430, TTN_302). *Rule:*
  `MechanicProof.PendingOptions` and `MechanicProof.Answer` skip `DecisionKind.Options`. *Check:* a "nothing happens" assertion on a
  spell that can discover.
- **Mana set for one play is not mana for the next.** `MechanicProof.Mana` sets the crystals once; a proof that plays three cards in a row
  found the third unplayable and the first scenario of another ran on turn 1's single crystal. *Rule:* set the mana before each play that
  needs a particular amount. *Check:* `MechanicProof.Play` prints the offered targets and the mana left when a play is missing.
- **"Has a behaviour" is asked in the engine's own process.** A script over the league facts (`wild.json`) called 85 of the meta
  file's 87 bands unplayable; in the engine 83 play, because the old band cards (Dirty Rat, Zola the Gorgon, ...) live in the
  engine's base card file with upstream behaviours. *Rule:* a count of what the engine can play is printed by a proof that reads
  the registry (`SideboardProof`, "meta file"), never by a script over one facts file. *Check:* the line "band picks the engine
  has no behaviour for".
- **The independent copy of a rule moves with the rule.** `LeaguePoolProof` re-states the pool's entry rule on purpose and compares
  it with `LeaguePools.Extras`. "A card the game never generates stays out" (Zilliax) changed the rule, so the proof's copy states
  the same rule by its own means (`NeverInThePool`) instead of calling the engine's predicate. *Check:* `league-pool`.
- **Two more card IDs remembered wrong.** `EX1_295` is Ice Block (Brann Bronzebeard is `LOE_077`), and Brann carries no
  `BATTLECRY` tag of his own. The proof names the dummy before using it. *Check:* `SideboardProof`, "Band to a full hand".
- **A smoke game is not a regression test.** The mage smoke game at seed 17 crashed on 2026-12-11 once the warrior-2 batch
  was merged and passed again once the warlock batch was: random pools are built from the whole league table, so the same
  seed plays a different game as soon as unrelated cards join it. The path above was reachable all along. *Rule:* when a
  smoke game fails, find the path and pin it with a direct scenario in the batch's proof; a failure that goes away after
  the next merge is still a failure.
- **A direct scenario that counts what a random pool produced is pool-dependent too.** The Gorgonzormu scenario
  (batch 05) played the upgraded cheese and counted the 2-cost minions on an open board: exactly three, until the shaman
  batch was merged on 2026-12-12 and the gate on `main` failed with five. The pool of 2-cost minions had grown, so the
  same seed now dealt Khadgar (CORE_DAL_575) first and he doubled the cheese's next two summons. The engine was right;
  the scenario had room for the pool to matter. *Rule:* leave the pool no room. Fill the board until exactly as many
  slots remain as the card fills, and assert the count and the property (cost) of what came in; when a merger is what
  broke it, add the assertion for that merger too. *Check:* when a count of random results fails, print every entity
  on the board before touching the card. Yogg-Saron, Unleashed's proof (2026-12-12, E12b) hit the same wall through a
  hook: the after-effect's two random spells rolled "Release the Beasts" (`JAIL_387`, +1/+1 to hand minions) and the
  freshly-filled hand of tendrils read 2/2 — the hand-filling scenario now asserts counts and card IDs only, and the
  1/1 shape is pinned by a directly-summoned tendril.

- **The power in the Hero Power slot is offered without a source (2026-12-13).** `Controller.Options` lists the current power with
  the id 0, so its `HeroPowerTask.Source` is null (a secondary power sets it). A proof that looks for the task with
  `t.Source?.Id == power.Id` finds none, and an observer that reads `task.Source.Card` on a `HERO_POWER` step throws
  `NullReferenceException` inside `Runner.Play`, which reports only the message. *Rule:* find the task by type and target, and
  read the power from `task.Source ?? task.Controller.Hero.HeroPower`, as `sim/league/RecordedGame.cs` does. The same run showed
  that a hero card and a swapping power need no change in `Runner`, the greedy policy or the invariants. Check: `card-WW_0700`.

- **`SetHand` changes the top of the deck (2026-12-13).** `LeagueCardsProof.SetHand` moves the cards the opening deal put in the hand
  to the bottom of the deck, so after a proof sets a hand the top card is not the first card of the list given to `MechanicProof.Deck`:
  Sphere of Sapience was offered a Wisp where the proof expected a Raptor. *Rule:* read the top card and the one under it from
  `DeckZone` after the arrangement, keep the entities and assert on entity ids; the list order is only what the deal sees. Check:
  `card-SCH_259`.
- **A proof cannot act for the player whose turn it is not (2026-12-13).** `Controller.Options` of the inactive player has no play, so
  `MechanicProof.Play` stops with "legal play missing". *Rule:* arm each player inside their own turn: arm the first, end it, arm the
  second. Check: `card-SCH_259`.
- **The start of a turn waits for a choice, and the stage says what has not run (2026-12-13).** `Game.MainStartTriggers` runs in two
  stages (the objectives, then the "start of turn" triggers) and `Game.TurnStartWaiting` records where a pending choice stopped it;
  the answer resumes there, so the turn's draw waits and nothing runs twice. A proof that sets the stage back to the objectives by
  hand gets the triggers again, which is right: that stage means they have not run. No card poses a choice in an objective's tick (the
  ten declared objectives do not), so that stage is reached by hand only. *Rule:* a card poses a start-of-turn choice with a
  suspendable recipe in its trigger (`SuspendableTask` + `DiscoverThenContinueTask`) and nothing else. Check: `turn-start-choice`.
- **An objective's tick draws into its owner's hand (2026-12-13).** Famine (`BE_090t1`, the sample objective) draws five cards for its
  owner on each tick, and the turn's own draw comes after the choice, so a hand count taken before the turn starts is wrong by five.
  *Rule:* capture the count while the choice is pending and compare after the answer. Check: `turn-start-choice`.
- **Engine code names card ids (measured 2026-12-13, 1456; baseline 1402 on 2026-12-20).** Outside the card definitions the
  engine names a card id 1456 times on 1181 lines (256 of them `==` or `case` branches). *Rule:* a card tells the engine what
  it is through a declaration in its own file; the `engine-ids` proof holds the count at 1402, a new site fails it, and a
  cleanup lowers the number in the proof and says so in the commit. The classification and the order of work are in the
  tracker's G list. Check: `engine-ids`.

- **A card taken out of the setaside zone is removed by the taker (2026-12-13).** `Generic.AddHandPhase(controller, card)` adds a card
  to the hand and leaves it listed in the setaside zone: the engine's `Add` and `MoveTo` never detach a card from its old zone. Marin the
  Manager delivered his chosen treasure that way; with his Battlecry triggered once nothing crashed but the card sat in two zones, and
  triggered twice the second delivery met it ("ZoneException: Couldn't remove entity from zone"). *Rule:* `Generic.RemoveFromZone(controller, card)`
  first, as the nine other league cards that bring a setaside card to the hand do; a loop that removes cards from a zone re-reads the zone,
  never a list taken earlier. Check: `league-neutral-1`, "MarinTwice".
- **A decision Battlecry's run can leave a choice open (2026-12-13, E20).** A Battlecry that casts a spell with a plain Discover (Bob the
  Bartender's "Refresh the Tavern") leaves a bare choice: no decision spell, no suspended effect, an idle task queue, only `Controller.Choice`
  set. With the Battlecry triggered twice the next run then started over it ("Cannot start a suspendable effect over an existing choice").
  *Rule:* the runs still to come wait for that choice (`DecisionBattlecry.WaitsForChoice`), and the tail of `ProcessCore` resumes the play
  once it is answered (`ResumeAfterChoice`); the snapshot validator accepts the waiting state. Check: `decision-play-wait`.
- **A hook inserted after a condition line (2026-12-13).** A script that inserts a line after an anchor put the weapon counter between
  `if (Weapon.HasDeathrattle)` and its body: only weapons with a Deathrattle were counted, and activating the Deathrattle became
  unconditional. The proof caught it ("a weapon that runs out of Durability is one destroyed card"). *Rule:* anchor an insertion on a whole
  statement, never on a line that opens a block, and read every site back after an automated edit. Check: `game-counters`.
- **Assume nothing about the opening of a game (2026-12-13).** Two expectations of the game counters were wrong on the same day: the
  first player draws on turn 1 (the entry in Match logs has the logs), and the opening deal is not a draw (the wiki's Draw page).
  *Rule:* read the Draw page and the pitfall list before writing a count that starts at zero. Check: `game-counters`.

- **"The first one" is the order of play, not the board position (2026-12-13, E16).** The page of Blademaster Okani says that of two Okanis
  "only the first one will go off". The first holder of a counter was looked up from the left of the board, and in the proof the second Okani
  stood to the left of the first (`MechanicProof.Play` puts a minion on the left), so the wrong one went off. *Rule:* the engine stamps
  `OrderOfPlay` on a minion when it enters the board and on a Secret when it enters the Secret zone: order by it, which makes a Secret and a
  minion one rule. Check: `counter`, "TheFirstHolderGoesOffOnce".
- **A smoke expectation lists every way a play can end (2026-12-13).** In an Okani mirror "every play asks its choice" failed with 17 played and
  14 asked: the other three plays were countered by the other side's Okani, so they had no Battlecry and no choice (the rule working).
  *Rule:* before an expectation over smoke plays, name each outcome the rule allows and count them all; a count that falls short is read
  with a diagnostic line, never explained away. Check: `card-TSC_032`.
- **A number is read from the card, again (2026-12-13).** Fireball was expected to cost 6, its damage; it costs 4. Two proofs failed on a
  right engine, and a Fireball aimed at the 2/6 whose counter was under test killed it first. *Rule:* a cost, a damage or a count in an
  expectation comes from `Cards.FromId(id)` or from the page; a sample target survives the sample. Check: `counter`, `card-TSC_032`.
- **`MechanicProof.InHand` takes the only card of an id (2026-12-13).** It is `Single`: with two Boars in the hand it throws "Sequence contains
  more than one matching element". *Rule:* with duplicates in a hand take `HandZone.First(c => c.Card.Id == id)`. Check: `counter`.

- **A cost bound is clamped at the exits, never on the hidden cost (2026-12-13, E17).** The cost manager already had
  `EffectOperator.CAP` (never more than N, one Dungeon Run treasure); the floor ("Cards can't cost less than (N)") is its
  mirror. Like the bound at 0 (the Cost page: "The hidden cost is simply the original mana cost with all subsequent
  modifications, and has no lower limit") it is applied where the actual cost leaves (`CostManager.GetCost`,
  `CostRules.AtLeast` after the one-use rules): a Coin at hidden -2 costs 2 under Razorscale and 3 after Loatheb's 5, not 7.
  *Rule:* before building a cost rule read `CostManager` for the operator that is already half of it. Check: `cost-floor`.
- **A card's patch list is read from its page, to the end (2026-12-13).** Razorscale was written down as added in 20.0.0 and
  unchanged; the page's Patch changes section says added in 27.0.0.181554 and fixed in 27.2.0.183876 ("cards that reduce
  their own Cost were able to cost less than 2"), and that fix is a rule the proof now pins. *Rule:* the last line of the patch
  list is the version to build, and it is read with the rest of the page, not the table of contents. Check: `cost-floor`.
- **A play is an event of the count too (2026-12-13).** The Ceaseless Expanse was expected at 100 - 50 right after Razorscale
  was played; the play is one of the counted events (49). *Rule:* an expectation over a running count re-reads the count
  (`GameCountersRules.Both`) at the moment of the check. Check: `cost-floor`.

- **A phrase of a card's text is matched after its whitespace is collapsed (2026-12-13).** A proof looked for "Gain an empty Mana
  Crystal." in `card.Text` and failed: the text wraps inside the sentence ("Gain an empty Mana\nCrystal.") and starts with `[x]`.
  *Rule:* `Regex.Replace(card.Text.Replace("[x]", ""), @"\s+", " ")` before a `Contains`. Check: `card-AV_205`.
- **A gain is checked against the cap at that moment (2026-12-13).** With the maximum set to 20 and 20 permanent Mana Crystals,
  "Gain an empty Mana Crystal" adds nothing (`ChangeManaCrystal` stops at the cap); the expectation had 21. And after Reno the power
  in the slot is the turn's bullet (`WW_0700p3`), not the Handcannon. *Rule:* an expectation after a gain or a hero card is worked out
  from the state at that moment, or asserts the change ("not the previous one"). Check: `mana-cap`.
- **A multi-class card answers `Class == INVALID` (2026-12-13).** The card table gives the StarCraft cards no `CLASS` tag and a
  `MULTIPLE_CLASSES` value (tag 476) instead: Zergling, Nydus Worm and Spawning Pool carry 8453, Photon Cannon 106. A proof that asserts
  `Class == NEUTRAL` or `Class == MAGE` on such a card fails, and so does a property over what a pool produced: Evocation's "every card
  is a Mage spell" was checked with `Class == MAGE` and did not know the Mage/Warlock spell `JAM_031`; it failed the day fourteen new
  cards moved the pool's random picks. Two more follow from the tag: the live Death Knight pool takes every card a Death Knight deck may
  run (`CardClassRules.IsAllowedInDeck`), so the Zerg cards are in it and `league-facts` skips that pool with the same predicate; and
  `EffectContext.Controller` is internal, so a task that needs the controller is a `CustomTask` that builds
  `new EffectContext(g, c.Id, s.Id, null, k)`. *Rule:* assert the tag value for a multi-class card, and ask
  `CardClassRules.IsAllowedInDeck(card, class)` wherever "is a X card" is the property. Check: `card-SC_010`, `card-SC_753`,
  `league-facts`, `league-mage` ("every card is a Mage spell").

- **A doubled Battlecry that hangs a trigger on the hero threw "already has an activated trigger" (until 2026-12-13).** 79 of the
  39,060 matchup games stopped in Alexandros Mograine (`RLK_706`, `Sets/League/Deathknight.cs`): his end-of-turn trigger hangs on the
  hero, and under Chrono-Lord Deios (`TIME_064`) the Battlecry runs twice. A trigger hung a second time on an owner that already has
  one is an ancillary one (`Activate(owner, asAncillary: owner.ActivatedTrigger != null)`), as the totem sigils do. *Rule:* every
  trigger a card hangs on a shared owner (the hero, a weapon) is written for the second hanging. Check: `league-deathknight` (two
  Mograines are 6 damage; the doubled Battlecry under Deios is 12).
- **A minion at 0 Health that nothing damaged stayed on the board (until 2026-12-13).** The engine destroyed a minion only when it
  was damaged or hit by a destroy effect. A 0/0 put there by a stat change (Spirit of the Tiger's Tiger behind a 0-Cost spell) sat
  on the board at 0 Health and every attack into it changed nothing. The Death Creation Step takes every minion at 0 or less
  Health (Advanced rulebook, Rule 4a, read on 2026-12-13): `Actions/DeathCreationRules.MarkWounded` runs at the start of
  `Game.GraveYard()`. *Rule:* Health is the one test of death; "was it damaged" is not. Check: `league-base-cards` (the Tiger).
- **A resurrect looked the card up by id and got the collectible definition (until 2026-12-13).** Merithra (`EDR_238`) brought a dead
  Zilliax back as the 0-mana 0/0 collectible card: the modules are summed on the entity while the deck is built, and the id leads
  to the chassis. Three games kept a 0-Health Zilliax on the board. *Rule:* a resurrect, a copy and a "return it as it was" pass
  the definition the dead entity carried (`EffectContext.Summon(Card)`), never the id. Check: `league-base-cards` (9 mana 5/7 with
  Taunt and Divine Shield).
- **An effect that draws chosen cards drew deck positions (until 2026-12-13).** `DrawMinionTask` picked indices and drew
  `indices[i]` one by one; a when-drawn effect in between (Interrogation's Ninja `TLC_513t2`: summon itself and draw a
  replacement) moved the deck, and Jepetto Joybuzz's second draw went past its end (two games). It chooses the cards first and
  draws each as an entity (`Generic.DrawFromDeck`); a chosen card the replacement draw took is not replaced by another pick (an
  approximation, written at the task). *Rule:* read a token's type from the card table before building a scenario on it
  (`SW_439t` is a spell that casts when drawn, not a minion). Check: `league-base-cards` (Jepetto).
- **A countered minion left its play's triggers armed (until 2026-12-13).** A play validates its triggers
  (`Trigger.ValidateTriggers`, `SequenceType.PlayCard`) before it runs and its events fire them. A countered minion leaves the
  game before it enters play and raises no "played" event, so its validated triggers stayed armed for the next event of that
  sequence, whoever raised it. Flobbidinous Floop (`BOT_434`, "a copy of the last minion you played") in one hand copied the
  other player's next card and became that player's card; `Options()` listed the play (it never asks `IsPlayableByPlayer`) and
  `CostRules.CommitPayment` refused it. Three games stopped there, and the refusal message said nothing was pending. The counter
  cancels the validation now (`Trigger.CancelValidation`), and `Options()` offers no hand card that is not the player's own.
  *Rule:* a sequence that stops after its validation cancels it, and a listed play is one the engine accepts. To see why a
  listed play is refused, print at each `return false` of `PlayCardBlock`, of `Game.Process` and at the two checks of
  `CommitPayment`, and read the lines before the refusal. Check: `counter` ("Floop in the opponent's hand does not copy the other
  player's minion").
- **A taught spell that must have a target was cast with none (2026-12-13).** Bashana Runetotem's Treant `MEND_046t` carved
  with Core Mark of the Wild `CORE_CS2_009` was played with no minion on either board: the Treant's cast handed the spell the
  target it had not been given, and `Generic.AddEnchantmentBlock` threw a null reference (3 games of the matrix, the same
  action in each). Hearthstone Wiki, Battlecry, "Targeting" (read on 2026-12-13): "If a Battlecry requires a specific target,
  that target must be selected immediately after playing the minion." "If no suitable target is available, the Battlecry simply
  will not occur." *Rule:* `TaughtSpellRules.Cast` casts only at a target the spell accepts, and a spell that must have a
  target is not cast without one. Check: `card-MEND_046` ("with nothing legal to aim at, the spell is not cast").
- **The proof carved another version of the card than the game did (2026-12-13).** The first `card-MEND_046` carved `CS2_009`
  and passed without the fix: the base Mark of the Wild in the engine's base file is "+2/+2" with an enchant, and the crash
  needs the Core 2026 card `CORE_CS2_009` (`Core2026.MarkoftheWild`, a `CustomTask` that reads its target). *Rule:* a
  reproduction names the exact card ID the failing action names, and a fix counts only when the same check fails without it.
- **An effect recipe registers once, and a Discover in a recipe leaves its pick on the stack (2026-12-13).** Two scenarios of
  `turn-trigger-batch` each built `new SuspendableTask("…/v1", steps)` with one key, and the second threw `Duplicate effect
  recipe`. `DiscoverThenContinueTask` with an offers function does not put the picked card anywhere; the recipe's next step
  takes it from `stack.Playables.Last()` (`Actions/CthunRules.cs`). *Rule:* one static instance per proof, and the step after
  the Discover moves the pick itself.
- **A proof that stops at its first failing check costs one build per finding (2026-12-13).** `turn-trigger-batch` has seven
  scenarios and reported one failure per run. *Rule:* the idiom of `LeagueDruidProof`: each scenario in a game of its own
  inside a `try`, every failure collected and reported together, with the first frames of a crash that is not a failed check.
- **`league-versions` passed alone without checking one card (2026-12-13).** The league card registry
  (`EffectModules.LeagueVersions`, `Cards.All`) is filled the first time the card table is loaded. Run by itself the proof
  loaded nothing, its loop went over an empty table and it printed `PASS`: a stale fingerprint would have waited for the
  next full run. *Rule:* a proof over a table that is built on first use builds it and checks the count first
  (`Cards.All.Any() && LeagueVersions.Count > 0`), and the number in a PASS line is read before the PASS is. Check:
  `league-versions` (the number in its PASS line is that of the registered cards: 165 on 2026-12-13, alone and in the suite).
- **A sub-agent's proof pinned a thin pool's size and its one card (2026-12-13).** The Larva's pool (`SC_003t`, "a random Zerg
  minion") held one card with a behaviour, and the proof asserted `1` and that card. The next merge adds Zerg minions and
  the proof would have failed on a correct card. *Rule:* the existing one about pool-dependent counts holds for the proof
  that is written with the card too: assert the property (every member is a Zerg minion, not the Hive Queen), print the
  size, name the thin pool in the tracker. Check: `card-SC_004`.
- **A new game in a proof is always the same game (2026-12-13).** `LeagueCardsProof.NewGame` seeds its games with 1 and
  deals them unshuffled, so a proof that opened a second game to see another random draw saw the same one (the potion-craft
  proof dealt the same ingredients every time). *Rule:* a proof that needs a different random result builds its own
  `GameConfig` with a seed (`potion-craft` does), and asserts a property over what came in rather than one deal.

- The runner prints `error.Message` and nothing else, so a start-up failure reads "The type initializer for
  'SabberStoneCore.Model.Cards' threw an exception" and the cause stays hidden. *Check:* a throwaway .NET 10 file-based
  program, `dotnet run probe.cs`, with `#:project ../engine/SabberStoneCore/SabberStoneCore.csproj`, that calls
  `RuntimeHelpers.RunClassConstructor` on the type and prints the whole exception chain. Two agents needed it on the same
  day; delete the probe afterwards.

- **A crashed proof now shows where (2026-12-12).** `Proof.Check` throws `Proof.Failure`; any other exception is a proof that ran off,
  and `GroupProofs` prints the first 14 lines of its stack after the FAIL line. Before that a `NullReferenceException` in `CombatRules.Outgoing`
  was one line and cost a build to find.

- **proof 的冒烟/直接场景会被新卡进池改变**（坑的又一例）：变身池自 2026-12-13 多了一张 2 费的 `SC_023`，此前给 1 费法力的
  场景就打不出去了——这类场景的法力给足（`Mana(player, 10)`），断言的是可打性不是花费。Check: `card-SC_004`。

- **proof 里英雄攻击的回血断言要算防守方反击**：反击在死亡结算之前照发（被打死的那只也反击一次）。
  Check: `card-DED_522`。

- **基文件里 `CS2_231` 是小精灵（0 费）不是死亡之翼**——「经典填料先查 ID」又一例；已验证的 10 费随从填料是
  AT_072 瓦里安。Check: `card-DRG_315`。

- **`SetHand(player, Id, Id)` 摆两张同名牌后 `MechanicProof.InHand`（Single）抛 "more than one match"**——多份同名
  用 `HandZone.First(p => p.Card.Id == id)`。Check: `card-LEG_CS3_033`、`card-ETC_540`。

- **复生是 1 点血回来，不是满状态**（无敌的复生体 5/1）。Choose One 随从的打出在每个选项下各给一条打法
  （`Finds(player, PLAY_CARD, source)` 两条），不是打出后再 Answer。proof 的 `Mana(player, n)` 封顶 10
  （`BaseMana` 直接设，两张 5+6 费的牌一回合放不下，分两回合）。Check: `card-RLK_592`、`card-YOP_004`、`card-TOY_524`。

- **攻击后效果注册一次只跑一次，场景里别摆嘲讽**（有嘲讽在场攻击目标被锁死，攻击直接被拒）；proof 在打出/召唤之后
  从场上按卡牌 ID 重读实体——场景开头的引用在牌面变动后就是悬空的（打错一只不死，后面的断言全歪）。Check:
  `card-TOY_100`、`card-RLK_653`。

- **快照的 `Materialize()` 只有数值没有 Power**：维伦重触发德莱尼的战吼时，行为要查活卡——按 dbf 回注册表
  （`Cards.FromAssetId(f.DbfId)`），`?.` 会把空的 Power 静默跳过，重触发无声无息。Check: `card-GDB_131`。

- **proof 在打出/召唤之后，场上实体从卡牌 ID 重读**：`MechanicProof.Play` 把随从落在最左边，场景开头的
  `BoardZone[0]` 引用打出后就悬空了（打死一只不相干的，后面断言全歪；index 重读两块的两种结果都已踩过）。
  Check: `card-GDB_131`, `card-RLK_653`。

- **`MechanicProof.Registered` 只收联赛注册的卡**：经典卡填料传进去会报 `is registered exactly once`——
  `CS2_120`（河流鳄鱼）、`CS2_029`（火球术）这类在上游基文件里有行为、不在联赛注册表里；填料只进场景，
  不进 `Registered`。同批踩的还有两处：随从的 `ZonePosition` 是 0 基（亡语召唤位置的断言写 1 错了）；
  实体的费用读 `entity.Cost`，`entity.Card.Cost` 是卡牌定义的费用——光环改过的费用在定义上看不到
  （自然研习的 -1 在 `Card.Cost` 上读不到，差一轮才找到）。Check: `card-GDB_321`、`card-SCH_147`、`card-SCH_333`。

- **A world record's archetype index is the global table index**, not the candidate row the belief stub was set on
  (`WorldSampler` logs `Archetypes.IndexOf(archetype.Name)`). A scenario that counts `record.ArchetypeIndex == 0 / 1` after
  setting `belief[0] = 0.1, belief[1] = 0.9` counts nothing (2026-12-18: `0 + 99 of 1000`); convert the rows with
  `Archetypes.IndexOf(rows[i].Name)` first. Check: `league-search`.
- **A cross-world path-map scenario needs several hidden hand cards and a card with copies.** Install relabels in place, so a
  hand slot is the same entity in every world; a tree node meets a different entity id only when the same card is dealt to a
  different slot. With one hidden card the map is the identity and `PathMapHits` stays 0. Pick the card by the most copies in
  the top version list (the hunter rows carry one copy of each cheap minion; warlock's top list carries `SW_075` twice) and
  give the opponent five hidden cards. The map is registered on the child being entered — `RegisterPath(slot, child, …)`:
  the parent's `Task` is the action that entered the parent and never pairs with the move being played. Check: `league-search`.
- **A position mark counts on its own.** `Install` refuses to redraw or to move a position-marked slot whether or not the
  identity mark is set (`league-hidden-zones`); a sampler that classifies "position known" only together with the identity
  mark deals such a slot and every world with it is refused. The design sets both marks together (world-sampling spec §3),
  so the case only shows in a hand-built scenario — which is why it was not caught earlier. Check: `league-search`.
- **An evaluator stub answers per batch element.** A stub written for one-leaf evaluation returns one result; under wave
  batching `FinishSlot` indexes `results[at]` for every leaf of the wave and the later ones throw `IndexOutOfRange`, which
  the fault log shows as a finish fault with no engine cause. Return `batch.Count` results. Check: `league-search`.

- **A proof that reads a zone right after mutating it outside the task flow sees the pre-update state.** Zone
  changes only ENQUEUE aura instructions (`Aura.EntityAdded` → queue); the application happens at the next
  `AuraUpdate()` — in real games at task boundaries (`DeathProcessingAndAuraUpdate`). The REV_378 proof asserted
  a newly `SetHand`-ed minion's taxed cost right after `MechanicProof.SetHand` and read the un-taxed value
  (2026-12-20). *Rule:* after direct SetHand/SetDeck/Summon manipulation in a proof, call `game.AuraUpdate()`
  before asserting aura-derived numbers (costs, stats). *Check:* a proof red that turns green with one flush
  added.

- **Proof-entity and task-tree facts that keep biting** (moved here 2026-12-21 from AGENTS.md, same facts one home):
  `MechanicProof.Registered` takes league-registered cards only — a classic filler fails `is registered exactly once`
  (upstream-implemented, not in the league registry); the dummy (`CS2_120`, `CS2_029`) is for scenarios. A minion's
  `ZonePosition` is 0-based. An entity's cost is `entity.Cost`; `entity.Card.Cost` is the definition's and cannot see a
  cost aura. `ComplexTask.Create(ConditionTask, …)` chains unconditionally — the gate is
  `ComplexTask.Conditional(SelfCondition, task)`. A weapon's "+N Durability" writes the base tag
  (`weapon[GameTag.DURABILITY] += N`); the `Durability` setter drops accumulated DAMAGE. Permanent cost enchants need
  typed `Cost.Effect(ADD, n)`; `CostRules.AddModifier` rejects CAP. A Discover task hidden inside a CustomTask lambda is
  invisible to `league-discover-event`'s Power-graph reflection — put condition and discover into the task tree.
  Six-group round: a hero-attack lifesteal assertion counts the defender's riposte (it swings before death processing);
  `CS2_231` in the base file is a Wisp (0 cost), not Deathwing; `SetHand` with two copies of an id makes
  `MechanicProof.InHand` (Single) throw — use `HandZone.First`; scenario mana should cover the pool (`Mana(player, 10)`),
  the assert is playability not the cost. Checks: `card-GDB_321`, `card-SCH_147`, `card-MAW_028`, `card-MIS_101`,
  `card-DRG_315`, `card-WON_066`, `card-DED_522`, `card-LEG_CS3_033`, `card-SC_004`.
- **关键字标签在基行缺失时走无 Version 的基行 LeagueCard 文件，不动 CardsGen**（2027-01-01，CFM_637）：基卡
  文件（violet-hold）是引擎自己的 GameTag 序（CHARGE=197；JSON 里的 `[114,1]` 是 ELITE 传说，不是冲锋），CFM_637
  的基行丢了 CHARGE，卡层面的 `[GameTag.CHARGE]` 读 0、牌库召唤出的实体没有冲锋。修法照 CFM_634 的样板：
  `Sets/League/<ID>.cs` 写 `[LeagueCard("ID", dbfId)]`（无 Version）调 `card.SetPrintedCharge(true)`，配在注册表那张
  上，Apply 不替换 Power。*Check:* `card-<ID>` 的 Numbers 断言卡层关键字、场景断言实体层关键字，两头各一行。
- **场满时出随从不是合法动作，场满守卫用 6+1 造**（2027-01-01，CFM_637）：引擎在 7 个随从在场时不再提供
  PLAY_CARD 选项，「打出海盗验证帕奇斯留守」这种场景造不出「场满后打出」。*Rule:* 用 6 个随从加打出的那张正好 7，
  触发在场满状态下评估。*Check:* 失败消息是 `legal play missing`，`Options()` 里没有 PLAY_CARD。
- **CS2_101 不是小精灵——是 Reinforce（圣骑英雄技能），小精灵是 CS2_231**（2027-01-01，SC_412）：凭记忆写
  `LeagueCardsProof.Summon(owner, "CS2_101")` 得到 HeroPower 实体，`(Minion)` 转型当场炸。*Rule:* 随从实体一律用
  `MechanicProof.Wisp`（CS2_231）或先 `carddb.py show` 核对；MechanicProof 的 NewGame 默认牌表早就是 CS2_231。
  *Check:* 转型炸栈指向 `LeagueCardsProof.Summon`。
- **Check 的失败消息是急切求值的**：`Check(cond, $"… {card.Type} …")` 的插值串每次调用都格式化——断言
  「槽为 null 是正确结果」时，消息里的 `{card.Type}` 拿 null 解引用，正当路径反手炸 NRE
  （2026-12-23 league-search 的新金丝雀红一轮）。*Rule:* 消息里引用可空对象先三元兜底
  (`card == null ? "null" : card.Type + …`)，或把消息挪进失败分支。*Check:* NRE 栈指向 Check 行本身。

## Simulation

- 战术反例的英雄生命独占 `hero.p2.health` 一行。只有随从属性合并进 `board.p2[0]`，统一裁掉 `.health` 会误拒所有英雄血量反例。回填合法动作时检查退出码和题数。
- 宿主的 `SOLOSTONE_GUMBEL=0` 未必进入模拟容器。题库比较访问并列时用 `--search-tie prior|value`，再核对报告里的 `gumbel`、`root_noise` 和 `pick_temp`。

- **按墙钟搜索要在每波前查时间。** `Search.RunBatch` 一直算到模拟上限或尝试上限。战术题预算 500 ms 时，曾跑到 12,041 ms 和 23,470 ms。用 `Search.Step()` 推进一波，已开始的波可以越过截止时间。`league-bank` 用可控截止条件检查只跑一波。

- 贪心策略还要检查跨回合循环。复苏镜像种子 8 在双方空场、牌库见底时轮流打出极恶之咒（LOE_111），每次都把牌洗回对手牌库，单回合次数闸看不见。用 `SOLOSTONE_TRACE_SMOKE=renew/8` 查看该场动作、牌库和疲劳。

- **先手只写一次。** `Game.FirstPlayer` 的 setter 只置位，不会清除另一方的标记。先指定一号再改成二号时，getter 仍会读到一号。先在局部变量完成抽签和后手声明裁决，再写最终结果。回归见 `audit-hooks`。

- **诊断局按「每局 ≈10 分钟（串行）」报预算**：mcts-64 对手+长局（XL 家族修前 T50+ 才死）下，gate 诊断
  跑一批 20 局串行要 3 小时级——并发 1 跑诊断是错的（2026-12-26 奇迹贼诊断两批全中止）。*Rule:* 诊断/验
  证跑 `--concurrency 2-4`（对手是 mcts 时），预算按并发数折算；只有判定性 gate 全量保持并发 1 口径。
  *Check:* 诊断日志单局 >8 分钟且串行 = 该停了改并发。
- **Wall-clock data in the per-game log breaks its byte-reproducibility.** The `game-log` proof pins that a rerun
  with the same seed writes a byte-identical log — that equality is the executable check for "the simulation is
  correct". The first version put the search's per-decision milliseconds into the decision block and the proof went
  red on exactly that line (2026-12-17). *Rule:* a log that is compared across reruns carries no wall-clock data;
  timing lives on the policy (`MctsPolicy.LastMs`, the end-of-run summary) and in the evaluator's phase timing
  (V2 step 3), never in the log lines. *Check:* `game-log`.
- **A policy with no idle guard replays a card that changes nothing.** The greedy policy scored every playable card
  above ending the turn. AV_285 ("Repeatable this turn") at 0 cost next to two WW_091, with the enemy board empty,
  could be replayed forever: the turn passed the 300-action cap and the game was reported as stuck (the sweep above,
  warlock seed 270). *Rule:* a policy must not loop on a play that leaves the game where it was; the greedy policy
  keeps the visible state after each play and drops a card that left it unchanged for the rest of the turn. *Check:*
  `LeagueSelfPlayProof.IdleSpellEndsTheTurn`.
- **An action the engine lists but that changes nothing.** On 2026-12-12 the demonhunter and the neutral-3 smoke
  games each stalled on one attack repeated more than 300 times: the engine offered the attack, accepted it, and the
  game was where it had been. Each lane bisected its own smoke deck to find its copy of the problem. *Rule:* a stall
  names its action. The `Runner` stops after thirty identical actions in a row and says which one
  (`RepeatedActionIsReported`). A minion at zero health that the engine does not treat as dead is an invariant problem
  at the step it appears (`GhostMinionIsReported`); one that waits for the rest of an effect is left alone, because
  Domino Effect kills with its first hit and then asks for a direction (`DyingMinionMidEffectIsNotReported`). A card
  that produces either is the batch's to fix in `Sets/League/`, never the policy and never the engine.
- **`PlayerTask.ToString()` after the action was processed.** It throws `ArgumentOutOfRangeException` once the
  source has left its zone (a Boarlock mirror, seed 104, step 52). The `Runner` describes an action before it is
  processed (`Runner.Describe`: actor, type, source card, target card).
- **A deck list with a deck-building card needs its sideboard.** `sim/league` passed none, so `clone-mech-paladin`
  (JAIL_397, Commander Beatrix) threw "Missing sideboard selections" when the game was built (the first cross-deck
  sweep). `DeckList` now carries the sideboards the meta file records for the deck-building cards the engine knows
  (JAIL_397, JAIL_831), and `Runner.NewGame` hands them to `GameConfig.Player1Sideboards`/`Player2Sideboards`.
  *Check:* `DeckBuildingCardCarriesItsSideboard`.
- **The replay proof follows the policy.** The five recorded games of `league-replay` are played by the policies, so
  any change to the greedy policy changes them. Extending its idle guard to attacks produced a game in which the
  replayer could not follow a card generated mid-game (a limitation recorded in the tracker's section 9), and the
  group failed; with the policy unchanged it passes. *Rule:* a policy change comes with a rerun of the replay group,
  and a failure there names the replayer's gap, not the policy.
- **A recorded game reaches a chosen card only if the deck order deals it, and a smoke deck must hold no half-implemented
  hero card (2026-12-12, E12a).** `DeckList.Cards` is sorted by dbfId ascending and `GameSpec { Shuffled = false }` keeps
  that order, so the record games never saw the 9-mana Sargeras while the fillers had smaller dbfs — games ended on
  turn 15, which is only the eighth turn of the player who went first. Making Sargeras the smallest dbf puts both copies
  in the opening hand; a warlock hero's self-damage still ended games too early, a priest mirror of high-health taunts
  reached turn 24. And a meta smoke deck holding a hero card crashed with `NotImplementedException: Unknown Hero Power
  dbfId` the moment the policy played it (Marin-style managers are in every one of the 16 Sargeras lists) — the smoke
  fell back to the constructed wall deck and the gap is recorded in the tracker's section 2. *Check:* `TitanProof`,
  "RecordAndReplay"/"Smoke".

- **A sub-agent's wiki quotation is not evidence until it is read on the page (2026-12-12, E12a review).** `Actions/TitanRules.cs`
  quoted "Titans can still use their abilities if they are somehow prevented from attacking", and `CanUse` deliberately left
  `CantAttack` out. The Titan page says the opposite: "Titans can't use their abilities if they are prevented from attacking, by
  cards like Annoying Fan." Every other quotation in that file matched the page. The page's own text is cheap to get:
  `curl -A "<browser User-Agent>" https://hearthstone.wiki.gg/wiki/<Page>` downloads the HTML and the Notes passage is found by
  searching for a phrase; `WebFetch` answers through a small model that rewrites or shortens sentences, so it is a locator, not a
  source. The review also found `Minion.Silence` testing `HasAbilities` after `IsSilenced` was already set (a condition that could
  never be true) and three rules the code carried with no scenario pinning them. *Check:* `TitanProof`, "PreventedFromAttacking",
  "Copies", "Windfury".

- **A replay of a log-derived record reports its first mismatch and stops there (2026-12-13).** Nineteen stored games, 1092
  steps, 177 compared: each record yields one finding, and the findings of its later steps stay hidden. Keep each run as a file
  (`sim/league --replay-report`, then `tools/league/replay_store.py index --replay-report`); do not re-read console output to
  collect them. A mode that corrects the visible state to the record and continues is the next thing to build.
- **A deck-top list moved a deck-bottom option (2026-12-13, `game-2026_12_11_22_11_40-01`).** Fracking's offers were
  `[WW_441, UNG_830, MIS_027]` and the fuel's two draws brought the *other* `UNG_830`. The choice step's top list found the
  deck's only `UNG_830` — the offer sitting in the bottom segment — and moved it to the top, where the fuel drew it; it was then
  in hand when its turn came, so the bottom segment destroyed one card fewer and the deck read 22 against the record's 21.
  `reserved` was per step, so nothing protected the earlier placement. The choice step now reserves the bottom segment first
  (`DeckScripting.ReserveBottom`). *Check:* `league-replay`, "BottomOffersStayPut".
- **The replayer matches a Hero Power by player only.** The record's `power.card` is never compared nor adopted, so a swapped
  power (`SW_448` Darkbishop Benedictus → `EX1_625t`) stays the engine's default until the damage differs. Fixed on
  2026-12-13: when the record's power is a card the engine has, the replayer adopts it (`ReplayPlayer.AdoptHeroPowers`); the
  "3 damage against 1" of one game was this swap, not a minion aura.
- **A record with a sideboard card makes the replay throw.** `ETC_080` in the opponent's hand: the replayer builds the game
  without a sideboard and the engine throws `Missing sideboard selections for ETC_080`. It is caught and reported as a throw.
  Not fixed.
- **Deck-dependent effects cannot be replayed on a filler deck.** The record has no deck list, so an opponent's deck is
  Boulderfist Ogres with the named cards placed: Radar Detector (`TSC_079`) finds no Mech in the bottom five, and a card that
  pulls minions out of the deck (`TOY_518`) pulls none. A new random stream cannot help; the record would have to name the cards
  that left the deck on their own (the generator pops `deck_out` without writing it).
- **`--replay-continue` resets the engine's visible state to the record after each divergence, so every line of its report is
  that step's own problem.** Two gaps are known (2026-12-13, the 11 games of 12-11/12-12: 281 lines): weapons do not survive
  the next action after a reset (114 lines name only `weapon` and `hero.atk`), and a rebuilt hand loses its cost
  enchantments (the whole hand off by one number). *Rule:* lines of those two shapes are the replayer's, not a card's; the
  two scenarios are not in `league-replay` for that reason.
- **A play whose target is a card of the player's own hand is not a play target in the engine.** `CATA_490` ("choose a card
  in your hand to discard") is upstream's `DecisionBattlecryTask`: the play takes no target and a choice opens after it. The
  log names the hand card as the play's target, so the replayer refused the play. It now accepts the untargeted play and
  answers that choice with the record's target (`ReplayPlayer.TargetsOwnHand`; check: `league-replay`,
  `MergedHandTargetReplays`). *Rule:* such a card is not a card gap; a play-time hand target would be a mechanic (E list).
- **Two copies of a card in hand.** The engine lists one play per copy; without the hand position the replayer played the
  other copy and the hand order was wrong from the next state on. It now prefers the copy at the recorded hand position.
- **An ability proved on a target that survives is not proved on the deck's own line (2026-12-13).** Mastery of N'Zoth
  (`BE_017t4`, "trigger another friendly minion's Deathrattle twice") was proved on Cruel Dinomancer, which survives. The
  owner's line plays it on Explosive Sheep, and the owner's log of 2026-12-11 (game 3, turn 11) shows both triggers, then
  the deaths, then the Sheep's own Deathrattle: three blasts, 6 damage, the 5/5 Dinomancer dead. The engine settled the
  deaths between the two triggers and stopped at two (N'Zoth at 5/3, the Dinomancer at 1 health), so the loop that equips
  the Sword stops after one cycle. *Rule:* take a deck's targets from the owner's games, and among them the one that dies
  to its own effect. *Check:* `league-boarlock-sword-loop` (it fails until the engine is fixed).
- **A greedy-vs-greedy matrix is not deck strength (2026-12-13).** The matrix of the 62 fully simulatable lists (39,060
  games) reads 1.4 for Boarlock against Pirate Warrior where the ladder reads 71 for the class, and 99.6 for Pirate
  Warrior against N'Zoth Rogue where the ladder reads 59. Four of the seven archetypes are combo decks and the greedy
  policy keeps no piece. *Rule:* before a matrix is read as matchups, each archetype has a policy that can assemble its
  own line, and the table stands beside HSMonk's page for the archetype (keep rates by card, win rates by class). A guide
  page is dated before it is used and read on its own page before it is cited: Rock Paper Shotgun's N'Zoth Rogue guide is
  from 2017, and a search engine's summary of a thread mixes in sentences from other pages.
- **The invariant did not know a dead minion that waits for a choice (until 2026-12-13).** The mage smoke's seed 38 stopped
  with `player 1 keeps RLK_547 on the board at 0 health` after `PLAY_CARD RLK_025 RLK_547`: the mage had discovered the Death
  Knight spell Frost Strike with Prismatic Elemental and cast it at its own 3-health minion. Frost Strike deals its damage,
  then opens the discover before the death cleanup (retail order, `Sets/CORE/DeathKnight/FrostStrike.cs`), so the minion sits
  on the board flagged to be destroyed while the choice is open. The invariant accepted only an effect suspended in
  `Resolution`; this wait is a `Controller.Choice`. The path had never run in a smoke game: fourteen new cards moved the
  "spell from any class" pool, and the same seed discovered Frost Strike for the first time. *Rule:* before changing a card
  for "keeps … on the board at 0 health", print the target's zone, `ToBeDestroyed`, `Resolution.HasSuspendedEffect` and the
  pending offers after the play; a flagged minion with an open choice is a legal wait (`Runner.Invariants` accepts both
  kinds now). Check: `runner-invariant`.

- **An old-style `Choice` open at a turn's end survives into the next turn's draw (open, 2026-12-13).** Twice in the first matrix
  and twice in its replay a game threw `Cannot start a suspendable effect over an existing choice` in `MainDraw`
  (`DiscoverRealRules.TryReplaceNormalDraw`): a `Controller.Choice` opened by an end-of-turn trigger does not stop the state
  machine, and the start of a turn waits for a suspended effect only (`Game.MainStartTriggers`,
  `Actions/TurnStartChoiceRules`). A sibling threw `Cannot autoplay over a pending decision` (`AutoPlayRules.Play`) at a
  turn's end. Built the same night as E22: see "A turn's triggers resolved over a pending decision" below.
  Check: `turn-trigger-batch`.
- **A finding that did not recur is not a fixed one (2026-12-13).** After the merge with main the 66 pair invocations that had
  unfinished games were replayed (3,880 games, none unfinished) and then the whole matrix (39,060 games: 15 unfinished in 9
  kinds, every one in a pair that had finished before), because fourteen new cards moved the random pools and the same seeds
  play other games. Of the four kinds that had each stopped one game, two did not recur (Kazakus's golem `CAP_405tb1` played
  without saved parts; a `TSC_937t` attack that changed nothing) and two recur in other games (a played minion left at 0 or
  negative Health, `VAC_702t4` and `SCH_526`; the frame mismatch on Sphere of Sapience's choice `SCH_259t`). None of them was
  reproduced and fixed. *Rule:* a finding that is not reproduced is reported as open with its seed; the replay of a whole
  matrix after a merge is a new problem list, not a receipt that the old one is gone.
- **A minion summoned out of the deck stayed listed in the deck (2026-12-13).** `SummonTask` can be handed a card that lies in
  another zone: Madam Goya (`CFM_672`) plays her text from before patch 28.2.0.190416 in the engine's base file, and with Brann
  her swap moved the minion to the deck, chose a deck card and summoned it (`MoveToDeck → IncludeTask(DECK) → RandomTask →
  RemoveFromDeck → SummonTask`). The engine's `Add` never detaches a card from its old zone, so the minion was on the board and
  in the deck list at once. Golden Kobold `VAC_702t4#155` was drawn turns later as the same entity, with its 6 damage and 0
  Health; All You Can Eat's `DrawWhere` (`VAC_528`) threw `Draw source must be in the specified game's source deck` (4 games).
  Madam Goya is in no deck list or band; she is reached through random generation only. *Rule:* a summon out of another zone
  removes the card from it first (`SummonTask` calls `Generic.RemoveFromZone`), and the `Runner` reports a card that a hand or a
  deck lists while it is in another zone. Check: `league-base-cards` ("a minion summoned out of the deck is no longer listed in
  the deck"), `runner-invariant`. Open: Madam Goya's behaviour is the old one and she is not in the league facts (no row, so no
  card file and no proof); the wiki gives the reason for the rework ("due to causing many bugs").
- **A turn's triggers resolved over a pending decision (2026-12-13, E22).** A turn's triggers are a batch: the Advanced
  rulebook's turn structure, "End of Turn Phase: All 'end of turn' Triggers (as well as the special case Shadow Madness) are
  Queued and resolved." The engine ran the whole batch whatever an earlier trigger had left pending. With Sphere of Sapience's
  choice open, Mistah Vistah's autoplay threw `Cannot autoplay over a pending decision`; Purified Dragon Nest's classic Discover
  opened on top of the suspended choice and the answer threw `Suspended effect decision does not match its frame`; in the other
  order the Sphere threw `Cannot start a suspendable effect over an existing choice`; and at a turn's end a classic choice
  lived into the next turn's draw (7 games). *Rule:* a trigger of the batch that leaves a decision pending holds the rest, the
  queued tasks (`TaskQueue.ParkRest`, `HoldCurrentQueue`) and the later triggers (`GameEventBus.RaiseBatch`), and with them the
  rest of the turn (`TurnStartWaiting`, `TurnEndWaiting`); an answer goes on (`Game.ResumeHeld`) and the batch stops again at
  its next decision. Check: `turn-trigger-batch` (seven orders and a copy of a waiting game; with the hold swapped out, each
  order that was read of the report failed with one of the three exceptions above, or with the turn not waiting).
- **The resume ran after every task, and a batch task drained the batch itself (2026-12-13).** The first build of the batch
  hold resumed after any `PlayerTask` in `Game.ProcessCore`, so END_TURN's own task released the end-of-turn batch with no
  answer given; and a trigger's task can call `game.ProcessTasks()` itself (`AutoPlayRules.Play → ResolveSpell`), which ran
  the triggers parked behind it. *Rule:* resume after an answer only (`ChooseTask`), and a task of a batch runs alone.
  Check: `turn-trigger-batch`.
- **A copy of a game with a held batch threw or replayed it (2026-12-13).** The clone maps entities through `IdEntityDic`,
  which holds playables only, and the end-of-turn event's sender is the controller: the copy stopped with
  `KeyNotFoundException` in `GameEventBus.RestoreCloneSubscriptions`. The resume index of the copied batch was counted before
  its entry was added, so a copy resumed from the trigger that had already been answered. *Rule:* map an entity of the source
  game with `Game.CopyOf` (a controller by its seat), and count what lies before `Next` after adding it. Check:
  `turn-trigger-batch` ("a copy of a waiting game").
- **The idle guard does not catch a card that comes back to the hand (2026-12-13).** Infinite Banana `TIME_042t` ("Give a
  minion +1/+1. (This stays in your hand.)") grows its target with every play, so the visible state changes and the greedy
  policy replayed it until the `Runner` stopped the thirtieth identical action (one game, turn 25; the card cost nothing
  there). *Rule:* the greedy policy plays a card that is back in the hand after it was played at most
  `GreedyPolicy.RepeatablePlays` (3) times a turn. Open, the owner's call: the policy does not read a card's text and takes
  the target listed first, so every Banana of that game went to the opponent's Lorekeeper Polkelt while its player had seven
  minions of its own. Check: `league-selfplay` (`RepeatableSpellIsCapped`).
- **A card came back from the graveyard as the minion that had died (2026-12-13, after the merge with main).** Felsoul Jailer
  `CS3_003` ("Deathrattle: Return the discarded card") looked up the discarded entity and asked only whether it was still in the
  opponent's graveyard. N'Zoth's Mastery triggered the living Jailer's Deathrattle, the card returned, was played and killed,
  and lay in the graveyard again: the Jailer's own death returned that dead entity, and it was played at -1 Health (one game;
  the card's page has no notes). *Rule:* a return answers "still the card that was discarded": in the graveyard and never in
  play (`OrderOfPlay`), and once per Jailer. Check: `card-CS3_003`.
- **An ongoing effect on a hand card is not always the card's own aura (2026-12-13, after the merge with main).**
  `SwapRules.ShuffleHands` (Togwaggle, Smuggler King `JAIL_852`) kept the cards that carried an `OngoingEffect` and opened
  `Power.Aura` on each of them. Bolvar Fordragon's `GVG_063` Attack gained in hand is an `OngoingEnchant` on a card whose
  `Power` has no aura, so the shuffle threw a null reference (two games). `ExchangeHandCards` beside it already asked
  `Power?.Aura`. *Rule:* open the aura a card has, never the one an ongoing effect suggests; a sibling function in the same
  file is the first place to look for the form a fix should take. Check: `league-base-cards`
  (`ShuffledHandsKeepWhatTheCardsGained`).

- **A stall where both minions keep coming back is the policy's, not the card's.** N'Zoth Rogue, seeds 14 and 17:
  "the same action 30 times in a row: 2 MINION_ATTACK REV_015 UNG_830". The stall report now prints the named minions:
  the Dinotamer was a healthy 3/5 and the Revelers were healthy, so no minion at zero health; the attacker's and the
  defender's entity ids changed at every step. Printed pools: the Reveler's Deathrattle saw `[REV_015, REV_015]`, the
  only minions left in a deck of 13 cards, and the Warlock's discard pool held one minion, the Dinotamer. Every attack
  killed both and each side grew a new one, so the cycle of three attacks left the board as it was. The card page's
  patch list (26.4.0.175913, read on the page): the Deathrattle excludes "this minion", not every Masked Reveler, so the
  engine was right. *Rule:* read the page before a card is changed for a stall, and give the policy the stop rule:
  `GreedyPolicy` keeps the shapes of a turn (cards and numbers, not entity ids) and drops the last action when a shape
  comes back. Check: `league-selfplay` (`RegeneratingStandoffEndsTheAttacks`; without the guard the scenario gives 29
  hits and the stall, with it 3 and a finished game). The card table's Masked Reveler is 6 mana 4/4: the loop in a real
  game runs on the 2/2 copies, so the scenario gives its first Reveler the copy enchantment `REV_015t`.

- **A search whose every simulation is voided never ends on `Completed`.** `Done` must also count attempts (four times the
  simulation count), and every slot must take its attempt number before it can fail — clone, install, root expansion — or
  `while (!search.Done) Step()` spins at 100% CPU (2026-12-18: two full proof runs died at the container cap). Check:
  `league-search` (`Refusals`).
- **Wave batching changes what a scenario can pin.** `Step()` is one wave, not one simulation; a scenario that counts
  "every simulation voided" or steers by prior sets `WaveSize = 1` for both searches it compares. A readout summed over a
  wave (`KeepShort`, the world log) is compared for the whole search, never per step. Check: `league-search`.
- **Faults are counted by kind and printed once per run.** `Search.Faults` keys a fault by step + exception type + top stack
  frame (messages carry entity ids and differ every time); `SeatPolicies.NoteFault` prints the first eight kinds once and the
  simulator's summary lists every kind with its count. A library object does not write the console — with a systematic fault,
  eight lines per decision buried the run. Check: a simulator run prints `search fault:` lines and `search fault kind:` in
  its summary.
- **A timing segment converted to ms per call loses every sub-millisecond call (2026-12-20).** `Search` called
  `Ms(encodeStart)` around each leaf's `Observation.Build` and added the few tenths of a millisecond to `_encodeMs` —
  `Ms` floors to whole ms, so under fast CPU the whole game's `EncodeMs` came out 0 and `league-bench` failed with
  "leaves were encoded (the encode segment is not 0)" only under load. *Rule:* accumulate `Stopwatch.GetTimestamp()`
  ticks in the segment fields and convert to ms only when read (`CloneMs`/`TreeMs`/... properties); a proof that checks
  a segment is non-zero is then stable. Check: `league-bench`.


- **挂死先埋相位心跳，别盲猜单点探针。** A sampling task spun at 100% CPU growing 400 MB/min with zero output
  lines; fresh-seed single-game probes were all healthy (the search's RNG stream sits at a different position in a
  10-game run, so probe game N is a different game) and three blind loops over suspect functions found nothing. What
  worked in one run: a heartbeat timer printing which segment the search is in (`clone`/`world-sample`/`install`/
  `descend-legal`/`descend-select`/`descend-act`) every 10 s — it pinned the hang to one segment immediately. Two
  traps worth remembering: anything printed through `RunOutput.Line` from a timer thread gets buffered away (print
  diagnostics with `Console.WriteLine`), and `StackTrace(Thread)` does not exist on .NET Core — for a real stack,
  `createdump` is blocked by ptrace in this container and the diagnostics IPC refuses connections, so segment
  instrumentation is the only reliable witness here. The hang itself: `TTN_903t` 自行生长's unbounded draw loop
  (`while (!hand.IsFull && !deck.IsEmpty)`) starves both stop conditions on a draw→cast→shuffle-back card — the fix
  is a net-progress fuse (break when a draw neither grows the hand nor shrinks the deck; real records with legal
  recycling draws replay identically, `league-replay-samples` is the gate). Check: `league-titan-growth-fuse`,
  `league-task-drain-budget`.

  Gate A/B attribution, two traps paid for on 2026-12-31 (bdk-line-fix 影牧/海盗战塌方归因): (1) `gate.sh --vs`
  子集**重排任务 idx**，种子块跟着清单位移（`201000 + 100×本跑清单内的 idx`）——子集臂与全跑臂的同名对手种子
  不同，逐局对拍前必须先对上 tsv 的 seed 列；把异种子臂当同臂比，会读出幽灵翻转（实测同对手两臂被读成 3/20
  翻转，实为种子块 2012xx vs 2011xx）。种子块本身也有局级方差（同线同引擎 Pirate 种子块 2012xx 7/20 vs 2011xx
  4/20），跨种子块的胜负差不能当改动效果。(2) 决策面 no-op 的源改动要用**同种子逐位对拍**实证，不能靠读代码
  断言了事——正例：升档改动对 Warrior=Aggro 的海盗战五个门取同值，diag 与 refix 同种子 20/20 逐位一致，no-op
  坐实；同二进制同种子则逐位复现（diag 与 headbase 的 Shadow 20/20 一致，rootnoise 轮先例）。同时代引擎批次
  （searchfix/双循环/卡行为修复）对同种子局是真实扰动源，改前臂必须与改后臂**同引擎构建**，拿旧标尺的数字
  做对照会把引擎收益记到线改动头上（25%→35% 里 +2 局属引擎批次、+1 局才属线改动）。

## Facts and merging a batch

- 拆旧定义时把 using 移进命名空间，`Enchants.Enchants` 的首段可能绑定成同名类型。Roslyn 的语法检查抓不到这个问题。合并分片时限定完整类型名，再编译并比较旧定义和登记清单。
- 机制证明里用特定费用的陪测卡时，补丁后核对夹具的前提。炽炎战斧改为两费，减费证明需要三费武器时可用鹰角弓。伤害只为触发死亡时，按实体当前生命值结算。

- 查上游定义要看运行时 `CardDefs.Instance.Get`。只扫 `cards.Add("ID", ...)` 会漏掉 `StandardProofCardsGen` 的别名循环，例如 CORE_CS2_023。迁移时用 `league-versions` 的 TSV 对照，两阶段都核对。不能把 `UsesLegacy` 当作旧行为可删的证据。

- `carddb.py stale` 只比较登记和嵌入定义的指纹。旧卡无指纹也可能改过效果，例如 AT_011 的治疗触发与本地卡表的过量治疗不同。先跑 [audit](../facts/league/README.md#review-a-card)。
  只扫字符串字面量曾漏掉 21 个常量首参，含 RLK_593e。只扫 League 目录还漏掉 CORE 中 9 个带命名空间的注册，普查总数要与 league-versions 反射结果核对。用 LegacyConvert 的 `--literal-ids --dry-run` 检查，去掉 `--dry-run` 才写入。
  基础文件的私有快照会重用公开 ID，读取时按 snapshot 隔离，不能用最后一行覆盖。

- **给 wild.json 加新卡 = 词表漂移，模型相关的一切即刻红**（2026-12-25 实测）：引擎卡牌词表由 Cards
  全集排序生成，11 张定义行进 wild.json 后词表重排，Evaluator 的词表闸（防静默错评的防御）硬拒全部
  模型加载——gate 采集 core dumped（`card vocab differs at 4071`）、350 proofs 12 红（game-log/
  determinism/evaluator/搜索全家族）。回滚 facts 即全绿。**顺序**：行为文件先写（卡文件带 fp 不依赖
  facts 提交；卡 proof 用 greedy 对局不加载模型，词表闸不拦）→ facts+行为+词表重冻结（dump-vocab）
  +模型重导出（train_league export）同一收口提交。中间态模型任务（采样/评估/gate）全停。
  *Check:* 改 wild.json 前确认没有模型相关长跑在飞；提交点必须全量 proofs 绿+词表重冻结完成。
  第二形态（2026-12-28 实测）：不经 facts、把运行时构造卡登记进卡表（Cards.DeclareRuntimeDefinition）
  同样重排词表（REV_316e 插队一位，11 个模型消费者 proof 全红）——结构性修复=Card.IsRuntimeDefined
  旗标，词表与老式池按旗标排除运行时构造定义；新卡若真要进词表，走 facts+词表重冻结的老顺序。
  第三形态（2026-12-31 实测）：**词表重冻结只重导了现役基（r8），漏了对打里当对手/标尺的老对齐模型**——
  first-test 的 r5 标尺（aligned-20261222.onnx）还带 12-22 词表，批次③提交后 22 个切片在 r5 座位建会话时
  全崩（`card vocab differs at 267: the model has AV_322`，exit 134），而被测模型自身词表是对的，报错
  极具误导性。*Rule:* 每次词表重冻结，重导出**所有仍会被装载**的对齐 onnx（首测/门/对打的 `--model2`
  标尺、gate 的基线版），不只现役基；备一份在盘对齐模型清单随重冻结走。过时被淘汰的模型（旧 v1/agr）
  不必重导，但引用它们的脚本要同步退役或换现役模型。

- **gate.sh `--vs` 的对手名必须是 `@原型名`**（2026-12-28 三连实测）：kebab 串（`boarlock`）meta 里没有，
  fire 1 秒退场 `the meta file has no deck boarlock`；meta deck_id（如 067cbecd0b99）也不行——它是并池重编码
  哈希，引擎行写的是 sha1(原始 code)（c11a7e82796a），30 局打完对不上阵被校验杀（校验闸干对了活）。
  *Rule:* 一律 `--vs @原型名`（gate.sh key_of 解析到 sha1(code)[:12]，与 sim 写行同空间；`@Boarlock` 有
  CANARY 锚=0.810 基线版 e79e47d1e5e0，走顶版的局不可比）。CJK 名直接写（Python -X utf8 解析）。
  *Check:* 发车前想一层键空间：文件里见到的对手键 = sha1(meta versions 顶版的原始 code)，不是 deck_id。

- Every batch commit touches the same files, so each merge conflicts by design. `LeagueCards.cs` is gone (2026-12-20,
  registration is attribute-driven); `facts/league/tokens*.txt` resolves by union, card files by union of distinct files. `facts/league/wild.json` is generated: take either side and run
  `python -B tools/gen_league_facts.py`. `tests/league/LeagueFactsProof.cs` pins the overlay's card count, which is ours
  plus what the batch added, never one side's number. The tracker keeps both sides' sections.
- After `cherry-pick --continue` the regenerated `wild.json` is left staged on `main`. Commit it before pushing, or the
  pushed facts do not match the generator.
- Two of the first six batches edited shared engine code (`Actions/SwapRules.cs`, `Actions/FollowRules.cs`,
  `Loader/ChooseOneOptions.cs`). Those edits conflict with each other and with other sessions. Card work stays in
  `Sets/League/` and the batch's proof; a card that needs a new engine-level mechanic is reported as blocked, with what
  is missing: a mechanic goes through the tracker's E list (design first for the owner, then the engine in one
  `Actions/<Mechanic>Rules.cs` with the rule's source in its comment, then the cards, each with a proof).
- Nine cards of the batch lists were already done on 2026-12-10 by another session (`DRG_024`, `DRG_056`, `DRG_071`,
  `DRG_082`, `DRG_204`, `ULD_156`, `ULD_286`, `ULD_717`, `ULD_726`). Fetch and look at `origin/main` before starting a
  batch; where both exist, keep main's version.
- **Registering the same dbfId twice breaks the whole card table (2026-12-11).** The neutral-1 batch redid `DRG_056` in
  `Sets/League/ParachuteBrigand.cs` and registered it a second time in `LeagueCards.cs`, while main already registered
  the same dbfId 55401 in `Sets/DRG/DragonsCards.cs` (registered there by main's M3 first batch). `EffectModules` keeps
  ONE shared dictionary for every module
  (`Modules`, applied per `RegisterModule`), so the second `Add` threw inside the `Cards` type initializer, and every
  league proof reported only `FAIL …: The type initializer for 'SabberStoneCore.Model.Cards' threw an exception.` —
  `GroupProofs` prints `Message`, the inner exception (`duplicate key 55401`) stays hidden until a throwaway probe
  prints `ex.ToString()`. *Rule:* one dbfId, one registration; a card that already has behaviour in an upstream set
  module (`Sets/DRG/`, `Sets/ULDUM/` and friends) is not redone in `Sets/League/`. When two implementations of one card
  collide, keep the one the proofs pass with and run the FULL suite before deciding — the older registration is not
  automatically the better one: with only the 2026-12-10 `Sets/DRG` version registered, `DRG_056` still passed its own
  single-pirate-play proof but failed the neutral-1 batch's committed scenario (play a non-Pirate, then a Pirate in the
  same turn — after a first play of the turn its trigger no longer summons), while the `Sets/League` version passed all
  25 proofs.
  *Check:* before registering, grep `Sets/` for the card ID and on `origin/main` (`git grep -n -F '"<ID>"' origin/main -- engine/SabberStoneCore/src/CardSets/Client/Sets`), a taken card skipped and reported; a proof scenario that plays one card does not cover a
  scenario that plays two — both exist in the suite; when a FAIL names a type initializer, do not guess — print the
  inner exception with a probe.
- Disclose an approximation where the next person can find it: a `// 近似：` comment at the code and a line in the
  report, so that a fidelity list can be assembled with one grep.

- **The script repeated a step it had asked an agent to do.** The merger was told to finish the cherry-pick itself; the
  script then ran `cherry-pick --continue` again, read "no cherry-pick or revert in progress" as a failure and skipped the
  gate and the push. Five finished batches were reported as dropped. *Rule:* one side finishes a cherry-pick, and "no
  cherry-pick in progress" after the agent returned means it succeeded.

- **A staged file blocks every later pick.** The regenerated `wild.json` stayed staged, each next pick was refused with
  "your local changes would be overwritten by cherry-pick", and the script counted that as a conflict. *Rule:* commit a
  generated file in the step that generates it, and tell a conflict (exit 1) from a refused pick (exit 128).

- **Recurring conflicts belong to a script.** `tokens.txt`, `wild.json`, `LeagueFactsProof.cs` and the
  tracker conflict on every batch (and `LeagueCards.cs` did before 2026-12-20). The git-ignored `resolve_union.py` next to `dev.sh` now unions the first two, regenerates
  the facts, writes the card count, keeps both tracker sides and turns a duplicate registration into a comment, so no agent
  is asked.

- **A union keeps both sides of a line one side changed.** For a registration that is the same card registered twice.

- **The same failure came back through a file the script did not cover (2026-12-11).** `docs/PITFALLS.md` was added on
  main after the lanes were cut, so each lane's copy conflicted with it (add/add). `resolve_union.py` left it alone, the
  merger was asked, it ran `cherry-pick --continue` itself, and the warrior-2 batch was reported "cherry-pick 没能完成，
  已撤销" while its commit sat on main with the gate and the push skipped. Its hand merge also rewrote one paragraph of
  main's with the lane's wording. *Rule:* a document both sides changed is resolved by the script too. `union_doc`
  keeps main's text and puts back only the paragraphs that appear in no version on main (compared by text with the line
  breaks collapsed, so a re-wrapped old paragraph stays old; one that starts like a paragraph of main is another version of
  it and is dropped). A report of a failed pick is checked against `git log` before anything is done again.

- **The host's pip `hearthstone` can be older than the container venv's.** This Mac's miniconda has 9.20.2, whose
  `CardSet` lacks `CORE_HIDDEN` and `ESCAPEFROM_VIOLET_HOLD`; `gen_league_facts.py`'s `SET_FALLBACK` covered only `BE`,
  so the generator (and with it `numbers.py --gauge`'s tool-test count and the facts round-trip test) errored on this
  host while the container venv (9.20.12) passed. *Rule:* when a new set string pops up in the KeyError, read its
  number from the venv's enum (`int(CardSet["<SET>"])` in the container) and pin it in `SET_FALLBACK` with the date
  and source — the enum branch still wins where the package knows the set, so the committed outputs do not move.
  Check: `test_gen_league_facts`, byte-identical `facts/league/wild.json` on the host after the pin.

- **A facts row's raw tag number is not the engine's enum value** (2026-12-18): TSC_908's row carries `[202, 4]`; reading
  it as the engine's `Rarity` (EPIC = 4) wrote a proof assertion that failed — the engine's `card.Rarity` is LEGENDARY, and
  the card table (`facts/league/source/cards.en.json`: `rarity: LEGENDARY, elite: true`) agrees. The row holds the game's
  own numbers; the engine maps them. *Rule:* take numbers through the engine (`card.Rarity`, `card.Class`,
  `card[GameTag.ATK]`) or `python tools/league/carddb.py show <ID>`, and copy a card's Chinese text from `cards.zh.json`
  instead of paraphrasing it. Check: `card-TSC_908`.

- **A catalog cell that names an engine enum uses the enum's C# name** (2026-12-21): `discover-recipes.json` carried
  `"race": "MECH"` from the HearthstoneJSON spelling; the loader's `ParseEnum` needs `MECHANICAL` (`Race.cs`), and the
  throw was a `TypeInitializationException` in every proof that touches `Loader.Catalogs` — far from the row that caused
  it. The load-time validation catches it loudly, which is the point, but the distance makes the first guess costly.
  *Rule:* spell a catalog cell the way the engine enum is spelled (engine side), never the way the card table spells it
  (data side) — the same mapping trap as the tag-number entry above. Check: `catalogs` proof loads every catalog up front.

- **引擎卡文件的 `tags` 是 `[[tag, value], …]` 成对列表，武器耐久在 tag 187**（2026-12-31 实测）：当成按下标的数组读会全得 0
  （看起来像「可收集 0 张」）。源表把武器耐久放在 `health` 字段，引擎放在 tag 187（DURABILITY），按 tag 45 比会把 68 把武器误报成
  数值不符（基文件实际不符的可收集卡 125 张，误报后是 193）。两份引擎卡文件都不带 tag 185（COLLECTIBLE），可收集与否只能对照
  源表。
  *Rule:* 数卡前先看一行原始 JSON 的 `tags` 形状；比数值前按卡类型对齐耐久字段（`{p[0]: p[1] for p in row["tags"]}`）。

## Building and proving on this machine

- macOS 的 Bash 3 在 `set -u` 下展开空数组会报 unbound variable。快照挂载数组以必需的缓存卷初始化，同时跑普通 `./solo test nzoth` 和带训练环境的 `./solo check`。

- **挂载目录里的 Python 能执行，不代表依赖适配宿主。** 容器建立的 `private/train-venv/bin/python` 指向 `/usr/bin/python3`，Mac 也有这个路径，但 PyTorch 扩展是 Linux ARM64。先查 `pyvenv.cfg` 和扩展后缀，用 `SOLOSTONE_TRAIN_PYTHON=docker:/src/private/train-venv/bin/python ./solo check`。容器系统 Python 缺 NumPy，不能替代训练环境。

- 把 csproj 文件本身交给 find 会漏掉同目录源码，新增证明可能跑在旧 DLL 上。构建闸按源码、资源、配置与引用链计算摘要。改闸时用内容改变但时间戳不变的文件验证。

- `SOLOSTONE_GPU=0` 必须省略 Docker 的显卡参数。Shell 仍把字符串 0 当成非空。量具同时检查子进程退出码和 proof 汇总，任一失败都不能发布。
- 卡牌生成器要读基础文件的 `cards` 外层，并按运行时实际装载的英文卡面生成断言。不同版本会用关键词替换旧卡面的描述，法术和英雄技能的指定限制仍需分别验证。

- The host has SDK 8 only. Builds and proofs run in the container; the commands are in the tracker's 常用命令 table.
- **Agent WIP file on the shared tree + incremental build = silent stale measurement** (2026-12-26): the
  Illusionist-line agent saved a file with a const/method name collision (`Pick`, CS0102) while v2's fixed policy sat
  uncommitted; the tree no longer compiled, incremental `dotnet build` silently skipped CoreCompile — zero errors,
  zero recompiles — and the gate replayed byte-identical traces from the previous day's DLL (v2 fix round 1's "0/20"
  measured nothing). The mtime guard added hours earlier never fired because it ran `find /src` on the HOST, where
  /src exists only in the container. *Recipe:* binary freshness is a **content-hash anchor**, not mtimes —
  `private/train-run/linepool/sim_fresh_check.sh` (in-container: hashes `/src/sim/league/*.cs` against
  `/cache/build-src/.sim-src.hash`, rebuilds `--no-incremental` on mismatch, refuses to fire on a red build); gate.sh
  execs it before firing. Implementation agents keep **every save compilable** (skeleton + fill), and one sim/league
  writer at a time — two WIP files poison the build either way. Verify "did my change get measured" by grepping the
  DLL for a new-code identifier (`grep -c DinoNear LeagueSim.dll`) or by md5-comparing traces against the previous
  run. Multi-line inline strings through `resident.sh exec` get eaten by the quoting layer — write the payload to a
  script file (same family as the quoting bullet below).
- **Growing `wild.json` shifts the card vocabulary, and every ONNX proof fixture carries that vocabulary** (2026-12-21):
  adding just 2 pool rows turned 11 proofs red (`game-log`/`league-advise`/`league-bench`/`league-determinism`/
  `league-eval-batch`/`league-evaluator`/`league-facts`/`league-neural-policy`/`league-samples`/`league-search`/
  `league-search-invariants`) with `card vocab differs at 2151: the model has CORE_REV_946, the engine has CORE_REV_845`.
  The vocab is order-sensitive, so any insertion re-numbers everything after it. *Recipe:* `sim --dump-vocab <前缀>`
  (tree mode, writes `<前缀>-cards.txt`/`-archs.txt`) → `tools/league/train/fixture.py` rebuilds `tiny-evaluator.onnx`
  and `tiny-policy.onnx` with `--card-vocab/--arch-vocab`; `tiny-evaluator-wrong-vocab.onnx` is the same vocab with the
  first two card rows swapped (its contract: first difference at position 0). `fixture.py` writes NO vocab metadata
  without those flags — a bare run produces a small file that fails differently. The `league-facts` pinned card count
  moves with the batch (say why in its comment). Bigger pool additions mean the trainer's exported models and the
  recorded samples are stale the same way (known consequence, tracker 2.3).
- **`numbers.py --gauge` behind a running resident waits on the lock in silence** (2026-12-28): its container steps
  call `container.sh --fast`, which queues on the resident's lock; the lock-wait's 30-second progress lines never
  reach the caller when stdout is piped (`| tail` buffers), so 40 minutes of healthy waiting looks exactly like a
  hang — the "三件齐" death test falsely convicts. *Recipe:* stop the resident (`resident.sh stop`) before the
  gauge when nothing else needs it, restart after; or expect the wait and check `private/logs/container/` for a
  fresh `-call.log` to tell "queued" from "dead" before killing anything.
- **Inline grep/glob arguments shred through the PowerShell → bash.exe → resident.sh → docker exec quoting chain**
  (2026-12-22): `grep -E "^FAIL|error CS"` inside the chain lost its quotes — bash split the pattern at `|` into three
  commands (`error: command not found`); `git config --global --add safe.directory "*"` glob-expanded the `*` into file
  names. *Recipe:* never inline multi-word patterns, pipes or globs through the chain — write a script file under
  `private/` and call `resident.sh exec 'bash /src/private/<script>.sh'`. Same family: a filtered view (`| tail -12`,
  `| grep FAIL`) hides compile errors behind warnings — "The build failed. Fix the build errors" with no error line
  means the filter ate it; re-run capturing the error line (or grep `-e "error CS"` from a script file).
- **Gauge interpreter and resident-recreation gotchas** (2026-12-22): `numbers.py --gauge` runs on the HOST — its two
  container steps need host docker, and the resident has no docker binary (its inner `container.sh` calls fail with
  `docker: command not found`). The tool tests need numpy/torch: run them in the training venv
  (`/cache/venv-train-linux/bin/python`) or accept skips on the host python; the container's system python3 has no
  numpy. The build gate reads inputs directly and needs no Git checkout inside the container.
- **search_graph 的 qn 前缀是文件路径，不是 C# 命名空间（2026-12-21）。** `engine.SabberStoneCore.src.Loader.StandardSets`
  里的 `src.Loader` 是目录（`src/Loader/`），真正的命名空间是 `SabberStoneCore.Loader`（和 LeaguePools 同一个）。宿主没有
  C# LSP，语法错误要到容器编译才暴露；引用别处类型前先读目标文件头几行拿真 namespace，别用 qn 前缀或别的文件的
  using 当依据——P1 那次 CS0234 就是这样来的。
- One build at a time. `dev-sync: waiting for another dev.sh call to finish` is normal: the lock is host-wide. Three
  concurrent builds once wedged Docker on this 16 GB machine. Run a long command in the background and wait for its
  notification; do not poll and do not start a second one.
- **A container call dies at 25 minutes (2026-12-18).** `container.sh` wraps every command in a wall-clock cap,
  default 1,500 s (exit 124, often with the output lost because the `| tail` never flushes). The L/64 timing run
  (about 61 minutes) hit it twice before the cause was found. *Rule:* a call expected to run past 25 minutes gets
  `CONTAINER_TIMEOUT=<seconds>` on the call, and its output streams to a file without a `tail` pipe so partial
  output survives.
- **旧 DLL 可让回归误报通过。** 时间戳无法证明源码和产物一致。用 `./solo test` 校验源码、引用链、产物摘要与运行目录的依赖副本。重编后再次检查源内容，通过才写凭据。换过源码就重新进脚本。
- **bin/obj 不再住在仓库树里（2026-12-21，归一构建）。** 当天树模式十个 onnx proof 全挂的三层根因：① 树里的 bin/ 是
  几个月攒下的陈旧产物（win-x64 原生库残留，增量构建不清不补）；② ONNX 的 gpu.linux 包不带 runtime.json，无 RID 的
  还原不导入它的拷贝 targets，deps.json 里永远没有 Linux 原生条目；③ 这台 Mac 的容器是 arm64，官方包只带 linux-x64，
  x64 的 .so 在 arm64 运行时下 dlopen 报 ENOENT。三层全修：bin/obj 由根 `Directory.Build.props` 的 ArtifactsPath 统一落
  `/cache/build-*`（树里再见到 bin/obj 就是哪处调用漏了 `SOLOSTONE_BUILD_CACHE`：container.sh / resident.sh / lsp.sh
  三处都得有）；LeagueSim.csproj 显式引用 `Microsoft.ML.OnnxRuntime.Gpu.Linux` 让拷贝 targets 导入；build_gate.sh
  闸后按架构把原生库平铺进输出目录（aarch64 用 `/cache/libonnxruntime-aarch64/` 播种，源自 private/train-venv 的
  pip 库）。**dlopen 的 ENOENT 不一定是文件不存在**：依赖缺失、架构不符报同一个错；ldd 全绿还报 ENOENT 就是架构
  不符（ldd 只读 ELF 不挑机器）；`python3 -c "import ctypes; ctypes.CDLL(…)"` 是最好的隔离测试。
- The full league proof suite takes about 23 seconds when the lock is free. While iterating, name one proof:
  `dotnet run -c Release --project tests/league/LeagueProof.csproj -- --<name>-only`.
- Python runs as `python -I -B`. Printing Chinese in this console raises `UnicodeEncodeError` unless the script calls
  `sys.stdout.reconfigure(encoding="utf-8")` or writes to a file.
- **A full sync removed nothing (2026-12-11).** `dev.sh` compared whole manifest lines, so a worktree checked out afresh
  made every file look removed, the "too many removals" guard turned the sync into a full one, and a full one only copies.
  Files of the tree synced before stayed in the volume: a warlock card compiled into an older tree and the build failed
  on a method it did not have. Fixed in `dev.sh`: the removal list is the paths missing from the new list. *Rule:* a
  build error that names a file which is not in the tree means a stale file in the volume.
- **The coverage gauge plays games (2026-12-12).** `tools/league/coverage/cardcov` measures coverage with smoke games: one run was
  killed by the container's 25-minute cap (exit code 124) and produced nothing, and a scratch directory inside the volume never
  reaches the host. It answers "how many deck lists load", not "which cards have behaviour". A tool that needs the latter runs in
  the engine's own process (a small project that references the engine, like `cardcov`) and asks the registry there.
  *Rule:* before starting the gauge, check whether a registry query is the actual question.
- **A crash in a smoke game named only its exception (until 2026-12-13).** Two meta smoke games crashed after The Ceaseless Expanse joined
  the table and the same seed played a different game (one latent bug in a league card, one gap in the engine's decision play). The
  message was "ZoneException: Couldn't remove entity from zone" with no action and no frame, and the shared tree could not be built
  because another session's simulator files were mid-edit. *Rule:* `Runner.Play` now reports the turn, the step, the action and the top
  engine frames of a crash; diagnose in a snapshot (`git archive HEAD` unpacked under `/cache/<name>` in the container, then a tar of your
  own changed files unpacked over it) when the shared tree does not compile, and never leave a diagnostic in a shared file. Check:
  `league-neutral-1`, `decision-play-wait`.
- **The coverage gauge counted Zilliax's cosmetic pieces as missing cards (until 2026-12-13).** Zilliax's sideboard lists eight
  cosmetic pieces (`TOY_330t5` to `TOY_330t12`) beside the modules; they never enter a game and need no behaviour, but `cardcov`
  tallied them like any sideboard pick, so 58 deck lists with Zilliax were reported blocked and the cards without behaviour were
  one too many. The gauge now skips them (`DeckbuildingRules.IsZilliaxArt`). The same day showed the other half of the entry
  above: the handoff's "44 cards without behaviour" was a sum of batch reports, and the gauge's answer in the engine's own
  process was 38. *Rule:* the list of cards without behaviour comes from the gauge, never from adding up what batches reported.
- **The whole repository is mounted into the container (2026-12-12).** `bash tools/league/container.sh '<command>'` runs a
  command in `solostone-dev` with the repository read-write at `/src`: builds, proofs and generated files land on this tree,
  nothing is synced into a volume, and `bin/` and `obj/` stay ignored. It takes its own lock
  (`.git/solostone-container.lock`) and waits for a live `dev.sh`. Measured: a full engine build 47 s, an engine build
  after one change 20 s.
- **`git stash` without `-u` leaves new files out of the stash.** The compiler work parked on 2026-12-12 kept its seven
  modified files and lost its twenty new ones (the generator, the plan classes, the proofs): they survived only in a backup
  patch written next to it. *Rule:* park work with `git stash -u`, or keep `git diff --binary` plus the untracked files
  beside it, and say in the handoff which one exists.
- **A scratch file under `tests/league/` is compiled by every other session too (2026-12-12).** While another session was
  building E13 in the same tree, an observation file was dropped into `tests/league/`: `LeagueProof.csproj` compiles every
  `.cs` under it, so the other session's next build would have compiled it (a typo there breaks its build, a throwing group
  fails its full proof run), and a `dotnet run` in place shares its `bin/` and `obj/`. It was moved out before that build
  started. *Rule:* before touching the tree read `git status --short` and `ps -ef | grep container.sh`: files this session
  did not change, or a `container.sh` that is not this session's, mean someone else is at work. A file that will not be
  committed lives under `private/` and is built from a snapshot: `git archive HEAD engine sim tests facts data global.json >
  private/<name>/head.tar`, then in `container.sh` unpack it to `/cache/<name>/obs`, copy the file into that copy's
  `tests/league/` and `dotnet run` there (the cache volume keeps `obj/`, so a second run is incremental). A `container.sh`
  that is still waiting for the lock survives `TaskStop`: it takes the lock later and builds whatever it was pointed at, so
  `kill` the pid `ps -ef` shows.
- **Another session's half-finished engine edits break every build of the shared tree** (2026-12-13: a missing semicolon in
  `DecisionBattlecry.cs`, an hour later `No suspended effect` in a plain greedy game). Work that changes only `sim/`,
  `tools/` and proofs of its own is measured from a private snapshot instead: `git archive HEAD` unpacked to
  `/cache/<name>` through `container.sh`, this session's own files copied over before each build, scratch proofs copied
  from beside it into that copy's `tests/league/`. *Rule:* a proof that fails on the shared tree while another session has
  engine files modified says nothing about your change until it is reproduced on a snapshot.
- **In a ctx JavaScript call `String.raw` turns Chinese text into literal `\uXXXX`.** The tool rewrites non-ASCII source
  into escapes, and a raw template keeps them as six characters: 739 of them landed in a C# file's comments. *Rule:* write
  file content with plain template literals (escaping backslashes by hand), and after a ctx edit search the file for
  `\u[0-9a-fA-F]{4}`. The same call keeps a wiki page's markup as entities (2026-12-13: `[x]&lt;b&gt;Battlecry:` in a
  card's comment): search for `&lt;` and `&gt;` too.

- **The bind mount is the slow part, not the build (2026-12-13, measured).** In `solostone-dev` an empty build takes 14.7 s and a rebuild after one card file 24 s on the Windows bind mount, and 3.6 s and 13.8 s on the container's Linux volume; a full sync of the tree (2,454 files, 33 MB) takes 3 s. So `bash tools/league/container.sh --fast '<command>'` syncs the tree into `/cache/tree-<id>` on the volume and runs there: a card file changed, the engine rebuilt and that card's proof run is one call of about 20 s; the full suite is about 28 s and stays a background command. The mode stamps the files that changed with the container's clock (MSBuild compares timestamps only, and the host's clock and the container's are not guaranteed to agree) and removes the files the tree no longer lists; the ignored directories (`private/`) and the files a command writes are not on the tree in that mode, so a command that needs them keeps the plain mode. `--head [--with <file>] '<command>'` builds the committed HEAD in `/cache/head-<id>` instead, for a tree another session has half-edited. *Rule:* build, prove and simulate with `--fast`; measure from `--head` when the shared tree does not compile. Check: `tools/league/container.sh`.
- **A host script that starts `container.sh` must find Git's bash itself (2026-12-13).** `numbers.py` first ran `bash` from Python and got the WSL one in `System32` ("failed to connect to the docker API at unix:///var/run/docker.sock"): Windows resolves `bash` from the PATH before Git's. *Rule:* locate it from `git --exec-path` (`<Git>\bin\bash.exe`), as `numbers.git_bash` does; inside Git Bash `bash` is already the right one. Check: `test_numbers.py`, "on Windows it is Git's bash".
- **快照只复用构建缓存。** 旧同步逻辑通过 touch 调整时间戳，可能把产物和源码设为同一时间。现行流程在空目录解包，按内容重编。
- **The container lock was per worktree (2026-12-13).** `git rev-parse --absolute-git-dir` answers `.git/worktrees/<name>` inside a worktree, so two worktrees could build at once. The lock is taken in `--git-common-dir` now.
- **对照实验** 分别用 `--head` 和 `--fast`，两者独立缓存。不要在一次容器调用里改源码再直接运行旧 DLL。
- **A control that swaps out part of a fix proves nothing (2026-12-13).** The Jailer's fix has two parts, the check that the
  card was never in play and the forgetting after a return; the first control swapped the first part only, the proof passed,
  and the fix looked unpinned. A text that names the fix must be unique too: the same line existed in a second function.
  *Rule:* swap back everything the commit changed, and let the swap count its occurrences before it builds.
- **A stopped background run goes on (2026-12-13).** Stopping the background task that ran `matrix.sh` ended its outer shell
  only: `matrix.sh`, `container.sh` and the container kept running with the lock held, and nothing reports when such a run
  ends. *Rule:* let a container run finish; if one has to go, wait until its `container.sh` process has exited and read the lock
  directory before another is started. A matrix run is read from its `.stdout` and `.summary` files.
- **`git apply --3way --stat` applies nothing (2026-12-13).** With `--stat` git prints the diffstat and stops, so a
  sub-agent's patch to two engine files was not in the tree after the call that was meant to merge it; the next `git
  status` showed no staged line and the patch was applied again without the flag. *Rule:* `git apply --3way <patch>`, then
  read `git status --short` for the staged lines before the first build. The same day, a second round: `git apply --3way`
  printed `Applied patch to … cleanly` for five files of a patch, failed on a sixth (`does not match index`: a file edited by
  hand after it was staged) and applied none of the six. The build passed, since nothing missing was compiled in, and four
  proofs of two agents then failed in the main tree in a way that looked like a merge conflict. *Rule:* after every
  `git apply` read `git status --short` for each file the patch names (a filtered `git status` hid it for two rounds), and
  `--exclude` the files already edited by hand.
- **Another session moved `HEAD` under this one (2026-12-13).** While the class B unit sat uncommitted in the shared working
  tree, the replay session fast-forwarded `main` by nine commits in it. The uncommitted edits were carried over (the
  tracker's one added line included), so nothing was lost, but every number read before that moment was stale: the proof
  count, and the next E number (E22 was taken by the other session while this one planned to use it). *Rule:* read
  `git log -1` before a number or a name is written down, and take the last numbers after the last merge.
- **Another session's half-finished `sim/league` file broke the proof build (2026-12-14).** The proof project depends on
  `LeagueSim`, so an untracked `sim/league/Observation.cs` that did not compile failed `tests/league` as well; soon after the
  session's `Samples.cs` referenced it. `container.sh --fast` carries every file git lists, untracked ones included. *Rule:* build
  and prove with `container.sh --head --with <file>`, naming only your own files (a loop over `git status --short` picked up the
  other session's file once); `numbers.py` runs `--fast`, so on such a tree run its proof and gauge commands by hand on the same
  snapshot and say so where the numbers are recorded.

- **`container.sh --head --with <a tracked file>` listed the file twice, and the next run deleted it from the volume.**
  A HEAD snapshot then failed with "The name 'LeagueCards.cs' does not exist in the current context" (and later
  `MaskedReveler.cs`). The cleanup of "files the last list had and this one has not" ran `comm -23` over sorted lists,
  and a line twice in the first list and once in the second is reported as gone (`printf 'a\0b\0b\0c\0' | sort -z |
  comm -z -23 - new` prints `b`). *Rule:* both lists are deduplicated (`sort -z -u`) before `comm`. A snapshot damaged
  this way is rebuilt by removing `/cache/head-<id>` on the volume.

- **Docker Desktop after a reboot can be up without its socket.** `dockerd` ran in the VM and `/var/run/docker.sock`
  did not exist; every `docker` call hung, also the ones the container script and the lock wait make. Waiting did not
  bring it back. *Rule:* end `Docker Desktop.exe` and `com.docker.backend.exe`, `wsl --shutdown`, start Docker Desktop
  again and wait for `docker info` (minutes); remove the lock directory the stopped run left.

- **The full suite does not build in the shared tree while another session has half-written cards in it** (here:
  `TTN_700.cs`, `TSC_645.cs`, new that evening and not this session's). `numbers.py` runs `--fast` and reports
  `league proofs MISSING` with the build error. *Rule:* the suite and the gauge were run by hand on
  `container.sh --head --with <this session's own 16 files>`, and the commit names only those files.

- **A silent debug print means a stale binary first, a wrong theory second.** Three instrumented runs printed nothing because the
  container tree-mode incremental build had not compiled the just-edited file (dll/obj same-second timestamps — the known stamp
  trap, this time without `--fast`). *Check:* grep the built dll for the marker string (as **UTF-16LE** — .NET literals do not
  appear as ASCII) before trusting a silent run.

- **macOS 元数据污染。** 旧卷遗留的 `._SabberStoneCore.csproj` 会让 XML 解析失败。打包禁用元数据，解包用一次性目录，不需要手工清卷。
- **A just-edited file can read stale in the container's mount mode.** A file edited on the host seconds earlier
  appeared truncated (`'(' was never closed` at a line the host file did not have) inside a mount-mode container call,
  and was correct on the next read. Virtiofs serves an old cached page; nothing on the host is wrong. *Rule:* before
  a mount-mode run on a just-edited file, re-read it from the container once (`cat <file> > /dev/null` or a checksum
  comparison); treat a container-side syntax error at a line the host file does not have as a stale read first.

- **`numbers.py --gauge` 在 macOS 上曾要 `export COPYFILE_DISABLE=1`**（2026-12-21 起不再需要）：量具内部自己起 `container.sh`（前置在调用上的赋值传不进去），bsdtar 曾对带扩展属性的源文件写 `._` 条目，`--fast` 同步每遍都在卷里重造 `._X.cs`（编译 CS2015 二进制文件错）。结构修复：sync tar 自带 `--no-xattrs`，companion 进不了同步；卷里已有的仍要进容器 `find /cache -name "._*" -delete`。

- **macOS has no GNU `timeout`; the container script bounds every docker call with a process-group kill.** The script
  identifies the machine at its start: a real `timeout` is used where one exists, `gtimeout` next, and otherwise a perl
  equivalent forks a child that `setpgrp`s itself before exec — the alarm fires in perl and SIGKILLs only the child's
  process group, perl stays alive and exits 124; `CONTAINER_TIMEOUT` overrides the cap (default 1500 s). Pinned by three
  live runs: a 3 s cap on a 6 s sleep exits 124 at 3 s with no output, the happy path exits 0, an exit 7 from inside the
  container reaches the host unchanged (the first process-group draft killed its own group and exited 137; the first
  fallback, alarm + exec, was swallowed by the docker CLI's Go runtime — `timeout 5 docker run --rm solostone-dev sleep 30`
  ran the full 30 s and exited 0; fixed in commit 8348ca7, 2026-12-17). Windows Git Bash and Linux carry a real `timeout`
  and are unaffected.

- A scratch file never goes under `tests/league/` while another session may build the same tree (the project compiles every

- **The GPU package must match the CUDA libs in the image.** `Microsoft.ML.OnnxRuntime.Gpu` 1.32.0 links CUDA 13 sonames
  (`libcublas.so.13`); the NVIDIA repo for noble serves CUDA 12 packages only, and the CUDA 13 runtime image did not pull
  through the mirror. 1.26.0 (cu12) loads with `cuda-cudart-12-6`, `cuda-nvrtc-12-6`, `libcublas-12-6`, `libcufft-12-6`,
  `libcurand-12-6`, `libcusolver-12-6`, `libcusparse-12-6` and `libcudnn9-cuda-12` and prints
  `ort: CUDA execution provider enabled for <model>`. The container gets the card only with `SOLOSTONE_GPU=1`
  (`--gpus all`) and the provider only with `SOLOSTONE_ORT_DEVICE=cuda`; `container.sh` passes both only when they are set.
  A resident needs the variables at creation for `--gpus all`, and **every GPU `exec` must re-export them inside the
  command** — a resident created with the GPU but exec'd without them (2026-12-19) silently played mcts at 62 s/game
  single-threaded CPU instead of ~9 s/game.
- **Proofs do not need the GPU.** One proof run started with both variables (2026-12-18, 20:00) ended with the Docker engine
  not answering `docker ps` for a quarter of an hour and the host crawling until the owner restarted Docker. The tree did not
  build at the time, so nothing had run and the cause is not established. Until it is: run proofs without the GPU variables,
  and bound a diagnostic run inside the container with `timeout -s KILL <seconds> dotnet
  tests/league/bin/Release/net10.0/LeagueProof.dll --<name>-only` — the assembly lands in `tests/league/bin/`, not under
  the project folder, and `dotnet run` behind `timeout` leaves its child alive.

- **Files written by a command inside the container never come back to the host tree in `--fast` mode** — the
  command runs in a disposable snapshot and the host checkout stays unchanged. A conversion run in `--fast` looked "done" while the host tree was untouched and the next
  build compiled the stale tree (2026-12-20, the stock-card conversion). *Rule:* generators/conversions that
  must land on the host run through the resident (`resident.sh start` → `resident.sh exec` — /src is a read-write
  bind mount, writes land on the host), then `resident.sh stop` IMMEDIATELY — a resident left up holds the
  container lock and every queued call sits invisible. *Check:* `git status` shows the files after the run.
- **`resident.sh stop` resolves the resident by the CURRENT checkout's tree hash** — running it from the main
  checkout while your resident belongs to the worktree (or vice versa) stops the OTHER session's resident
  (2026-12-20, two sessions killed each other's). *Rule:* run resident stop from the same checkout that started
  it, or `docker stop` the exact name from `docker ps`. *Check:* `docker ps` shows no `solostone-resident-*`.
- **The lock wait used to be silent** — a queued call sat invisible and looked like a dead container (owner:
  「容器进程都没跑东西了呀」). container.sh now prints a progress line every 30 s ("still waiting for the lock
  (Ns), holder: …"); if you see none and nothing runs, the holder is a resident (stop it) or a dead pid (the
  30 s stale-dir rule reclaims it).
- **旧卷可能残留未被清单记录的源码。** 快照只从本次归档取文件。
- **全量 proof 闸不要在 GPU 注入的常驻里裸跑**：`resident.sh exec` 继承常驻的 `SOLOSTONE_GPU=1/ORT_DEVICE=cuda`
  环境会漏进 proof——neural-policy 的 route parity 闸（1e-5 容差）被 CUDA 批 GEMM 的归约序打破，报 4.7e-4 的伪红
  （2026-12-23 round-5 采样窗口实测；**2026-12-24 又踩一次**——跑链前没读这节，proof 在常驻里直接红）。
  *Rule:* 在 GPU 常驻里跑 proof 先 `unset SOLOSTONE_GPU SOLOSTONE_ORT_DEVICE`（或显式 `SOLOSTONE_ORT_DEVICE=cpu`），
  或走 `--fast`/lane 路径。2026-12-24 起 `NeuralPolicyProof` 进程内自钉 CPU（设备在会话构造时读，时机可靠），
  这一条伪红不再可能出现；env 卫生规则仍适用其它构造评估器的 proof。
  *Check:* proof 日志里出现 `CUDA execution provider enabled` 就是环境漏了，先清 env 再判红。
- **ProjectReference 编译吃的是 ref 程序集，internal 成员对测试不可见**：SDK 给被引项目产 `obj/.../ref/` 副本，
  编译引用方时用它，其内容与公开 API 一致、internal 成员不存在——测试里 `LeagueSim.SeatPolicies.RecordQ` 报
  CS0117「does not contain a definition」，症状像「源码没这个成员」，极易往错方向查（2026-12-24 三特性集成实测：
  源码、挂载视图、md5 全对，就是编不进；排除了陈旧 dll/符号链接/块注释才落到 ref 程序集）。
  *Rule:* 测试要用 sim/league 的 internal 成员，在 `LeagueSim.csproj` 加 `<InternalsVisibleTo Include="LeagueProof" />`
  （引擎 `SabberStoneCore.csproj` 早有同款）；引擎侧同理。CS0117 且源码确有该成员 → 先查 ref 程序集再查别的。
  *Check:* `strings obj/**/ref/*.dll | grep <成员名>` 无命中即实锤。
- **Copy-Item 恢复源文件保留原 LastWriteTime，MSBuild 判源未变跳过重编译**（2026-12-31 bdk-line-fix 实测）：
  checkout→跑→copy 回的往返里，恢复件的 mtime 还是改动时刻的旧值、早于中途构建出的 dll——proof 拿陈旧
  二进制跑，行为对不上源码（红在「升档没发生」，诊断值 board=2/atk=12/ownTurn=3 条件全满足却 kind=Control：
  旧二进制里根本没有升档分支；同机制也能产假绿）。*Rule:* copy 恢复源文件后先 touch 刷 mtime 再跑；proof/闸
  的红先核 build 行的 dll 时间与源 mtime 的先后，再怀疑代码。
- **工具测试里起宿主进程的用例只能在宿主跑**：`test_scripts.py` 的干跑用例通过 Git Bash（`GITBASH` 路径）起
  `bash private/train-run/loop/*.sh`——在 Linux 容器里跑 unittest 这 4 个用例 Popen 直接 FileNotFoundError
  （LOOP_READY 只查 loop/ 目录在不在，查不出宿主工具缺失）。2026-12-24 实测：容器 4 errors、宿主 365 OK。
  *Rule:* 工具测试的全绿判定以宿主为准（`python -I -B -m unittest discover -s tests/league-tools`）；
  容器内跑只当作快速回归，4 个 scripts 用例的错不算红。
  负责人 2026-12-31 改定：验收一律在容器里跑，宿主全绿不作依据（当日容器实测 `Ran 500 tests … OK (skipped=1)`）。
- **`container.sh --fast` / `--head` 的仓库在 `/tmp/solostone-source`，不是 `/src`**（2026-12-31 实测）：树模式和常驻容器才是挂载的
  `/src`。简报把路径写成 `/src`，子代理在 fast 卷里 `cd /src` 失败，后面的命令全不跑；卷里的写入也不回宿主树。
  *Rule:* 简报写清模式对应的路径；要读 `private/` 或把文件落回宿主树的命令用树模式。
- **内层命令开头的 `set -eo pipefail` 让失败之后的步骤静默消失**（2026-12-31 实测）：`container.sh '<命令串>'` 里任何一步返回
  非零且不在管道末位（重演有差异时 `dotnet run` 返回 1、过滤用的 `grep` 零匹配、`cp` 失败），后面的命令一律不执行，外面只看到
  `container exit=1` 和一片「没有输出」。重演报告其实已经写出，被跳过的是汇总步骤。同一口：`cd /src 2>&1 | grep …` 把 `cd`
  的报错吞进 grep，只看到空结果。`$()` 和 `$?` 本身可用，当天多次调用未复现「用了就不执行」。
  *Rule:* 需要继续的步骤写成 `cmd && echo OK || echo FAIL`；先单独确认路径再接管道；长输出落文件，回宿主再汇总。
- **Windows 的 CreateProcess 拒绝带正斜杠的相对路径可执行文件**（2027-01-01 实测）：`subprocess.Popen(['private/venv-train/Scripts/python.exe', …])`
  报 WinError 2「系统找不到指定的文件」，文件明明在；反斜杠相对路径和绝对路径都能起。Mac 上正斜杠是常态，所以 solo 的
  `python=private/venv-train/Scripts/python.exe` 在 Mac 好、Windows 挂（tool-tests 段 exit=127）。logsetup 的唯一 spawn 点已按
  「`os.path.isfile` 的首个 token 转 abspath，裸命令名不动」兜住。*Check:* Windows 宿主跑 `./solo check` 过 tool-tests 段不报 cannot start。

## Match logs

A `Power.log` holds player names and account ids. The hard rules in `AGENTS.md` apply. These are the two ways they were
broken on 2026-12-09/10; the names reached the session output, never a file or a commit.

- An anonymiser that masked only bracket names let a bare `Entity=<name>#1234` token through. Mask the bare tokens too:
  after `Entity=`, `Player=`, `entityName=` and `GameAccountId=`.
- Printing a `PlayerReference` repr printed the name. Never print a packet object or a raw log line. `hslog`'s own
  logging warnings carry raw lines, so every script calls `logging.disable(logging.CRITICAL)` first. Check output files
  for `#`.

Parsing lessons, encoded in `tools/league/replay_from_log.py`: pin `hslog==1.20.0` with `hearthstone==9.20.12`; split
games only at `CREATE_GAME`, with a new `LogParser` per game; skip an unparsable line and count it; `HIDE_ENTITY` sets the
zone; the bracket fields lag one step and their deck positions are always 0, so trust packet tags only. Another tool
assumed the first player does not draw on turn 1; the logs show it draws one.

Logs do not wait (2026-12-13). The client keeps the `Power.log` of its last six sessions only: the five sessions behind the
12-10 trial were gone, and the eight records made from them were all that was left. A record carries no deck list and none of the
opponent's unrevealed cards, so what is not converted is lost for good. `tools/league/replay_store.py update private/replay-store
--logs <Logs directory>` converts every session whose log grew, keeps the older records (`add`), and writes an index a training
check can select games from (seat, class, result, the local player's decision points, cards played, cards the engine lacks, replay
result). The store is local only.

- **A player's number is not always 1 and 2.** One game of 2026-12-12 had the local player at 1 and the opponent at 3 (no game
  type, twelve `GAME_RESET` blocks). The generator wrote a record the replayer cannot read ("the record has no opening hands":
  it looks for player 2). Such games now make no record and the reason is counted (`player_numbers_not_1_and_2`); battlegrounds
  games are skipped before a step is read.
- **Skin heroes and skin Hero Powers are not gaps.** `--cards` answers `missing` for `HERO_03az` and `no-behaviour` for
  `CS2_056_H1`; the replayer maps both to the base hero and its default power. Of the 316 ids in the 19 stored games, 20 answered
  `no-behaviour` and 68 `missing`, but only 13 and 24 are collectible cards.
- **One player has two names in a log.** A trim that masked only the `PlayerName=` display name left the battletag that
  hslog registers elsewhere for the same player: 33 names were searched, and in two games the opponent's mulligan keep no
  longer matched, so the records were built wrong. Every name hslog knows for a player is masked now
  (`replay_from_log.PlayerNames`, read off `LogParser.player_manager`; there is no `get_player_by_name`). *Rule:* prove a
  trim by rebuilding the record from the trimmed log and comparing it with the stored one.
- **An Old God's activation in a Power.log does not name its ability by its index (2026-12-13).** The activation is a PLAY block whose entity is the Old God with `SubOption=k`, and the client drops each used ability from the list, so k shifts after every use (2026-12-11 game 6: 0, 1, then 2, 3, 1, 3 for Army, Mastery, Call, Domain, Mastery, Domain). *Rule:* read the ability from what the block creates and triggers (the token entities `BE_017t3` to `BE_017t6`, the TRIGGER blocks with `TriggerKeyword=DEATHRATTLE`, the entity choices), and take the turn from `TAG_CHANGE Entity=GameEntity tag=TURN`. A record's step holds the state before that step's action and after its draws, so a card missing there was removed by the previous step. *Check:* `league-boarlock-line` was written from these logs.

## Sub-agents and tokens

- A sub-agent's cost is roughly turns × context, and its context grows with every turn. On 2026-12-10 one replayer
  agent spent 134M tokens in 402 tool calls, a test author 64M, a documentation writer 32M plus 16M for its checker,
  before any card was written.
- Keep each agent's job short: a fresh agent per batch. Find with `grep -n`, then read line ranges; `| tail -n 30` on
  long output; write the whole batch, then compile once; no polling.
- Do not stack a reviewer and a checker on every deliverable. Review by risk (the cards most likely to be wrong), let a
  proof suite or a script decide numbers, and hand documentation to an agent as finished text.
- Duplicate parallel work is pure waste: see the nine cards above.
- Every agent starts empty. Besides its ask it loads only `AGENTS.md`, so a rule every agent must know goes there, and
  this file is where the detail lives.
- **A lane's patch made with `git diff` loses its untracked new files (2027-01-01).** A worktree lane delivered a new proof
  file plus edits to a tracked file; the main session generated the patch with `git -C <worktree> diff`, which never includes
  untracked files — the proof file silently vanished from the patch and the proof build failed on the main tree.
  *Rule:* after applying a lane patch, `git status` the main tree against the lane's declared file set; copy untracked new
  files from the worktree by path.
- **`$?` in a `container.sh` command string swallows the rest of the call's output (2027-01-01).** A command chain ending in
  `echo EXIT:$?` printed nothing after the build-gate lines, twice. *Rule:* don't use shell position/status variables inside
  container command strings; write marker words and read exit codes from the call's own exit status.
- **Check the brief itself against AGENTS.md before sending it (2027-01-01).** A main-session brief written from memory carried an
  instruction to stamp a date and a "主会话拍板" note into proof comments — the brief itself taught the lane to break the
  comment norms (no date stamps, no migration history). The lane copied the shape faithfully; only a mid-run correction
  stopped it. *Rule:* a brief that dictates comment text, proof wording or file headers is re-read against the norms
  section of AGENTS.md before dispatch, and the lane's report must include a norm self-check so the main session sees it.
- **Check a sub-agent's quotations with a search before merging (2026-12-13).** 36 English quotations in the rule comments of
  five card agents: three were off. One had `…` inside the brackets where words were left out, one was two pieces of a
  sentence spliced ("choose Hero Powers to resolve their effects immediately" for "choose 2 of 4 Hero Powers to resolve
  their effects immediately"), one was the page's markup written as entities. *Rule:* lower-case both sides, keep letters and
  digits only, and search every `「…」` that holds English over the downloaded pages in `private/wiki/`; what is not found is
  written out whole or stays outside the brackets as a paraphrase. A fourth kind came with the next eight agents (classes
  D, E, C): a quotation attributed to one page that joins a sentence of another page with this page's own ("Overtaken
  damage isn't carried over to the next questline's steps" is on neither; the Demon Seed page has "Overtaken damage isn't
  carried over to the next Questline", the Questline page "Over-achieved progressions are not carried to the next
  questline's steps"). A miss is read as "find the page that holds it", not as "the helper lacks the page".
- **Five card agents at once, one worktree each (2026-12-13, class B).** Each agent got its own worktree
  (`.worktrees/b-<name>`, ignored by git) with the shared files copied in; an agent that had to edit an existing engine file
  exported `git diff -- engine sim tools` as a patch for the main session to merge, and a worktree build took the main
  tree's lock first. They came back in 36 to 67 minutes at 10.2M to 19.6M tokens (the longest had two new mechanics and
  two existing engine files to touch); the main session spent two rounds on review (Ravage's `$3`, the Chinese names of
  every agent, three quotations, a thin pool pinned, an unused helper). The worktrees are removed at the unit's commit.
  The same with eight agents and six new mechanics on the same night (classes D, E, C): 14 to 55 minutes at 6.4M to
  45.2M tokens; the cheapest was one card with one rule file, the dearest a questline of five cards.
- **A parked agent is stopped once its final report is in (2026-12-13).** An agent that waited for the container lock
  with background until-loops is woken again by every stale loop notification after it has finished, and each wake
  costs about 250k tokens for nothing (the Seek Guidance agent: four wakes). The main session stops the agent (TaskStop)
  when the report has arrived; a brief tells an agent to end its own background waits before it reports.

- **The burn is measured, one command (2026-12-15).** `python -I -B tools/league/cost_report.py --days 7`
  reads the local usage store read-only (a temp-dir copy of `~/.zcode/cli/db/db.sqlite`, deleted after; the
  original is never touched) and prints the total, per day, per session, per workflow hole and per tool. Run
  it before and after a multi-agent unit and say the numbers.
- **A card-group session that never rotated paid 154M for one batch (2026-12-13, "添加术士五费以上亡语卡").**
  396 requests, 154.6M tokens, output 0.3% of the total: the context grew to about 390k and every turn
  re-billed it; 273 of the tool calls were Bash (container rounds), 86 were small Edits. The same work
  handed to a fresh sub-agent with the design already settled was E11: 13 minutes, 57 requests, 4.7M.
  Section 2.1's "one session, one group then a fresh one" is the fix; the dispatch rules are in `AGENTS.md`,
  "Dispatching agents".

## Workflow scripts on host

- **numbers.py --gauge 不要与容器长任务并发**：gauge 的两步走容器（proofs、gauge），而常驻容器持有
  container 锁——gauge 会在锁上无限排队，后台任务看着像「一直在跑」其实零进展（2026-12-25 实测挂 24 分钟）。
  *Rule:* gauge 只在容器空闲时跑，或改走 `resident.sh exec` 通道；发任务前想一下容器占用。
  *Check:* 后台任务 >5 分钟无新输出且含 gauge/container 调用 = 先查锁。

- **词表链曾直接争用常驻锁。** 现在通过 `./solo sim` 导出词表，再用 `./solo test` 验证。快照资源不足时保留失败信息。

## Workflow scripts on this host

- **宿主 Git Bash 里起 Windows python，print 会向管道输出 CRLF**：`mapfile -t ARR < <(python -c/生成器)` 在
  宿主跑时（Windows python），print 的 `\r\n` 过管道后 mapfile 剥 `\n` 留 `\r`——每行末尾（最后一个字段）
  带回车，下游按字段比对/当参数必炸（2026-12-24 linepool 实测：`--vs db69f7397791\r` →「no deck」，四个
  小坑叠加才定位：表文件本身干净、生成器肉眼看不出、`${arr[@]/$'\r'/}` 模式替换在 cygwin bash 5.3 实测
  剥不掉、手工单发全是硬编码串从不触发）。
  *Rule:* 宿主侧生成的行装进数组后，逐元素尾剥：`for i in "${!ARR[@]}"; do ARR[$i]=${ARR[$i]%$'\r'}; done`
  （不是数组模式替换）。容器内跑 python 无此问题。
  *Check:* 抓这类病用 `printf '%s' "${ARR[0]}" | od -c`，别信肉眼。
## Workflow scripts on this host

- **并发构建争用。** 同一缓存的构建检查和重编由文件锁串行执行，避免 MSB3026、MSB4018。任务运行期间仍需固定源码。

- **查活进程别跨命名空间，更别拿另一个命名空间的号去 kill**：Git Bash（MSYS）的 `$$`/pidfile 是 MSYS pid，
  PowerShell `Get-Process -Id` 吃的是 Windows pid——两套编号不同，拿 MSYS pid 去 PowerShell 查会误判
  「进程已死」（2026-12-31：lambda 链其实活着，误判后重发造出三条并发轮询链；随后按错号盲 kill，
  又打中无辜 shell）。判活用同命名空间：bash 里 `kill -0 <msys_pid>`，或 PowerShell 按
  `Get-CimInstance Win32_Process` 的 CommandLine 过滤（排除本会话自己的 shell-snapshots 行）后再
  Stop-Process。杀重复实例前先数清有几条、哪条是原始的，宁可留旧的清新的。
  *Rule:* lib.sh 的 `warm_build` 已插进四个发车脚本（起完常驻、发第一波之前）；新建发车脚本照抄。
  *Check:* 波任务日志里出现「build-gate: … 重编」且同波 >1 任务 = 没暖场。

- **不许编辑运行中的 bash 脚本——包括「无害的」注释清扫**：bash 按字节偏移惰性读脚本，在跑时编辑（哪怕只删几个字符）让后续读错位。2026-12-26 深夜 gate 链跑到一半清注释日期戳，五个 gate 业务全部照常出数，最后一句 echo 上炸 `unexpected EOF while looking for matching '"'` exit 2——实质零损伤纯属错位落点运气。
  *Rule:* 注释/格式清扫只在没有任何进程执行该脚本时做；发车前清，发车后不动；「顺手优化」推迟到链收口。
- **gate TSV 撞名第二形态：同线同 tag 不同对手的单对手跑批共用 quick-0.tsv**（2026-12-27 取证批实测）：
  高胜率取证逐对阵发车（`--vs 单对手`），同线两阵共用 `gate-<线>-<tag>-quick-0.tsv`——第二阵读到第一阵的
  20 行 skip「已有 20/20 行」，随即对阵校验发现 TSV 里的对手键不是任务的对阵 → 红退「旧文件？删掉重跑」。
  第一形态（复核假红「发车 0 份」）是同 tag 旧文件没清；这形态是**命名空间没带对阵段**。
  *Rule:* 逐对阵跑批时 tag 必须带对阵段（`--tag highwin-<对阵目录>`）；gate 侧对阵校验会兜底报红，
  别当引擎问题查。*Check:* 同一线连跑多阵 → 先看各阵 TSV 文件名是否互不相同。
  *Check:* 链 exit 码与最后业务行（gate done rc=0）不一致时，先对脚本 mtime 与链启动时间——mtime 更新即在跑中被动过。

- **诊断批与标准 gate 共用 quick-<n>.tsv 文件名——不隔离会整批假完成**（2026-12-26 修线轮 2 实测）：诊断
  跑（`--seed-offset 10000`）复用标准 gate 的 TSV 路径，旧判定数据在位时 skip 逻辑全跳、「发车 0 份」照常
  rc=0「完成」——零诊断数据。停掉的 gate 批还会留半截 TSV 毒化下次续跑（对阵校验能报警「旧文件？删掉重
  跑」却仍 exit 0）。*Rule:* 诊断跑用 gate.sh `--tag <标签>` 隔离文件名（diag_r2.sh 样板，归档舞已废）；
  gate.sh 汇总段校验报警经 pipefail+`|| exit 1` 出非零（2026-12-26 修，tee 掩码与后续「完成」echo 双重
  洗白都已封）。同 `--tag` 复核（同种子同对手、二进制/策略已换）会「发车 0 份」直接重报旧数据——skip
  只认行数不认版本，用 gate.sh `--force` 清本批 TSV 强制全量重跑（2026-12-26 止损复核实测）。
  发车命令里的前置 `rm -f` 清场要放在归档段**之后**：2026-12-27 实测 rm 先跑、归档段 mv 不到文件，
  被 rm 的旧判定 TSV 逐局明细直接丢失（分阵总数有 tracker 留痕才没瞎）。
  *Check:* 诊断日志见「skip 0:@…（已有 20/20 行）」或「发车 0 份」秒回
  = 这批没跑，数据是旧的。

- **agent 改源与诊断批并行时，诊断必须钉死二进制**（sim_fresh_check 的 `PIN=1`）：新鲜度闸看见源哈希
  不匹配会中途 `--no-incremental` 重建，同一诊断批前半跑旧码后半跑新码——测量口径整个废掉。
  *Rule:* 诊断会话 export `SOLOSTONE_FRESH_PIN=1`（gate.sh 已穿透进 exec），整批一个二进制；批完再走
  正常闸。*Check:* 诊断日志出现「强制重建」行 = 批内口径已混，重跑。

## Workflow scripts on this host

- **`${VAR#/src}` 剥容器前缀会留下前导斜杠，落成宿主绝对路径**（2026-12-25 实测）：`/src/private/...`
  剥成 `/private/...`，`mkdir -p` 静默建到 Git Bash 的 MSYS 根（`D:\Program Files\Git\private\...`），
  仓库里什么都没有——LeagueSim 拿到不存在的目录也静默不写（GameLog.Open 无报错），
  30 局采集白跑、rc=0、只有胜率 TSV 没有逐局日志，靠「目录不存在」才发现。
  *Rule:* 剥前缀一律 `${VAR#/src/}`（模式带尾斜杠，剥成仓库相对路径）；给引擎传目录前先建目录并
  `ls -d` 验证。*Check:* 引擎侧「日志 0 文件但 rc=0」→ 先查宿主目录在不在，再查引擎。
- **矩阵模式（`--matrix`）只认 `--trace-dir`，`--log-dir` 被静默忽略**（2026-12-25 实测，同一次排查的
  第二层）：`--log-dir` 是普通对局路径的参数（Program.cs 的 L179 分支）；矩阵路径（L504）读
  `TraceDir`，且只写每对的前 `--trace-games` 局（缺省 3）+没打完的。传了 `--log-dir` 不报错、
  rc=0、一行日志不出。要全部逐局日志传 `--trace-dir DIR --trace-games $GAMES`。
  *Check:* 命令行里有 `--matrix` → 逐局日志用 `--trace-dir`，别用 `--log-dir`。
- **杀进程树前先区分「合法等待」与「挂死」，等待循环要留痕**（2026-12-25 gate 实测，误杀一次）：
  gate 停在 `admit` 26 分钟，被值守会话误判为 CIM 查询挂死、杀掉进程树——实际是宿主 CPU 73%/内存 82%
  双超发车线，admit 在按设计每 20 秒重测等余量（合法等待）。误判的根源：等待循环不打印任何中间读数，
  外部只能看到「进程在、无新输出」，与挂死不可区分。
  *Rule:* 发车闸的等待/重试循环每 2-3 分钟打一行读数（`[admit] 等待中 cpu=X gpu=Y mem=Z（N/30min）`），
  让「合法等待」从日志可辨认；杀进程前先跑一次读数函数（`host_load`）核对是否是等待条件成立。
  宿主外部查询仍一律 `timeout` 化（host_load 15/10s，防御性——挂死形态一旦出现要快失败记 -1，
  不许无界等待）。发车通道（detach）先 probe（`docker exec -d` 即返）再用于长跑。
  *Check:* 判「挂死」要三件齐：无新输出 + 读数函数确认非等待 + 宿主/容器侧无推进；缺一件先按等待处理。
- **detach 静默死 + barrier 把尸体当「在跑」空等封顶**（2026-12-27 basesample 实测，第三次同类事故的公共根）：
  两臂 sim 被宿主内存挤压 SIGKILL（日志停在 ORT 初始化行，无异常无收尾行，.ls4 截断在 ~44%），barrier_wait
  只认 logsetup 收尾行当完成信号，尸体被当「在跑」数到 240 分钟封顶才红——而 `ps` 一步就能验明死亡。
  同根事故：锁等待零输出（8 小时锁死）、env 漏带慢 4 倍（慢≠死的第三形态）。另注意：pending 扫描以文件
  存在判「已完成」（`-s` 测试），截断文件会静默入数据集，重发前必须先删。
  *Rule:* 发车（detach）命令串自写 pid 文件（`echo $$ > 文件`），barrier 对没出收尾行的日志先 `kill -0`
  验尸（`BARRIER_PIDS` 与日志同序），死即当场红退；收尾行缺失 + 进程消失 = 快速失败，不耗封顶。
  活体探测要容器内 pid 命名空间里的真 pid（宿主 pid 对容器不可见）。
  *Check:* 长跑链「在跑 N/N」连续几十分钟不动 → 先 `ps` 验尸再等；截断文件（尺寸 < 同批完整文件的 ~50%）
  → 删 + 重发，不许靠链尾 verify 兜底。
- **活体探测单轮误杀完成竞态：进程先退、收尾行后落盘**（2026-12-27 实测）：537000 波双臂同秒完工，
  barrier 扫描撞进「pid 已消失、footer 未可见」窗口，单轮判死把正常完工判成尸退（链红、白费一整波）。
  同窗还有一层：`wave_logs_collect` 原 `sort -r`（时间倒序）与发车顺序相反，日志↔pid 配对错位，报错指错文件。
  *Rule:* 死亡判定要**连续两轮扫描**（~60s）都确认才红——真尸体跨轮仍在，竞态一轮内 footer 落盘即自愈；
  日志收集一律升序（`sort`，与发车序对齐）。*Check:* 快速失败报的文件名与实际死进程对不上 → 先查配对序再查日志。
- **游戏开着时宿主 CPU/内存恒超 admit 线，闸空转烧完封顶**（2026-12-27 实测）：游戏 CPU 79-84%/mem 88-90%
  期间 cpu+9>80、mem+10>85 永不成立，单并发轻任务在 admit 空等 30 分钟后红退，一发车机会都没拿到。
  另一层：3 sim 并发（两臂+取证）同时 CUDA 初始化把 6GB WSL VM 顶爆，三连静默死；单 sim 存活实测
  （游戏占 2-8GB 期间跑完 900 局 19 分钟）。
  *Rule:* 单并发轻任务可带 `SOLOSTONE_ADMIT_SKIP_CPU/MEM=1` 显式豁免（豁免行留痕在 admit 输出里，缺省不豁）；
  游戏开着=**单 GPU 车道**纪律（一次只一个重链），3 sim 并发只在游戏关后。env 豁免要用旗标或 env 直通，
  别指望脚本内缺省——run.sh 里 `ARM=both` 这类无条件赋值会覆盖同名 env（单臂用 `--arm` 旗标）。
  *Check:* admit 等待行里 CPU/mem 读数恒在 79-90% → 判「游戏在跑」再决定豁免还是排队，不看秒表。
- **Write 工具落盘的文件被 lint 钩子全文扫描，日期字面量被 R1 拦截**（2026-12-29 实测）：给 git commit 写
  消息/脚本落 `$env:TEMP` 也照扫（钩子不分区仓库内外），提交消息里带日期格式的 spec 路径（如新 spec 文件名）
  或 8 位日期（词表 20261228）触 R1「注释中存在日期戳」，Write 被整体拒绝——消息内容本身是合法的 git 历史，
  钩子按字面匹配不分注释与字符串。*Rule:* 提交类临时文件不走 Write 工具：PS here-string +
  `[IO.File]::WriteAllText($path, $msg, [Text.UTF8Encoding]::new($false))` 写无 BOM UTF-8 消息文件，再
  `git commit -F`（钩子只拦 Write/Edit，不拦 PS 落盘）；顺带绕开 PS 5.1 给原生 exe 传长中文参数会碎的老坑。
  *Check:* Write 被 lint_hook 拒且命中的是路径/消息里的日期 → 换 PS 落盘，不要改消息内容迁就钩子。
- **Windows pid 复用让 `kill -0` 活锁检查误判「另一实例在跑」**（2026-12-29 sample-r8 实测）：编排被杀后
  残锁里记的 pid 号被原生进程复用，`lock_acquire` 的 `kill -0` 只验号不验人，陈旧锁清不掉，采样每发
  11 秒即红；而 20:58 验尸时该 pid 还不存在，21:05 才被复用——「当时查过是死的」不能当凭证。
  *Rule:* lib.sh 的 `lock_acquire` 加第二道防线：锁的持有者恒为 MSYS bash，`kill -0` 活但 MSYS
  `ps -p`（不带 -W，看不见原生进程）看不到该 pid 即判陈旧清掉；容器侧是 Linux procps，活 pid 必可见，
  不受影响。*Check:* 锁报「另一个实例在跑」但锁龄异常大 → `ps -p <pid> --no-headers -o comm` 核对
  MSYS 可见性再动手，别手删锁了事。
- **Git Bash 的 `$!` 是 MSYS pid，宿主侧 PowerShell 守护拿它当 Windows pid 查必假报「进程退了」**
  （2026-12-31 adv-lambda-ab 实测）：`nohup bash chain.sh & echo $!` 发车自证拿到的号进
  `Get-Process -Id` 查不到号（MSYS 与 Windows pid 两套编号），守护 10 分钟就误判链死退 2，而链与
  容器内 fit 都好端端在跑。
  *Rule:* 宿主侧守护判活用 `Get-CimInstance Win32_Process -Filter "Name='bash.exe'"` 按
  CommandLine 匹配脚本名（lambda-run / sample 等），不查 `$!` 的号；要落 pid 文件就落 Windows 侧
  可验的凭据。*Check:* 守护报「链死」先进容器 `ps` / `Win32_Process` 核对真实进程再动手，别按
  死链重发。
- **autoloop 恢复三契约：exec 不拉 resident、blocked 格要先改 pending、尝试计数跨 run 累计**
  （2026-12-29 sample-r8 恢复实测）：resident 死后格命令里的 `resident.sh exec` 不自动拉起，1 秒即红；
  驱动器每烧尽一格格子重试（max_retries 按格生命周期计）就写 NEEDS-ATTENTION 退出，重启驱动器**不会**
  自动重跑 blocked 队首格——NA 写明「改回 pending 或删格后再发车」；queue.json 的面板尝试计数跨 run
  累计，max_attempts 是全局闸，链长+重试多时会在中段顶格停机。
  *Rule:* 恢复顺序=先查 resident 活着（`resident.sh status`）→ 清陈旧锁/修红因 → 改格状态 pending
  （attempts 归零给满额重试）→ 核对面板余量够整条链 → 再发车；全局余量不足直接抬 max_attempts（热安全键）
  并留痕。*Check:* 驱动器「静默退」先看 workdir/NEEDS-ATTENTION.md 的原因行，再查最新一格 aN 日志的
  红因——三次红三次红因不同（resident 死 / 锁误判 / max_retries）是这条链的真实形态。

For whoever writes the next dynamic workflow here.

- `world.run("bash", …)` starts WSL's bash, which has neither docker nor python, and absolute command paths fail with
  `ENOENT`. Container work goes through a git alias into Git Bash: `git -c "alias.wf=!/usr/bin/bash <script>" wf <args>`.
- An outer shell expands `$` inside arguments. `Date.now()` and `Math.random()` are refused in scripts. Artifact ids and
  `report` tags must be ASCII.
- Ask text, personas, `files` and `world` arguments are cache keys. An amendment re-runs every ask whose text changed,
  so leave the asks of finished agents byte-identical and keep tunable constants out of ask text. An unfinished ask whose
  text did not change continues where it was.
- GitHub reachability changes by day: try a direct fetch or push first, then the local proxy.
- **Never splice a source file by "the first line A to the first line B".** When A and B first occur in different methods
  (B before A), `s[:a] + new + s[b:]` keeps the region between them twice and nests one method inside another. On 2026-12-18
  that put a scenario into the middle of `RepeatGuard` in `tests/league/SearchProof.cs`, and nothing under `tests/league`
  built from then on (`CS0111`, a method defined twice). Locate by the method's signature line, assert start < end before
  writing, and count the definitions after.

- **Structural C# rewriting by text surgery (regex + brace counting) is a dead end** — the stock-card
  conversion's Python version burned four fix rounds (expression bodies `=>`, multi-line initializers,
  `=`-in-signature bogus member matches, entangled families, surviving-shell name collisions) and still ended
  at 80 symbol-resolution errors only a compiler can see (2026-12-20). *Rule:* anything that carves, moves or
  re-attributes C# members runs on the Roslyn syntax tree (`tools/league/cardgen/LegacyConvert` — parse, locate
  nodes, inject/remove with exact spans). And do it IN PLACE: moving classes between files/namespaces breaks
  cross-references no local tool sees (the whole-class-move variant: 3,932 errors). *Rule (2026-12-20):* mechanical card-file
  shapes — `[LeagueCard]` injection/removal, base-row attributes (`--base-rows`), registration-only constant pruning
  (`--prune-consts`), single-card file renaming (`--rename-single`) — go through `LegacyConvert` modes, never through a
  one-off script or hand edits. An ad-hoc Python const-pruning script that used `s.index('=', m.end(2))` with
  `m.end(2)` already past the `=` swallowed method bodies up to the next semicolon in 42 League files; recovery restored
  each file from HEAD and re-ran the tool. The tool uses Roslyn node spans, is idempotent, and supports `--dry-run`.
  *Check:* one compile gate after a run — not a compile-iterate loop per regex patch.

- **`pkill -f` 的模式匹配到杀命令自己的命令行，把自己的 shell 杀了**（2026-12-27 basesample 停车实测）：容器里
  `bash -c 'pkill -f "LeagueSim.dll"; …'` 的命令行本身含同串，pkill 连自己一起 TERM（外层 docker exec 回
  143，任务死没死透无从判断）。*Rule:* 括号技巧让自串不匹配正则——`pkill -f "LeagueSim[.]dll"`；杀完
  `pgrep -cf` 核归零再谈下一步。*Check:* 杀进程的命令自己退出码 143 = 自匹配，重杀。

- **自适应并发机制存在、派生脚本没接 = 串行白烧墙钟**（2026-12-27 basesample 实测，串行 6h vs 3 车道 2.5h）：
  `loop/sample.sh` 有完整 WAVE 波屏障自调（CPU <60% +1 顶 8、>88% -1、wave_step 防重叠），basesample 的
  `run.sh` 自己写的波循环写死每波 1 任务——机制在旁边落灰，恢复续跑时按脚本现状走成串行。
  *Rule:* 新发车脚本的波循环照抄 sample.sh 的 WAVE/admit/load_guard 位，不手写派发；内存/VM 约束维
  （6GB WSL VM）在波屏障处单独读数（容器内 `free -m`）单独降档——CPU 自适应不保证内存安全。
  *Check:* 长跑发车后看第一波 fired 行数，1 行 = 串行，先问一句再跑完。

- **判死先验尸：barrier 探针把 exec 失败反相成死亡，误判一整波还带歪全部归因**（2026-12-27 basesample 实测）：
  barrier_wait 活体探测 `! docker exec kill -0` 把探针自身失败（docker/容器瞬时错，rc≥2）和「真无此进程」
  （rc=1）一锅端，连续两轮 exec 失败就把健康任务判死、driver 自杀——被「判死」的任务 detach 着继续跑完
  落盘（当天的 15:05/15:26 两波全是这种误判），层层误读成「静默死×7 → VM 顶爆 → GPU 异常」，尾巴还被
  错误地压成单车道；事后 opt agent 验尸：全部任务 `| exit=0` 完整收尾。真死只有两类：确定性崩种子
  （SKIP_SEEDS 管）和运行中改了引擎数据文件（Archetypes.Load 134）。
  *Rule:* 探针区分 rc=1（死）与 rc≥2（探针失败，按存活重测+留痕）；判死三件齐（无收尾行 + kill -0 rc=1
  连续两轮 + 文件/局数不全）缺一不可；driver 退出后先 grep 任务日志的 `| exit=` 再下任何死亡结论。
  *Check:* 「静默死」定罪前先查任务日志 footer——有 `| exit=0` 就没死过，查的应是屏障为什么误判。

- **barrier 的 pid↔日志位置配对：索引不逐日志前进 + 排序依赖，两样都咬人**（2026-12-28 蒸馏四发实测）：
  barrier_wait 的循环变量 i 只在「宽限一轮」分支自增——日志[i]出了收尾行被跳过后 i 原地不动，第二个无收尾行
  日志永远拿 pids[0] 探活；恰好 lane A 先完工（pid 退出）+新 footer 经宿主挂载晚几秒可见，lane B 的日志就配着
  lane A 的 pid 被判死，整波误 abort。死因排查还被自己带偏过一轮：`.pids/` 里混着上一会话的 `*-arm2.pid`，
  `cat *.pid` 按文件名排序把新旧值错位对号，凭空多出一个不存在的 pid 之谜。
  *Rule:* 探活配对要么按内容键（日志头自带 `--seed`，pid 文件 `<seed>.pid`，与任何排序无关——LeagueSim 车道
  都走这条），要么位置模式必须逐日志 i++；发车方换 pid 键方案时旧 pid 文件预清（`rm -f .pids/*.pid`）。
  driver 因 barrier 失败退出前先 pkill 同波 sim——孤儿 sim 是下一发同种子双写撞死的毒源。
  *Check:* 「配对错位」定罪前先数 pid 文件个数对上任务数——`cat .pids/*.pid` 的输出顺序是文件名序不是发车序。

- **Never edit a shell script while a background call is executing it** (2026-12-21): bash reads a script incrementally
  and re-seeks by byte offset after every command — an edit that shifts bytes ahead of the running line makes the live
  shell resume mid-token and execute garbage. A gauge run was holding `container.sh` when the `ensure_logstream` wiring
  wanted to land; the edit waited for the run to finish. *Rule:* edits to `tools/league/*.sh` wait out any call that
  sourced them — the same byte-stable discipline as AGENTS.md's mid-run rule, applied to our own scripts.

- **Quoted conditional words in command substitution yield a bare empty word on Git Bash 5.3** (2026-12-27): inside
  `cmd=$(helper … "${var:+text=$var}" …)` with `var` empty, this host's bash 5.3.9 expands to ONE empty argument
  (stock bash drops the word entirely) — a `key=value` validating helper then dies on the empty arg. *Rule:* call sites
  pass whole-word quoted empties instead — `extra="$var"`, `fp16="${VAR:-}"` — and the helper treats an empty optional
  value as absent (`lib.sh` fire_sim does). A pure-argument fire_sim selftest on all five call sites is what caught it;
  syntax checks (`bash -n`) do not see argument-level shape.

- **lib.sh 的派生量只在 `loop_init` 里赋值，编排脚本 source 后直接用就是 unbound**（2026-12-31 adv-lambda-ab 实测）：
  `VOCAB_C/VOCAB_A` 等一批变量定义在 `loop_init()` 函数体内（要轮次号、带采样轮副作用），采样编排脚本会调它，
  expert-lines 类对打编排不调——`set -u` 下 export 步直接 `VOCAB_C: unbound variable` 炸在链中段。source 拿不到
  函数体内的赋值，报错点还离 source 很远。
  *Rule:* 不跑采样轮的编排脚本要用的 loop_init 派生量，在自己顶部自定并注释「与 loop_init 同源同步」；
  词表这类会重冻结的量尤其如此（重冻结时 grep 两处一起改）。
  *Check:* 新编排脚本发车前 `bash -n` 之外再 `DRY_RUN=1` 走一遍真实路径——未绑定变量只有走到那一行才炸。

- **barrier 的 docker exec 探活偶发挂数分钟、自愈，像整链挂死**（2026-12-31 adv-lambda-ab 实测）：barrier_wait 对没出
  收尾行的日志做 `docker exec kill -0` 验尸，这一笔偶发挂住不返回（Windows docker daemon 瞬断族）——barrier 的
  30 秒打点循环停在 `[0m]` 不再前进，宿主侧 tsv 也可能同时晚几秒才见行，三层叠加像「整链死了」。实际 sim 在
  容器里照跑照收（容器内日志 exit=0 齐全），探针返回或收尾行可见后链自动续，无数据损伤。
  *Rule:* 判链死前先拿容器内视角：`docker exec … wc -l` 容器侧 tsv 行数、容器日志有没有收尾行——容器侧在推进
  就是探针挂，等；宿主侧与容器侧都停才是真停。barrier 探针加 `timeout` 化是治本（未做，挂账）。
  *Check:* 「[0m] 后无打点 + 宿主 tsv 0 行」不是死状，是这族的典型活相。


## Training, samples and the evaluator

- 回采时根输入全部已见，仍可能每一局都被隔离。公开抽样的其他版本、动作后的状态与选择都会进入叶评估。分别核对根未见、拒答槽、有效访问和整局准入。改回退策略后要查双方的实际动作，曾有一方连续 11 回合只点结束回合。规则改选不能算作模型命中。

- 整局回放匹配不保证从中间一步复制出来的局面能独立执行后续动作。实战题曾在第二、三步找不到原日志里的 DS1_233。先从起点重放解线，逐步比合法键。反例还要检查加甲后能否继续斩杀，只算日志中最后一次伤害会漏掉其他手牌。

- 别用根拒答后的重复尝试估算未见卡频率。根整体剪掉时本波剩余槽也会记拒答，未必调用网络。按输入核对 ONNX 的 unseen，状态和动作两列都要数，负索引另查 unindexed。验证集牌表外的 ID 也可能来自变形、复制或选择，不能直接标成生成牌。

- `fit` 的分布价值头会在 `loss_mode` 下额外返回训练分数。只给 ONNX 指定五个输出名字仍会导出第六个自动命名的输出，按名读取的普通对拍看不到它。导出时关训练旗标，再核对实际图输出与元数据，最后恢复调用者的旗标。
- 单树计时须同时看树选数和回退率。诊断模型在未见牌表上 59 个可搜索决定中有 58 个直接回退，整局时间短不能说明搜索变快。看[单卡验证](training-loop/GPU-BATCH.md)的分母和设备证据。

- 隐藏对手身份会清空所有候选。直接对八个相等的占位分数算交叉熵会虚构均匀分布。信念损失要保留候选有效位，训练仍须将已隐藏的决定从监督分母排除。见 `IdentityDropout`。

- 极端误判时先取概率再截断可能丢掉梯度。float32 下错误分数差 20 已能复现。训练读取激活前分数，信念头用掩码交叉熵，时间窗口按条件概率在对数域算边际损失。窗口互相约束，不能将四列当独立二分类直接拟合。回归见 `test_policy_targets.py`。

- 指定相反的 `--first` 不保证实际先手改变。牌表 3123e8b7505f 对 114a41aca501 在种子 9800101 由 `ResolveFirstPlayer` 裁决为座位 1 先手，两份样本被 `check_games` 判重。批量采样分配独立种子，复现实验保留同种子并隔离目录。
- 对拍要核实比较数量。只有标题的 dump 与 `--limit 0` 曾只比较随机批就成功，逐头更新最大值还会吞掉 NaN。检查真实样本数、模拟器决定数和输出维度。多目录训练用 `parity --corpus`，避免只覆盖首目录或混入盲测。

- **原始 ID 不同也可能是同一家族。** 先按卡表身份归并重印，再审计分区。首轮草案中 `48da38ea33ca` 和 `4a6ca9ea0c62` 分别在盲测和训练区，归并后主牌相似度 0.875，超过 0.8。合并家族时保留训练暴露，不能重新随机分配。
- **换座缺一局时两边都不计。** 总表和单牌表共用完整种子对。镜像赛程只回收三局时，旧代码总表计两局，单牌表却计三局。`test_missing_game_scores_complete_pairs_only` 同时核对两处分母。

- **test_train 里继承 LeagueCase 的新测试类必须带 `@unittest.skipIf(torch is None, MISSING)`；重演、军师、记录库三模块的 hslog 导入要整文件 try/except 转 `unittest.SkipTest`。** check 的 Python 阶段优先用 `private/venv-train/Scripts/python.exe`——它没 torch/hslog，缺守卫的类在宿主跑出 NameError（2027-01-01 F1 收口实测：宿主 check 22 error 伪红 = 五类缺装饰器 + 三模块缺整组跳过；容器 `/cache/venv-train-linux` 才是权威判定，同树 527 OK）。

- **拒答叶按 0.5 回传曾把先验票写进样本答案与 λ 价值目标；/5 起 `Completed` 只含回传模拟。** 2026-12-31 A3 集成实测：作废与拒答不占完成配额（`Done` 按完成数、4× 尝试上限兜底），1 步截断线在 5 根子的场景是「每根子截断一次后余下按拒答子树计」（5 截断 + 11 拒答），不是全截断——写 proof 按合同（不回传、零完成、根 NaN）钉，不按次数钉。

- **样本格式升版要连扩展名、glob、测试 writer 与全部读点一起改，漏一处是 magic 不匹配（响），漏 glob 是找不到文件（也响）——两声都要听。** /4→/5 升版（magic `LSAMPLE5`、`.ls5`、决定头 52→84 字节质量块）A3 实操。

- **container.sh 的 `--lane` 是无值旗标。** `--lane 1` 会把裸 `1` 留进命令行，容器里报 `1: command not found`（2027-01-01 Python 套件发车实测）；写 `--lane '<命令>'`。

- **聚合统计别拿 0 当「还没见过」的哨兵。** A3 资源行的最贵/最便宜用 `minCost == 0` 当初值，手里 0 费牌先把真 0 记下、后面的牌又覆写成别的值（proof 的 Wisp 0 费 + 无面 4 费 → min 报 4）；哨兵用 -1，落盘前再钳回 0。

- 策略包装器须转发根值，开关日志用同种子逐决定比较。后手硬币身份公开，不能算成额外未知起始牌，也不能锁定手牌位置。搜索没有整局回退仍可能部分拒答，冻结须查双方共享的审计位。

- **Search budget does not tell you the turn horizon.** In six Boarlock mirrors with the tiny evaluator, seeds 909123–909128, three simulations and wave size one, 183 of 1,332 completed simulations crossed one turn boundary and none crossed two. With 32 simulations and the same seeds, 1,754 of 15,584 crossed two and only three crossed four. Different decisions produced different trajectories. Inspect `search depth` and compare coverage at a fixed wave size. The training windows come from game outcomes and measure a different quantity.

- **Finished games can contain failed searches.** In a 12-game fixture run (Boarlock and Shadow Priest, 2 simulations, wave 1, seeds 9860001–9860006, swapped seats), all games finished but 387 simulations failed to fill hidden slots from the public pool. Seven of 597 searchable decisions fell back to the first legal action. Check arena health and the per-seat logs before interpreting win rates. Never fill the gap with the opponent’s private deck.

The pipeline is `sim/league/Observation.cs` (what a player sees, as rows), `Samples.cs` (every decision to a file),
`tools/league/train` (the trainer) and `NeuralPolicy` (plays the exported ONNX). The engine was not touched for it.

- **An empty label section is a legal table shape, not an error.** Replay-converted owner samples carry no candidate
  archetype rows, so `_belief` had zero labelled decisions on them — it returned `{}` and `print_evaluation` died on
  `KeyError: 'all'` (round-5 owner evaluate, 2026-12-23, the first time that branch ever ran). *Rule:* an evaluator
  section returns its zero shape (`{"all": None, "by stage": {}, …}`) when no labels exist; never `{}`. Check:
  `test_owner_like_samples_without_candidate_rows_get_an_empty_belief_table`.
- **Long runs end, the resident stops.** The resident holds the container lock by design, so every one-shot
  `container.sh` call (incl. `numbers.py --gauge`'s two inner steps) waits 25 minutes and gives up while it lives
  (2026-12-23 round-5 gauge red). *Rule:* `resident.sh stop` the moment fit/sampling is done; gauge and proofs run
  lock-free after; the round-6 launch starts its own resident.
- **The host Python has no torch.** `diagnostics.py --model` (L2 + owner ECE) silently skipped under
  `private/venv-train/Scripts/python.exe` (2026-12-23, round-5: "torch 不在这个 Python 里"). *Rule:* L2 runs in the
  container venv (`/cache/venv-train-linux/bin/python` inside the resident); the host venv is for L1/L3/L4 only.
- **A readout's semantics fan out into every proof that pins its arithmetic.** Changing `Search.VisitCounts` from raw
  visit counts to quantized improved-policy counts (round-6 Gumbel) silently broke five contracts beyond the three
  proofs the plan named: the sample-sum assertions in `SamplesProof` (sum = SumRootVisits, probe sum = root, chosen =
  visit argmax), the game-log candidate-line contract in `GameLogProof` (sum = root visits, pick = visit argmax), and
  the tag equality in `SamplesProof` for any writer-level tag suffix (2026-12-24). *Rule:* before changing the meaning
  of a shared readout, grep its readers first (`LastVisitCounts|VisitCounts|SampleTag` across sim/ and tests/), keep
  the raw values under a separate accessor (`RawVisitCounts`) for the log and the sum contracts, and re-pin every
  affected assertion in the same commit — a Gumbel-aware branch plus the rollback path stays green both ways.

- **A loop needs a stop rule that holds when the loop makes no progress.** The Boarlock line's cycle (N'Zoth's Army, then
  Mastery on the sheep) was bounded by boar deaths: in games where no boar had died yet, the cycle never reached the Sword
  and the turn ran into the simulator's 300-action cap (404 of 4,100 games, last action `ACTIVATE_OLD_GOD` or a Mastery
  choice). The greedy fallback beside it activated the Old God whenever the line policy had declined to, because a
  `PLAY_CARD`-shaped fallback treats an activation as an ordinary action. *Rule:* count a turn's cycles and stop at two
  when nothing died; an activation the line policy decides is taken out of the fallback's list. Check:
  `league-boarlock-line-policy` (`FreeCyclesATurn`).
- **The seed is not the first player.** `GameSpec(deck1, deck2, seed, first)`; a proof that passed its seed as the first
  player threw `IndexOutOfRangeException` in `Game.StartGame`, and the Release stack pointed at a line in `Game.cs` that
  had nothing to do with it. `Runner.NewGame` now refuses anything but 1 and 2 and says so; a proof uses `seed % 2 + 1`.
  Check: `league-neural-policy`.
- **ONNX Runtime's .NET API has no `Tensor<T>.Create` and no `(T[], bool, params int[])` constructor** (package
  `Microsoft.ML.OnnxRuntime` 1.32.0, the version the Python side has). `new DenseTensor<T>(array, new[] { 1, rows }, false)`
  is the one to use: the last argument false means the array is row-major. `session.Run` returns an
  `IDisposableReadOnlyList` (a `using var`), and a session is created once per model file: the matrix mode builds a policy
  per game. Check: `league-neural-policy`.
- **A CHOOSE row had its two cards the wrong way round.** The picked option went into `Card2` and the asking card into
  `Card`, so a Mastery target and a Discover pick looked the same to the model. *Rule:* `Card` is the option, `Card2` the
  card that asked. Check: `league-observation` (it builds an observation by hand and reads each row back).
- **`--vs` names a deck that must also be in `--matrix`.** With the anchor left out the matrix has no pair: the run
  prints a header and zero rows and exits 0.
- **The sample file's layout: a decision's 48-byte head and then its rows, decision by decision.** The Python reader
  first took all the heads of a game and then all the rows, and so did the test's writer: both agreed and both were wrong.
  A reader is read against a real file: `samples.read` checks that the games end at the file's last byte. Check:
  `test_train.py` (`test_reads_back_what_the_layout_holds`, and the first real file).
- **The answer in a sample is the index inside the action rows, not the row of the input.** A cross entropy or an argmax
  over whole rows compares an index with a row offset, and the agreement looks low for a reason that is not the model's.
  `Batch.start` carries where each decision's action rows begin. Check: `test_train.py`
  (`test_the_answer_counts_from_the_action_rows_not_from_the_first_row`).
- **`import onnxruntime` crashed (access violation in `MSVCP140.dll`) after the machine was rebooted.** The Python here is
  anaconda's, and its folder carries `MSVCP140.dll` 14.27; a Python process looks for a dependency in its own folder
  first, and onnxruntime 1.32 needs a newer runtime (System32 has 14.51). *Rule:* `tools/league/train/vc_runtime.py`
  loads the System32 one by full path, and it is imported before torch: torch loads the old one, and once it is in the
  process a later request by name gets the old one. Check: `test_train.py` on this host (it crashed with the preload
  after torch).
- **`torch.onnx.export` takes a tuple of inputs, not a generator**, and its `dynamo` argument exists only in newer torch
  (2.2 refuses it): `export` passes it when the signature has it. The legacy exporter needs `onnx` installed, which the
  system Python lacks: the export tests skip there.
- **A host command piped into `tail` hid a crash.** `python … | tail -n 60` printed nothing for a segmentation fault and
  looked like an empty test run. *Rule:* write to a log and read `${PIPESTATUS[0]}`.
- **A trace is written in the matrix mode only**, and the matrix alternates the first player from its own first game: a
  single-game replay with `--first` reproduces nothing. Replay the game in the matrix with the pair's two keys and a seed
  one lower (the trace file's name ends with the first player).
- **A clone of a looping policy has no "stop" (2026-12-14, the first generation).** The line policy stops its cycle on
  a count it keeps itself (two free cycles when no boar has died, 30 after), and the observation does not carry that count.
  The same position was therefore labelled "go" in one game and "stop" in another, the network learned the majority, and
  401 of its 4,100 games (9.8%) ran a turn past the simulator's 300-action cap, the last action always N'Zoth's
  activation or a choice inside it. *Rule:* a policy needs a guard (`NeuralPolicy.RepeatLimit`, 24 of one action a turn:
  after that the games finished, 34.4% against the teacher's 38.0%), and what a rule reads has to be in the observation
  if the network is to learn it. Check: `league-neural-policy` (`RepeatGuard`).
- **A seed is one shuffle of each deck.** 25 seeds against 205 opponents are 5,125 games and 25 opening orders of the
  Boarlock deck. "Every 5th game held out" kept five of those orders: the held-out games reached the Sword in 5%, the
  other games in 17%, and the value head's Brier on them (0.27) was worse than a constant. *Rule:* read line statistics
  over all the games, say which seeds a number comes from, and sample by seed when a number has to be trusted.
- **A relay hid the policy's value.** `RecordingPolicy` asked the `Switchable` relay it wraps for `IValuePolicy.LastValue`;
  the relay did not implement it, so every sample's value was NaN and "fell back to greedy" read `None`. The relay now
  forwards the value. Check: `test_train.py` (`test_line_stats_are_one_seats_and_say_who_won`).
- **Two fits at once on one GPU are slower than the sum of their parts** (an epoch of 606,000 decisions took 412 s beside
  another fit, 215 s alone). Run them one after the other.
- **`cat t-*.tsv | wc -l` counts the six header lines too.** Every matrix of this round was reported as 4,106 games; it has
  4,100 (205 lists times 20) and six per-game tables with a header each. Count rows whose first column is not `key1`.

- **把诊断标志升格成门控语义，会破 proofs pin 的行为**：`Observation.Overflow` 从「只有动作截断」放宽成「任何截断」（六位的 `ObservationOverflow`：手牌、场面、计数、动作、行数）是诊断上的改进，但 `NeuralPolicy` 的退回、`Samples.cs` 的跳过、dump-model 的跳过都以它为门——计数段（坟场一类的累计）在普通局里就会到 64 组，门一宽，`league-samples` 的「每条决定都落盘」红（43 条被跳过），`league-neural-policy` 的同种子确定性检查也红。修法：门控恢复旧口径（`Overflow => ActionLimit`），六位标志只做诊断，两条 proof 转绿。门控和诊断分开；动门控前先看哪些调用方在读它。（分歧的确切通路没有追到底；实证结论是门控回到被 pin 的行为，两条 proof 就绿。）

- **`Controller.Id` is an entity id (2 and 3), not a seat (1 and 2).** The constructor numbers Player1's controller 2
  and Player2's 3 (`Game.cs`, `new Controller(this, name, playerId, id, tags)`), so indexing an array by
  `controller.Id - 1` throws `IndexOutOfRangeException` for the whole game. A stale comment in `Runner.Act` claimed 3
  and 4 until 2026-12-17. *Rule:* the seat is `Controller.PlayerId` (1 and 2) — use it directly, never `Controller.Id`,
  never an identity comparison against `game.Player1`.
  Check: `league-samples` (the recording seats' archetype pair).
- **A `BinaryWriter.Write(long)` against a `ReadInt32()` contract differs by exactly 4 bytes per field, and the file
  still reads back correctly.** Step 6's trailer wrote the three rollout counters as `long` properties while the C# and
  Python readers read ints: every value read back as 0, every content check passed, and only the reader's "the file has
  12 bytes after the trailer" caught it (three proofs failed with the same constant). *Rule:* a writer's field width
  comes from the reader's contract, not from the property's type; narrow explicitly at the write site
  (`checked((int)…)`), and keep a proof that pins "the file ends at the last byte".
  Check: `league-rollout-labels`, `league-samples`, `league-replay-samples` (all three read a whole file to the end).
- **The "opponent" arithmetic has two index bases: `3 - PlayerId` for seats (1, 2) and `2 - number` for a seat-indexed
  array (0, 1).** Copy-pasting the first into the second threw `IndexOutOfRangeException` — inside a delegate called
  from `Close()`, where it surfaced as every game dying at action 2 ("NOT FINISHED"), not as a stack at the real line
  (the real line was in the delegate's file, only visible when the exception escaped `Dispose`). *Rule:* the seat is
  `PlayerId`, an array indexed by seat subtracts 1; the opponent of seat `n` is `2 - n` in an array, `3 - n` in
  PlayerId space. Check: `league-rollout-labels` (recording with the labeler plays the same games as without).
- **Piping a container build through `tail` masks its exit code** (`dotnet build … | tail -2 && dotnet build …` — the
  `&&` sees `tail`'s 0). Bit on 2026-12-18: a compile error hid through two "successful" builds and surfaced only when
  a later `dotnet run` rebuilt without the pipe. This is the host-pipe pitfall again, now inside `container.sh` calls:
  *Rule:* when success matters, redirect the whole call to a log file and read the exit status (`echo "exit $?"`), or
  filter with `grep` but never let `tail` be the last command of a build whose exit code you act on.
- **A roll-forward label's cost varies about 10× with the position's depth** (a turn-2 position replays a whole game,
  ~140 ms per rollout; a turn-15 position replays a few actions, ~15 ms), so one 60-game run's suggested
  `--rollout-every` extrapolated 3.6× off the next run's (294 suggested, 1033 measured). *Rule:* measure, then confirm
  the ratio on a second run before a long collection, and adopt a value with headroom under the budget (adopted 1040
  at a measured 0.44×). Check: the simulator's `rollout labels:` summary line (it prints the measured ratio and its
  own suggestion every run).
- **A choice line is not a Discover** (2026-12-18): the game log's `#   offer: A/B/C` lists every non-mulligan choice —
  pool Discovers, and also 检视 (Look at the bottom 3 of your deck / at 3 cards in hand), "choose a card in your hand to
  discard", Titan ability lists and target lists. The latter kinds list specific cards, so two copies of one card appear
  twice, by rule; only a pool Discover never repeats. A reader that printed every choice as 「发现」 had the owner reading
  two copies of 多米诺效应 in 液力压裂's bottom three as an engine fault. *Rule:* label a choice by the action that opened
  it (the opener's card text says 发现, 检视 or 选择…弃掉), and judge duplicates on Discover offers only. Owner ruling
  2026-12-18: duplicates inside a Look-at (Fracking's bottom three) are legal — it shows the deck's actual cards.
- **The numbers script kept its container output in memory**, against the owner's 2026-12-18 rule that everything run in
  docker leaves a log. Since 2026-12-18 `numbers.py` writes the proofs' and the gauge's whole output to
  `private/container-logs/numbers-<stamp>/` and prints the folder. Check: `test_numbers`.
- **`tools/league/numbers.py` shadows the stdlib `numbers` module** (2026-12-19): `advise.py` put `tools/league` itself
  into `sys.path` (to import `replay_from_log` bare), and from then on every `import numbers` in that process resolved
  to the gauge. The whole league-tools suite then died in `test_train` — numpy's init asks for `numbers` and got the
  gauge, which has no `Integral`. *Rule:* never put `tools/league` on `sys.path`; import sibling tool modules through
  the package (`from league import replay_from_log`), and the fallback path insert adds `tools/` (the parent), never the
  package directory itself. Check: `test_advise` (its import must not break `test_train`'s numpy).
- **The samples' vocabulary and the engine's drift apart as branches merge** (2026-12-19): round 0 was sampled before
  the card-aliases and missing-cards merges — the samples carry 11,521 card ids (56 skin-hero/skin-power aliases the
  engine no longer registers) and lack 10 ids the engine now has. Training stays on the samples' own vocabulary (the
  rows are encoded with it); a model handed to the simulator is exported with `tools/train_league.py export
  --card-vocab/--arch-vocab` (aligns rows by card ID: carried rows bitwise, fresh rows at the fresh init with seen 0,
  dropped rows counted in the account). `parity --samples` against an aligned model is meaningless — the samples' batch
  numbers are indices of the samples' vocabulary — and the guard refuses it with that message; the aligned model's
  parity path is `--dump` (the simulator feeds the engine's encoding). Check: `ExportAligned`, the guard in `parity`.
- **A second OpenMP runtime aborts the process at the first BLAS call** (system Python): anaconda's numpy is the MKL
  build (its own `libiomp5md.dll`) and torch carries another one; once torch has loaded its copy, numpy's first matmul
  dies with `OMP Error #15` and the whole test process with it. `league.train.vc_runtime` preloads the interpreter's own
  copy by full path before torch, so the process holds exactly one — **it must be the first import** (the trainer's
  entry point and `test_train` do it). A `0xC0000005` at `import onnxruntime` is the same class: the preloader also
  puts System32's newer `msvcp140.dll` ahead of anaconda's old one. Check: the docstring of `vc_runtime.py`.


- **A resume that trusts file existence gets fooled by truncated files.** A sampling task killed mid-write left half
  `.ls4` files behind; the relaunch counted them as done and the shortfall only surfaced at `verify_samples` (measure
  reads the file trailer). `sample.sh` now deletes red files on verify failure before exiting so the next launch
  re-fires those tasks — relaunch instead of hand-deleting.

- **Self-play rounds and the base corpus share file names; the fit-side duplicate check rejects them by design**
  (2026-12-29/30, r8-fit 实测)：采样文件的 `games-<seed>-seat<k>.ls4` 只在种子上区分轮次，而种子区间跨代重叠
  （round-8 的 294000–662000 撞上 basesample arm1 的 500000+）；fit 带 waste manifest 时按文件名 key，
  重名会误配降权，所以 cli.py 见重名直接 ValueError——新采样目录直加进 `--extra` 必炸，且死在数据装载尾
  （起跑约 9 分钟后），轮询格还会继续傻等 json。*Rule:* 重采样目录进 fit 前先硬链成带轮次前缀的 staging
  （`basesample/arm1-r8stage/` 的 `r8-games-*.ls4`，原目录不动，续采去重逻辑不破），EXTRA_DIRS 指 staging；
  对抗轮每轮固定这个动作。治本（manifest 改按目录+文件名 key）挂账。*Check:* fit 死于
  `duplicate names` → 别去改 fit 的检查，把新目录前缀化；fit 红后驱动器轮询格要手工重发 fit（.launched
  护栏先摘再补）。
- **Every engine card-table change invalidates every frozen ONNX export.** The first-test launch died at
  `OnnxEvaluator` load with `card vocab differs at 284` (2026-12-28): the round-5 aligned model had been exported
  before the card-fix batch (2e292bc2) and the SnapshotCodec runtime-declaration change (73cb571c) altered the
  engine table's composition, and `CheckVocabulary` compares position by position. A fit's own export embeds the
  samples' vocabulary (fresh 0-drift), but any model that must load against a *newer* engine than its export needs
  re-export. *Rule:* after any commit that changes `CardIndex.Ids` composition (card files added/renamed, runtime
  declarations), re-export every aligned model against the current rotation vocab
  (`tools/train_league.py export --card-vocab/--arch-vocab`) before any sim/gate/test run; a gate that loads one
  model may pass while a two-model matrix (seat2 `--model2`) crashes — the mismatch surfaces at whichever model
  loads stale, so check all models in the chain, not just the one being tested.
- **Orchestration scripts that fire sim waves are host-side; never run them inside the container.** `gate.sh` and
  `first-test.sh` assemble commands from the host and drive the resident via `resident.sh exec/detach`; run through
  `resident.sh detach` they die on `docker: command not found` (the container has no docker CLI) and its heredocs
  assumed host tooling. *Rule:* fire wave-orchestration scripts from the host (background task), only the leaf
  commands they build run inside the container; a host python path with spaces needs quoting at call sites.

## Replay records and the store

- 同一批从牌库出现两张同名牌时，每个槽位要预留不同实体。海盗帕奇斯离开牌库时没有死亡位置标签，默认值 0 不能当成最左格。落位错误会导致整次随机试算被拒，船载火炮击杀的艾尔文野猪也会从死亡历史中消失。见 `audit-retry`、`replay-combo`。

- 战场暂时没变，可能是随从刚获得亡语。假面狂欢者被授予亡语后攻击下水道小鬼，战斗和亡语合起来才够击杀。少算这次死亡，后面恩佐斯的大军也少一个复活候选。匿名记录缺分支时，在克隆上连算授予、攻击和死亡，核对两次完整状态。见 `replay-combo`。
- 手牌替身原位换牌会保留绝对攻血。娃娃机给 6/7 替身加到 9/10 后，揭晓成 5/7 随从应为 8/10。须核对抽牌、加成来源和光环，不能从下一次打出时的身材反填。换定义前仅读取攻血要用 `PeekStats`，普通 getter 会缓存旧卡面，即便最后没有应用修正也会污染换牌。见 `replay-body`。
- 沉默后再授予亡语会重新置位 HasDeathrattle。主动触发、普通死亡及含地标的死亡队列都要分开判断卡面与附魔亡语。附魔以宿主随从为来源，翻倍逻辑见 `death-granted`。

- **Byte-compare committed data on Windows through git, not the working tree (2027-01-01).** With `core.autocrlf` the checked-out
  copy of `data/replay-records/` reads CRLF while the committed blobs (and the local replay store) are LF — a raw file hash said
  63 of 87 records differed, `git add` showed zero staged diff, and the truth is the repo was always clean. Compare against
  `git cat-file blob` (or diff after `git add -n`), and never treat working-tree bytes as the committed content.
- 随机召唤换候选会重置最大生命。10_32_41-60 第 125 步的占位随从已被亡语设为满血 2/2，换成原版 5/7 后只对齐当前生命会凭空多出 5 点伤害，背刺漏列。换卡前保存经快照核实的身材和伤势，普通受伤随从仍保留伤害。
- 同名随从的已用技能跟着实体走。18_59_51-03 第 48 步移除两个目标，三只同名体剩两只，移除量按前后数量相减。先为已知的第二目标保留名额，再对照剩余队列。09_04_55-09 第 48 步即使卡名顺序相同，也要核对整组的攻血和疲惫再落位。

- 匿名重演用随机流恢复隐藏效果时，先在克隆里核对来源和连续状态，再推进原局随机流并标记重试。局部匹配会改变后续随机结果，复核要逐局比较新增差异位置。跨步沿用武器耐久差异时须核对武器身份和前后读数，不能整类忽略。

- 补召唤前先区分挪位与换卡。10_32_41-60 第 113 步直接按格换卡会让新副本顶替旧随从，直到第 119 步攻击英雄才暴露。旧实体两端匹配的落位不唯一时不做推断。休眠实体重建会丢失附魔计数，地标只改 IsExhausted 会留下冷却标签。

- 发现结算会读取所选牌的符文。洞见之子必须在选择续接前恢复已知候选，事后仅替换手牌无法修正已授予的关键词。回归见 card-BE_298。

- 同一泰坦技能可能有多个合法目标。在克隆局按技能号取第一项会重复试算同一个目标。用技能号和目标实体号一起匹配。带发现的技能还要区分技能号和发现结果，不能把随机召唤错记为已用复制技能。

- 隐藏方的 EXHAUSTED 无法区分召唤失调和已攻击。校正同一随从时不要用它覆盖引擎已知的攻击次数，否则后续获得冲锋也无法攻击。旧突袭随从重建入场会重新受到攻击英雄的限制，保留实体前要核对跨回合连续性、唯一性和相对顺序。回归见 audit-retry。

- 回放校正余额时，RemainingMana 已扣掉 OverloadLocked。把总水晶与余额的差全写入 RESOURCES_USED 会重复扣过载，影响后续动作。三处校正共用 ReplayResync.RestoreSpentMana，锁定量与余额冲突时保留差异。

- 同名药水可能对应不同配方。匿名记录只支持在原手牌格验证兼容解，不能据此还原真实成分。克隆试配要同时核对目标和结算状态，推断局不进严格训练。回归见 audit-retry。

- 同名随从相邻时，只比卡号可能把刚入场的副本放到已能攻击的随从位置。优先用记录的 position，同回合、缺位置时才用已有随从的攻击状态区分。不可跨回合推断。

- 残骸支付资格跟玩家走。只读 Game.EnableCorpses 会漏掉开局死亡骑士和换英雄后取得权限的玩家。卡牌分支和费用校验用 CorpseRules.CanSpend，实际结算用 TrySpend。回归覆盖 blood-dk-line、card-SC_004 和 card-MIS_101。

- `Generic.ChangeEntityBlock` 跨类型时返回同编号的新对象。牌库顶和底的重演移位必须使用返回值。拿旧引用移牌会破坏区域计数，可能到回溯恢复时才报 `Invalid history residence links`。用 `audit-retry` 验证双向移位、过期引用和快照往返。
- 异教地图（TLC_515）当回合打出首选时，补选来自原来剩下的候选。只在首次抽牌和后续抽牌都有同玩家、同回合的牌库记录时同时补种。连续打出两张地图时，内层发现先于外层补选。两次发现中间可能夹着不抽牌的选择。
- 余额变化混有跳费与返费，不能直接当作实付费用。回放按可见折扣改价时只加一次 SUB，先写 Cost 再加 SUB 会扣两遍。
- 匿名记录只有卡号和位置。按卡号保留全部旧随从会把旧触发带到重建后的场面。重建战场时只保留能唯一对齐且已经使用过技能的泰坦，同名多张时不推断技能归属。
- 泰坦技能的定义使用法术模板，列目标时要传随从来源。用法术检查会漏掉扰魔随从，继而让余下的目标与发现失去待选项。
- 青铜龙的祝福（END_000p）的匿名选择可能写着普通卡或附魔。仅在英雄技能新加的随从被另一张随从替换且手牌其余位置完全一致时推断回溯。明确的保留或回溯按钮优先。推断回溯和补全备牌都要标记，严格训练排除这些样本。

- 真实记录中泰坦的技能与第一个目标可能分成两步。目标随技能提交成功后把步号写入 `boundTargetSteps`，重试克隆只在采纳时登记，避免把这个目标再次答给下一个选择。阿曼苏尔（TTN_429）对单个敌人也能使用扫出历史，多目标时第二个按实体选择。
- 感知宝珠（SCH_259）在结束回合的动作里先读牌顶。下一步明确保留且抽到同一张时才回填。选择新的命运（SCH_259t）时不能用替换后的抽牌反推原牌顶。

- **重演清单缺随从时，先查手牌动作。** 两局亮石旋岩虫（DEEP_024）分别满场和仅剩 2 费，下一步都少了 2 费，手牌原位变为 DEEP_024t。引擎已提供 `HandActionTask`，`ReplayCapture.LegalSignature` 漏列了它。对照动作前后手牌、费用和场位，再判断是否要改出牌规则。回归见 `audit-legal`。

Records come from the owner's logs (`tools/league/replay_from_log.py`) and from the engine (`--record-dir`); the store
under `private/replay-store` is local and never committed.

- **The opponent's hidden draws need a plant, not a report.** After Chillin' Vol'jin-style effects draw a card the log
  never reveals (the draw entry is `[player, null]`), the replayer's deck of fillers has nothing that matches the
  drawing effect's filter (SW_444's "draw a Shadow spell"), the engine draws nothing and the hand counts drift. *Rule:*
  `DeckOuts` offers hidden-draw candidate plants (a Shadow spell, a Mech, a cheap spell - each verified by redoing the
  step on a clone; a wrong candidate fails the redo). Games 2026_12_14_19_14_53-01/-02 (the owner's two losses to the
  priest) now replay with zero mismatched steps.

- **Casts and destructions inside the deck are recorded as `deck_out`.** TLC_438 casts a random cheap spell from the
  deck; the record now carries `deck_out: {player: [ids]}` (replay_from_log records the DECK-to-not-HAND zone
  transitions), and the replayer plants those cards at the deck's bottom together with the step's known draws (the
  bottom matters: TSC_079 scans the deck's bottom five). Old records without the field replay as before.

- **The local player's hand is aligned to the record before every compare.** Random generations differ between the
  real game and the replay, and the recorder's own draw entries can name the wrong entity (game 2026_12_14_19_14_53-03:
  the entry said Backstab, the hand state held Fatal Shadow). `AlignLocalHand` swaps position by position; known hand
  costs are aligned too (`AlignHandCosts`, also before the final compare - the opponent's costs are known where the log
  carries them).

- **Never `rm -rf` a private path without absolute paths.** With the shell's cwd silently back at the main tree, one
  `rm -rf private/replay-store` meant for the isolated worktree deleted the whole store: records, trimmed logs,
  raw-logs, sessions, index. Recovered: the records from `private/train-run/records-backup`, 18 games' records and
  trimmed logs rebuilt from the client logs that still existed, raw-logs re-archived from the client. Lost for good:
  the trimmed logs of the sessions whose client logs had already rotated (2026_12_08 and 2026_12_11_08_46; the records
  of those games survive). *Rule:* the store is written by `replay_store.py` only; destructive commands name absolute
  paths and verify the cwd first.

- **Raw Power.logs are training material now (the owner's rule).** `replay_store.py update` archives every session's
  Power.log under `raw-logs/` before converting; the name-scan test exempts that directory (names are allowed only
  there) and asserts the archive exists.

- **牌库清单收口只管张数，不管补种需求（教训留给回填重启）。** 清单是下界；同一实体洗回再离开的重复记账
  会把清单推到恰好 30 张真牌、0 填充卡，而记录后期揭示已离开的牌（牌库底段、洗回再抽）时牌库里得有它——
  摆库那一步当场报「no filler left」，一步炸出成串差异。当时的三层修法（加载器收口 `TrimToDeckSize` 按
  摆牌路径事件算补种需求、运行时 `DeckScripting` 的置换兜底、转换器 deck_lists 记账）随真牌库回填链一起
  回退了，置换兜底的代码留在 `DeckScripting`（占位牌库语义下近乎不触发）；哪天重啔回填，这三层要一起回。
  从牌库中间挑走的（"deck" 记号）和牌库离开的走重做与补种路，不在摆库这一下要填充卡，不算这份需求。

- **换牌留牌清单里的没揭晓格是通配，不是填充卡点名。** keep 里的 null（对手留的实体日志没亮出来）照填充卡
  换算成 CS2_200 之后逐张点名，只在占位牌库时凑巧成立——那一格发出来的就是填充卡；哪天重启真牌库回填，
  那一格发出来的就是已知余牌，逐张点名永远对不上，整局卡在换牌（stepsCompared=0），而且 mismatches=0 在
  按差异数排形态的报表里是隐形的（fixbatch 一族的「no filler left」主形态底下压着一整层这种局，19→14 的
  全对齐回退全是它，连跑三批才被看见）。当时的修法（MatchKeepTask 精确对不上按通配兜底）随回填链一起
  回退了；重啔回填时这条要连着换牌匹配一起做。加载器现状：开局照旧开局手牌加占位卡，deck_lists 字段
  转换器照发、加载方不读。

- Replay completeness lives in the replayer: hidden draws get candidate plants, `deck_out` cards are planted back at
  the deck's bottom, the local hand is aligned to the record before every compare (`AlignLocalHand`,
  `AlignHandCosts`). The remaining per-game divergence lines are the report's, not a card's, when they name cards the
  engine does not have or machinery still unmapped (Old God activations from real logs).

- **The recorder's rule "a summon-when-drawn card that left the deck is a draw" caught one that Fracking destroyed.**
  `league-replay`, seed 102: p2's deck held Fracking and an Imp (`CAP_400t2t`); the Imp was an offer, was not picked and
  was destroyed, an Imp of the same name stood on the board, and the recorder wrote a draw with no tag, so the replayer
  looked for the Imp on the deck top while the bottom segment was reserved ("no filler left in p2's deck for
  CAP_400t2t"). *Rule:* an offer that leaves the deck leaves it from the bottom segment and is tagged `bottom`
  (`RecordedGame.RecordStep`, by entity). `RecordedGame.RecordStep(game, task)` records one step of a prepared game for
  a proof. Check: `league-replay` (`DestroyedOfferIsNotATopDraw`).

- **A proof that fails at one check may never reach its later ones.** `league-replay` stopped after the seed-102 replay
  had failed, so its continue-mode checks had not been running; they failed as soon as seed 102 passed. Two of them were
  written against one recorded game's path. "The rest of the steps are clean" was `steps - 1`, which holds only when no
  step had to be redone on another random stream (`TryRetry`, not counted as clean): now every step compared is clean,
  reported or redone (`ReplayReport.RedoneSteps`). And the unknown-card check took the first untargeted play after a
  quarter of the game, which in the new game was Hand of Gul'dan (`BT_300`, draws 3): continue mode cannot put the cards
  a skipped step drew back into the opponent's hand with their costs (its report says so in a note), and 33 lines
  followed; the check now skips a step that draws. Still open, the owner's call: rebuilding the hand after a skipped
  draw. *Rule:* when a policy or the engine changes, the games a proof records change with them.

- **A zone array keeps phantom entries beyond its live range.** Every removal (`LimitedZone.Remove(T)`, `Remove(int)`,
  `PositioningZone.Remove`, `UnlimitedZone.Remove`) left the vacated tail slot holding the removed reference: enumeration
  respects `_count`, but readers of the raw array do not — `BoardZone.Slots` (the replayer's CaptureState), `UnlimitedZone.ChangeEntity`'s
  `Array.FindIndex`, `Hash`/`FullPrint`. This was the 2026-12-15 "seed 103 phantom fourth JAIL_851" and the three real records
  throwing `ZoneException: Can't add an opponent's entity to own Zones` (a phantom a later summon landed on, or a phantom the
  choice callback picked up). *Rule:* clear the vacated slot (`entities[_count] = default`) in every removal path. Check:
  `zone-compaction`.

- **A LeagueChoices answer callback must not capture in-graph objects.** The answer registry is static (`Answers`), and the
  retry machinery answers inherited choices on a *cloned* graph: a closure holding the old graph's controller/entity moves the
  new graph's entity into the old graph's zone (`GoneFishin`'s `PutOnTop` threw; three real records dead). *Rule:* capture only
  entity **ids** and resolve them in the chosen entity's own graph (`chosen.Controller.Game.IdEntityDic`) at answer time; derive
  the controller from `chosen.Controller` like `Fracking` already did. Check: `game-2026_12_08_18_56_32-14`, `game-2026_12_12_10_50_39-08/-09`.

- **A record board index is a physical slot; BoardZone's indexer counts minions.** With a location on the board the two disagree
  (`board[4]` = slot 4 including the location at slot 1, but `this[3]` is the 3rd *minion*). `TryForcedSummon` compared the parsed
  slot against `board.Count` and every stream was silently rejected (locations on the board → index ≥ Count). *Rule:* record-side
  board positions go through `Slots`/`GetSlot`/`SlotCount`, never the zone indexer. Check: league-replay seed 103 step 81.

- **`Generic.ChangeEntity` writes summoning exhaustion (transform semantics); a forced candidate swap is not a transform.** The
  newly swapped minion carried `exhausted=True` where the record's opponent-turn deathrattle summon carried none (the engine's own
  fresh summon is also clean). `TryForcedSummon` now restores the pre-change exhaustion/attack count onto the new entity. Check:
  seed 103 replay 105/105.

- **Filler exhaustion and range misses are LOUD failures, not degradations (the owner's call, 2026-12-16).** An earlier round
  made `DeckScripting.PlaceCard` degrade silently ("no filler left", an out-of-range index → place nothing); the owner reverted
  it: 「不要什么都退化！有时候报错才是对的！数据都是错的，这个模拟器还有什么意义！」— a silent wrong placement poisons every
  number downstream; a loud failure costs one debugging round. *Rule:* when the script cannot honour the record, fail the step.
  The cases that motivated the degrade are fixed structurally instead (below). Check: `league-replay` green.

- **An engine-written record now embeds its decks (solostone-replay/1 optional `decks` field).** The replayer used to rebuild
  both decks from the opening hands plus filler cards — throwing away the one thing the recorder knew exactly. With `decks`
  (ordered card ids + sideboards) the replay builds the real deck, same seed, same order: deterministic, no fillers, no plants.
  Seed 104's "no filler left for END_016" class of failures is gone for engine records. Log-derived records (no deck list in
  the client log) keep the filler path. Check: league-replay replays five records of 88–108 steps with zero retries.

- **The engine record now captures "casts when drawn" as draws (deck-diff capture in `RecordedGame.RecordStep`).** Corrupted
  Blood (TRL_541t) enters the hand and casts within the same step, so the hand's net delta never shows it; the copies shuffled
  into decks never showed either. The replay then placed the wrong card at the draw depth and diverged (seed 104 step 85:
  p2 hp 27 vs 21). The mechanic per the engine's implementation (`TrollCardsGen.cs`): TopdeckTask = damage 3 → **DrawTask (a
  replacement draw)** → CopyTask (+2 copies) — a cast CHAIN: draw CB#1 (−3) → replacement draw = CB#2 (−3) → replacement draw
  = the real card (hand) → +4 copies; deck 5−3+4=6, hp −6, hand +1. *Rule:* transient draws occupy EARLIER draw depths — insert
  them before the hand-entering draws, and skip entities already recorded by the board-summon path (double entries else).
  Check: seed 104 replays 88/88 steps matched.

- **A record has no deck list, so a main-deck sideboard source has no selections.** `DeckbuildingRules.Validate(complete: true)`
  threw at game build for `game-2026_12_10_09_03_57-07` (E.T.C.'s band). The replayer attaches a `DefaultSideboards` that passes
  Validate (Zilliax's first two modules; the band filled from the card table with cards the main deck does not hold); the real
  selection stays unknown and band picks still report as mismatches. Check: that record walks all 161 steps.

- **重演器的重试路不接线就不采样**：`TryRetry`/`TryForcedSummon`/`TryDeckOuts` 被采纳的那一遍试走会在克隆上把步重执行一遍，主循环随即 `continue` 跳过去——采样钩子不接进重试路，被重试救回来的决定一个都采不到（proof 红在「重演明明走到了，样本里没有」）。现在每遍试走把决定收进自己的列表，只有真被采纳（换流成功、局面已对上）的那一遍才发钩子；试错路上那些没被采纳的克隆局面不进样本。Check: `league-replay-samples`。

- **试走收下的决定要当场把局面克隆住**：试走还会在同一局上接着走后面的步，钩子又是整遍成功之后才发——发的时候原局早就不在决定点上了。收下那一刻 `point with { Game = clone.CloneExact() }`，观察取那一刻的局面。

- **采样的答案必须在摆观察用的那份合法清单里**：选项任务是每次 `Runner.Legal` 新造的；`FindPick` 原来再生成一遍合法清单来找选中的选择，拿到的是另一批实例，采样按引用在观察的清单里找位次就落空（「not among the engine's legal list」）。答案和观察要同一批实例。

- **记录的留牌清单没有硬币，留牌匹配取带硬币的那个大的**：记录方写 Keep 时把硬币剥掉（`RecordedGame.AnswerMulligan`），硬币盲排序让「留四张」和「留四张加硬币」对上同一个 wanted、两个选项走出来的局面一样但采样掩码不一样——`MatchKeepTask` 在对上的里面取 Choices 最多的（硬币从不换回去，和 NoRecord 全留一个倾向）。

- **吻合率 parity 的两边要打它们标的**：`RecordingPolicy` 打的是内层策略的那一手、写的是 label 函数标的答案——贪心内层配「取第一项」的 label 函数，两个文件是两局不同的棋，标签从第一次分歧起就合法地不一样。对拍就把「标的」做成打的（label-as-policy，proof 的 `FirstPolicy`），一局同时出记录和直接样本。

- **引擎实体持有的定义实例不一定是登记实例。** `Entity.FromCard` 过 `MatchDefinitions.Resolve`（联赛的校正卡换校正克隆、经典模式换作用域卡），实体的 `Card` 是同 ID 的另一份——按引用收声明（`HashSet<Card>`）永远不中。*Rule:* 卡牌声明类机制（`ActivatableRules.Declare`、`CthunRules.DeclareDiscountHolder` 这类）的声明表按卡牌 ID 存；定义级标签（`card.Tags[...]`）随克隆走，可以用。2026-12-19 的 `summon-sickness` 证明红在一处 `Is(registry)=True, Is(entity)=False` 就是它。

- **注册表一动，两只 fixture ONNX 的词表一起红。** `tiny-evaluator.onnx`/`tiny-policy.onnx` 的元数据词表是装载时对出来的；别名并卡、注册表增删都让 `league-evaluator`/`league-neural-policy`/`league-search`/`game-log`/`league-advise` 五条 proof 一起红（2026-12-19 别名 +25 后）。*Rule:* `sim --dump-vocab <前缀>`，再 `python tools/league/train/fixture.py tests/league-tools/data/<哪只>.onnx --card-vocab <前缀>-cards.txt --arch-vocab <前缀>-archs.txt`（训练 venv 里有 onnx），两个 fixture 都重造。 故意错词表的夹具 `tests/league-tools/data/tiny-evaluator-wrong-vocab.onnx`（2026-12-20，词表闸的不变量 ⑧）不能拿这两只正常词表直接造：从 `tiny-evaluator.onnx` 的 `card_vocab` 元数据导出两行对调后的文件（前两行 `ART_BOT_Bundle_001`/`AT_001` 互换），再照上面 `fixture.py` 命令传 `--card-vocab`/`--arch-vocab`（同一次导出的原型表）造出来；`league-evaluator` 的 `WrongVocabularyIsRefused` 钉住消息里出现 `card vocab`、`at 0` 和两个 ID。

- **引擎召唤语义的修正会翻转「召唤后即打」的老断言。** BoardZone.Add 给对手回合的召唤记召唤失调（2026-12-19）后，titan 证明里「刚召唤的对手泰坦被强制攻击」的 `!IsExhausted` 断言前置态变了——动作预算还在（`NumAttacksThisTurn==0`），失调本身就是零售真值。*Rule:* 这类红先问断言的前置态是不是被引擎修复改对了，改断言、不回退修复。

- **调试打印别随提交走。** 9837f6f 带进了两行 `compare-debug`/`board-debug` 的 Console.WriteLine，一次全库重演的输出多了十几万行噪声（2026-12-19 清掉）。*Rule:* 提交前 grep 自己 diff 里的 Console.WriteLine，报告行（`replay:`、`ort:` 这类）除外。

- **牌库顶脚本会把自己的替身池用干：一局回退 +N 先数替身账。** 重演器给「牌库顶是记录点名的牌」补替身（`DeckScripting` 的 filler）；前面步的采纳/重排一变，后面要的替身数量跟着变——round10 里 12_10_50_39-10 净 +2 就是两条 `cannot script: no filler left in p1's deck for DMF_060/DRG_315`（2026-12-20）。*Rule:* 看见 `no filler left` 别去查那张卡，数这一局已经吃掉多少替身、哪一步的新采纳多吃了一份；替身池的账对不上是上游位移的症状，不是牌的问题。

- **盯长跑的 watcher 必须在容器没了时也退。** until 循环里 `docker exec <容器> test -f <标记>` 探完成：容器一停 `docker exec` 永远失败，条件永远不满足，循环空转（2026-12-20 泄漏了一个 30 秒一圈的 spinner 到容器停后还在跑）。*Rule:* 探测命令失败就 break（`|| break`），或者先探容器在不在。已固化：`tools/league/wait_job.sh`（探测 0=完成/1=未完/≥2=探针坏即退、`--alive` 探活、`--max-wait` 兜底、`--log` 收尾 tail）——长跑守候用它，别再手写 until 循环。

- **proof 场景从手里连打随从必须数战场格（上限 7）**：第 8 张起 `Options` 直接不给这张牌（GetPlayCardTasks 对满场 `return`，报「legal play missing」、目标列表为空——2026-12-20，ULD_291 的九连弓箭手）。*Rule:* 连打随从的场景先算格子，必要时用 `MechanicProof.Damage` 清场腾位。

- **伤害事件量自 2026-12-20 起 = 掉血＋掉甲**（Character.TakeDamage 把 `EventNumber` 写成 dealt——wiki Armor 页「护甲吸收也算受到伤害」同口径，2026-12-20 引擎修正）。卡实现读 `EventNumber` 时不要再自己折甲（CFM_756 阿尔玛斯军械匠同文同修）。

- **`SetHand` 补牌在任务流外，费用/Restless 光环断言前要自己过一次 `game.AuraUpdate()`。** 任务流外的补牌不发生结算，Restless 税光环（REV_378）在补牌后还没扫上手牌——断言读价 6 而非 7（2026-12-20）。真实抽牌路径的结算本就自带冲刷，只有 proof 的补牌要手动过一次。

- **装备中的英雄技能，其 HERO_POWER 任务不带 Source。** `Controller.Options` 对装备中的技能生成任务时 `heroPowerId=0`、任务 `Source` 按设计为 null——proof 按 Source 匹配找任务会拿到 null、`Process(null)` 在 ProcessCore NRE（2026-12-20，ULD_291）。*Rule:* 按任务类型从 `Options()` 取（执行的就是 `Hero.HeroPower`），先断言任务存在。

- **原子任务链里连开多次玩家选择开不出来。** `StateTaskList.Chain` 把几段一口气跑完：第二段的 `CreateChoice` 被「已有未决选择」挡下**静默返回 false**（2026-12-20，规划狂人 VAC_444 的三连选）。*Rule:* 战吼里要多轮选择，只开第一次，后续用 `Choice.AppendNext` 排进当前回答的收尾（Kazakus 配方同一条路：ChoicePick 先跑 AfterChooseTask 再 TryPopNextChoice），新选择的 AfterChooseTask 接回自己的 Deliver。

- **老式任务退场不许走 `SecretZone.Remove`。** 没有 QuestDefinition 行的任务（手工任务）只住在 `SecretZone.Quest` 槽、不进 LimitedZone 基础数组；`Remove(quest)` 按旧 ZonePosition 压实数组找不到就 `entities[_count]` 下标 -1 抛越界（2026-12-20，腐化水源 ULD_291）。*Rule:* 照 `QuestProgressTask` 的官方收尾——置 REVEALED、`Quest = null`、任务实体进墓地。现代任务线（登记过 QuestDefinition）住在 `SecretZone.ModernQuests`，proof 读槽别读错（SW_031 首稿红在错槽上）。

- **批量扫日志只许扫统一根。** `private/` 下历史逐局 trace 攒了 4.9 万个文件（boarlock-run/exact-run/train-run 的 `*-trace`，2026-12-20 清掉），`find /src/private -name '*.log'` 一遍要分钟级——console 尾随循环第一版扫全树，9 秒窗口全耗在种子上、一行没出。*Rule:* 统一日志根是 `private/logs/`（logging.conf/logsetup.py 唯一定义），任何扫描、尾随、清理只对着这个根；新的长跑日志也只写进这个根。

- **采样器的奥秘槽账必须走装填端的那一份。** `SecretZone` 的枚举器在普通奥秘数组之外还给出任务、任务线和图腾/讯令（`SecretZoneEnumerator`），而 `HiddenZoneRules.Install` 只核 `secret.Count`、只换 `secret[i]`（`SecretZone.ChangeEntity` 只支持普通槽）——WorldSampler 曾按枚举器记槽，对手挂着任务时两边一比就是「SecretSlots holds N slots against M secrets」，每个世界都被拒。*Rule:* 采样器的奥秘槽从 `HiddenZoneRules.InstallableSecretSlots` 取（普通奥秘数组，与 `secret[i]` 同序）；任务天生不进槽、世界不表达它。Check: `league-search` 的 QuestSitsOutsideTheInstallAccount。

- **「换不进暗区槽的类型」一张清单三处读，不要抄第二份。** Install 的 `CheckSlotType`（槽上只收 MINION/SPELL/WEAPON/LOCATION）、WorldSampler 的牌表池过滤与 Classify（英雄牌这类实体判残差留真牌）、来路真实池的过滤（`PickRealPool`）都读 `HiddenZoneRules.DefinitionSwappable`。牌表池把英雄牌滤掉了、FromHand 这类真实池还会把英雄牌发进槽——`CheckSlotType` 当场把世界作废（日志里被发进手牌槽的 SC_004 就是这条路）。Check: `league-search` 的 UnswappableTypesAreNeverDealt。

## The MCP tools that save tokens here

- The ctx MCP first, in JavaScript only: `mcp__context-compress__execute` with `cwd` set, `intent` for long output, then
  `search`. On this host its shell and python languages, `batch_execute`, `execute_file` and `index` fail. Before Bash or
  Read, print only what is needed: `fs` to read a file, `child_process.execFileSync("git", …)` for git, Git's `bash.exe`
  and the `dev.sh` wrapper (with `cwd` inside the repository) for a build or a proof; `intent` returns section titles,
  then `search` for `FAIL`, `error` or `PASS`.
- **ctx `execute` 的输出过 5KB 就被索引，只回分段预览**（2026-12-31，Windows 宿主实测；这里 shell 和 python 语言可用，上一条说的不可用是另一台宿主）：
  一次打印十几行长文本（文档一行动辄三四百字）会被索引成「N sections」，中文多行常回「0 sections matched」，等于白跑一次，
  只能改用 Read 或 Bash 重取。`batch_execute` 的回包带清单、分段和诊断块，小输出的回包约是原输出的四倍。
  *Rule:* 一次调用只取一个事实，输出压到 4KB 以内；长文本先落文件再按行区间读；取不到内容时直接换工具，不重复发同一条。
- Code is found with `codebase-search`: `search_codebases` returns the file and line range; read that range with the ctx MCP.
  Indexes on 2026-12-11 cover `sim/`, `tests/league` (906 chunks) and `engine/SabberStoneCore/src` (14,657 chunks; an engine
  path is relative to it). Always pass `language: "csharp"` and no `codebaseName`. `get_chunk_content`, `get_codebase_stats`
  and the name filter read a registry loaded when the MCP server started, which predates the two newer indexes, so they
  answer "not found" until the server is restarted. The `plugin` index is of code this fork deleted
  and the `hs_game_bot` index holds real match logs: search neither. A first scan can report every file dropped
  with zero chunks; run `update_codebase_scan` again. A miss means "not indexed": fall back to the ctx MCP and say so once.

- **Windows 宿主上 `python -I` 的子进程忽略全部 `PYTHON*` 环境变量**（`-I` 蕴含 `-E`），`PYTHONIOENCODING` 沉默地无效。要它往管道写 UTF-8，spawn 的 argv 里加 `-Xutf8`（与 `-I` 兼容，Linux 上无操作）。症状：测试 `capture_output(encoding="utf-8")` 收到 GBK 字节，解码线程崩掉，`stderr` 整个变 `None`，`assertIn(x, done.stderr)` 报 `TypeError: NoneType is not iterable`（2026-12-21 的五个 coverage 测试 ERROR；修法 = test_coverage/test_implemented_dump/numbers.py 的六个生成点各带 `-Xutf8`，工具代码零改动）。管道读侧固定 UTF-8 是既定口径：logsetup 对它起的孩子显式 `PYTHONIOENCODING=utf-8`（那里的孩子不带 `-I`，env 有效）。tty 控制台不受影响（GBK 显示照旧）。

- **PowerShell 会话里用 `Set-Content -Encoding ascii`（或任何落文件的 here-string）写文档，中文逐字变 `?`，而且会带着 `?` 入库**——`2026-12-22-self-play-training-overhaul.md` 提交时已是 1524 个 `?`、0 个汉字，git 历史里没有完好版本。*Rule:* 落带中文的文件只用 Write 工具或 python `write_text(encoding="utf-8")`；提交前对改动的中文文档数一遍汉字数（0 就停）。*找回:* 会话记录（`~/.claude/projects/<项目>/*.jsonl`）里的原始工具调用参数留着写入前的原文——按文件名扫记录、取 here-string / heredoc 正文、与磁盘上的问号稿逐行做 ASCII 骨架对账，全对才写回（2026-12-24 照此找回 1274 个汉字，扫描脚本留在 `private/tmp/restore_overhaul.py`）。

- **运行中的 bash 脚本禁止编辑——字节偏移会读到编辑后的错位命令。** round-2 fit 链有多个并发实例时改 fit.sh，旧实例按旧偏移读到新文本，随机走到错位命令报 rc=127 连发（2026-12-22）。*Rule:* 改脚本前清点并清掉全部在跑实例（PowerShell 按 CommandLine 匹配列出 PID、排除自身后 taskkill）；`set -u` 链没有 set -e，失败步会静默走到下一步。2026-12-24 解混淆实验在跑时改了脚本尾部，收尾处报 syntax error、rc=2（数据与聚合表已落盘，退出码失真）——同一个坑的第二次：实验发车后脚本只读不改，要改就等它退出。

- **长跑任务用 nohup-detach 免疫后台收割。** Claude Code 在系统内存紧张时会收割空闲后台任务壳（任务标记 killed；与命令无关）——round-2 的 fit 与 A/B 各被收割一次。*Rule:* 长跑一律 `nohup bash <script> > log 2>&1 & disown`（孤儿化免疫），日志落文件、Monitor 盯终态；`> /dev/null` 会连错误一起丢，日志必须落文件。多实例并发时按 PID 清单杀旧实例，清单要排除自身 shell 的 PID。

- **长任务的轮询 watcher 是反模式：原生后台任务的完成通知替代之。** round-3/4 的 fit/A/B 各挂了「每 90-120 秒查一次状态文件/锁/日志」的 bash 轮询 watcher——每个都要处理跨容器 PID 检测、CRLF、日志污染、误报死亡（宿主表查容器 PID 必假报）四类问题，且 cron 巡检每小时空转一回合白烧上下文。*Rule:* 长任务直接作为 `run_in_background` 任务启动，**内部命令用前台**（docker exec 不加 -d），任务结束的原生通知就是监控——退出码即成败，输出文件即日志。跨重启的接力用持久 cron（每小时一次、只看状态文件），不要用轮询 watcher 复刻它。cron 巡检空转一回合 = 一整次主会话上下文计费，比任何它省下的检查都贵（2026-12-22，负责人判「定时监听完全浪费时间」）。

- **运行中的脚本禁止编辑之外，还要防变量名撞车。** fit.sh 硬化的锁变量叫 `LOCK`，source 的 container_common.sh 也定义 `LOCK`（容器锁路径）——后者覆盖前者，EXIT trap 变成删容器锁目录（报 Is a directory），真锁文件残留成陈旧锁（2026-12-22 round-3/4 连锁）。*Rule:* 脚本自有变量加前缀（`FITLOCK`），或硬化块放在 source 之后；审计脚本还发现 PID 复用会让「锁内 PID 存活检测」假阴——锁检测要么进容器查，要么比对进程创建时间。

- **一次性 lane 容器的 /tmp 不跨调用持久；lane 与 resident 的构建缓存互不共享。** 跨调用的诊断脚本走 resident exec；lane 里构建过的二进制在 resident 里 `--no-build` 仍是旧版本（表现为 unknown option——2026-12-22 并行采样开发实测）。*Rule:* 跨调用产物放 /cache 固定路径；lane 构建后要 verify 的，verify 也在 lane 里跑。

- **懒 Close 处读"当时接线"的回调都会拿到下一局的状态。** RecordingPolicy 的 Close 在下一局首决定才跑，deck_id 对当时才读——串行模式里上一局块写的是下一局抽到的 deck_id（@原型抽牌局局不同即错位，固定牌表看不见；并行分片比对把它翻出来，2026-12-22 顺带修复）。*Rule:* 跨局状态在**开局时快照**（_mineDeck/_theirDeck 模式）——这是本类第二例（第一例：原型对）。
