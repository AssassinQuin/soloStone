using LeagueSim;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 德鲁伊这一批（batch-13-druid，15 张卡）的行为。登记在 Sets/League/LeagueCards.cs。
// 每张卡按文本钉住数值、目标和触发时机；最后一段是冒烟局（照 LeagueSelfPlayProof 的做法）。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class LeagueDruidProof
{
    private static void Check(bool value, string message) => Proof.Check(value, message);

    // 这一批的 15 张卡。
    private static readonly string[] Batch =
    {
        "VAC_949", "VAC_907", "TSC_654", "BT_130", "DED_002", "WON_014", "GIFT_10", "DMF_058",
        "VAC_518", "SCH_427", "AV_295", "TID_001", "TTN_955", "VAC_519", "WW_824"
    };

    [GroupProof("league-druid")]
    internal static void Run()
    {
        // 每一段各开各的对局，互不影响：一段里第一条不成立的检查就停那一段，全部段跑完后把各段的失败一起报出来。
        var failures = new List<string>();
        foreach (var (name, section) in new (string, Action)[] {
            ("New Heights", NewHeights), ("Overgrowth", Overgrowth), ("Lightning Bloom", LightningBloom),
            ("Moonbeam", Moonbeam), ("Capture Coldtooth Mine", CaptureColdtoothMine), ("Invigorate", Invigorate),
            ("Malfurion's Gift", MalfurionsGift), ("Solar Eclipse", SolarEclipse),
            ("Tortollan Traveler", TortollanTraveler), ("Lifebinder's Gift", LifebindersGift),
            ("Mistah Vistah", MistahVistah), ("Rheastrasza", Rheastrasza), ("Moonlit Guidance", MoonlitGuidance),
            ("Aquatic Form", AquaticForm), ("Sleep Under the Stars", SleepUnderTheStars), ("smoke games", Smoke)
        })
        {
            try { section(); }
            catch (Exception error)
            {
                // Proof.Check 抛的是不带类型的异常，别的一律带上类型名。
                string kind = error.GetType() == typeof(Exception) ? "" : error.GetType().Name + ": ";
                failures.Add($"{name}: {kind}{error.Message}");
            }
        }
        Proof.Check(failures.Count == 0, failures.Count == 0 ? "" : string.Join(" | ", failures));
        Console.WriteLine("PASS league druid: New Heights raises the Mana cap by 3 and grows an empty crystal; Overgrowth grows two;"
            + " Lightning Bloom refreshes two crystals, never the locked ones, and Overloads two; Moonbeam hits an enemy"
            + " for 1 twice, each hit with Spell Damage, the second only while the target lives; Capture Coldtooth Mine draws"
            + " the lowest or highest Cost card of the deck; Invigorate grows a crystal or draws; Malfurion's Gift discovers a"
            + " temporary Feral Rage, Wild Growth or Swipe that is discarded at the end of the turn; Solar Eclipse makes the next"
            + " spell this turn cast twice; Tortollan Traveler's Deathrattle draws another Taunt minion for 2 less;"
            + " Lifebinder's Gift gets two Nature spells from the pool or discounts the spells in hand; Mistah Vistah replays the"
            + " spells cast in the three turns after its Battlecry; Rheastrasza summons the Purified Dragon Nest only for a deck"
            + " that started without duplicates and the Nest discovers a Dragon for 4 less at each turn start; Moonlit Guidance"
            + " discovers a copy and draws the original when the copy is played the same turn; Aquatic Form dredges and draws the"
            + " card when its Mana is available; Sleep Under the Stars chooses three times among drawing two, five Armor and"
            + " refreshing three crystals; and smoke games with the batch finish with the invariants holding and every card played");
    }

    private static IEnumerable<Card> Copies(string id, int count) => Enumerable.Repeat(Cards.FromId(id), count);

    private static string[] HandIds(Controller player) => player.HandZone.Select(c => c.Card.Id).ToArray();

    private static string[] GraveyardIds(Controller player) => player.GraveyardZone.Select(c => c.Card.Id).ToArray();

    // 实体身上挂着哪张附魔（一张都没挂过时那张清单是空引用）。
    private static bool HasEnchant(IEntity entity, string id) => entity.AppliedEnchantments?.Any(e => e.Card.Id == id) == true;

    // 牌库从顶到底。
    private static string[] DeckIds(Controller player) => Enumerable.Range(1, player.DeckZone.Count).Select(i => player.DeckZone[player.DeckZone.Count - i].Card.Id).ToArray();

    // 双方 10 张 CS2_168 的牌表；开局发完一号玩家手里 4 张、牌库 6 张。
    private static Game NewGame() => LeagueCardsProof.NewGame(true, Copies("CS2_168", 10), Copies("CS2_168", 10));

    private static void SetHand(Controller player, params string[] ids) => LeagueCardsProof.SetHand(player.Game, player, ids);

    // 牌库只剩给的那几张（从顶到底）。牌库的下标 0 是牌库底，最上面的下标是 Count - 1（下一次抽牌抽它）；
    // 原来的牌挪到搁置区，再按给的顺序逐张插到最底下：先给的被后面的顶上去，留在最上面。
    private static void DeckOfOnly(Controller player, params string[] topToBottom)
    {
        foreach (var card in player.DeckZone.ToArray())
            player.SetasideZone.Add(player.DeckZone.Remove(card));
        for (int i = 0; i < topToBottom.Length; i++)
            player.DeckZone.Add(Entity.FromCard(player, Cards.FromId(topToBottom[i])), 0);
    }

    private static Minion Summon(Controller owner, string id) => LeagueCardsProof.Summon(owner, id);

    // 杀法和引擎一样：标 ToBeDestroyed，走完整的死亡结算。
    private static void Die(Minion minion)
    {
        minion.ToBeDestroyed = true;
        minion.Game.DeathProcessingAndAuraUpdate();
    }

    // 一号玩家从手里打出 id（法力顶满 10 点）。option 是抉择的第几个选项，0 表示不是抉择牌
    // （引擎给这种出牌任务记的抉择位是 -1）。
    private static void Play(Game game, string id, int target = -1, int option = 0)
    {
        var player = game.Player1;
        player.BaseMana = 10; player.UsedMana = 0; player.TemporaryMana = 0;
        PlayWithMana(game, id, target, option);
    }

    // 同上，但不碰法力。
    private static void PlayWithMana(Game game, string id, int target = -1, int option = 0)
    {
        var player = game.Player1;
        var source = player.HandZone.First(c => c.Card.Id == id);
        int chooseOne = option > 0 ? option : -1;
        var task = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == source.Id && t.ChooseOne == chooseOne && (target < 0 ? t.Target == null : t.Target?.Id == target));
        Check(task != null, $"legal play missing: {id}" + (option > 0 ? $" option {option}" : ""));
        Check(game.Process(task), $"legal play rejected: {id}" + (option > 0 ? $" option {option}" : ""));
    }

    // 一号玩家结束回合，二号玩家也结束，回到一号玩家的回合。
    private static void NextOwnTurn(Game game)
    {
        Check(game.Process(EndTurnTask.Any(game.Player1)), "player 1 ends the turn");
        Check(game.Process(EndTurnTask.Any(game.Player2)), "player 2 ends the turn");
    }

    // 挂着待回答的决定：取一号玩家的那一个。
    private static PendingDecision Pending(Game game)
    {
        var pending = game.GetPendingDecisions().SingleOrDefault(d => d.ControllerId == game.Player1.Id);
        Check(pending != null, "a decision is pending for player 1");
        return pending;
    }

    // 像玩家那样回答：选中给的那个实体。
    private static void Answer(Game game, PendingDecision pending, int entityId)
    {
        Check(pending.Options.Any(o => o.EntityId == entityId), $"entity {entityId} is among the offered options");
        Check(game.TryAnswer(new DecisionAnswer(pending.Id, game.Player1.Id, new[] { entityId }), out var error),
            $"answering through TryAnswer is accepted: {error}");
    }

    // 回答普通的（不是挂着的效果的）选择。
    private static void Pick(Controller player, IPlayable chosen)
    {
        Check(player.Choice != null && player.Choice.Choices.Contains(chosen.Id), "the chosen card is offered");
        Check(player.Game.Process(ChooseTask.Pick(player, chosen.Id)), "picking through ChooseTask is accepted");
    }

    // 攀上新高（VAC_949）：上限 +3，长 1 个空水晶；之后每回合再长，直到 13。
    private static void NewHeights()
    {
        var game = NewGame();
        var player = game.Player1;
        SetHand(player, "VAC_949");
        player.BaseMana = 5; player.UsedMana = 0; player.TemporaryMana = 0;
        Check(player[GameTag.MAXRESOURCES] == 10 && player.RemainingMana == 5, "the player starts with 5 Mana of a maximum of 10");
        PlayWithMana(game, "VAC_949");
        Check(player[GameTag.MAXRESOURCES] == 13, "New Heights raises the maximum Mana by 3, from 10 to 13");
        Check(player.BaseMana == 6, "New Heights gains one Mana Crystal: 5 crystals become 6");
        Check(player.UsedMana == 4 && player.RemainingMana == 2,
            $"the new crystal is empty: 3 for the spell and 1 for the new crystal leave 2 of 6: {player.RemainingMana} left, {player.UsedMana} used");
        Check(game.Player2[GameTag.MAXRESOURCES] == 10 && game.Player2.BaseMana == 0, "the opponent's Mana is untouched");

        NextOwnTurn(game);
        Check(player.BaseMana == 7 && player.RemainingMana == 7, $"the next turn grows one more crystal, up to the raised maximum: {player.BaseMana} crystals");
        player.BaseMana = 12; player.UsedMana = 0;
        NextOwnTurn(game);
        Check(player.BaseMana == 13 && player.RemainingMana == 13, $"the crystals grow to the new maximum of 13: {player.BaseMana}");
        NextOwnTurn(game);
        Check(player.BaseMana == 13, $"13 is the cap: no crystal beyond it: {player.BaseMana}");
        game.Player2.BaseMana = 10;
        NextOwnTurn(game);
        Check(game.Player2.BaseMana == 10, "the opponent is still capped at 10");
    }

    // 过度生长（BT_130）：长两个空水晶；到顶时什么都不长，也不给别的牌。
    private static void Overgrowth()
    {
        var game = NewGame();
        var player = game.Player1;
        SetHand(player, "BT_130");
        player.BaseMana = 6; player.UsedMana = 0; player.TemporaryMana = 0;
        PlayWithMana(game, "BT_130");
        Check(player.BaseMana == 8, $"Overgrowth gains two Mana Crystals: 6 become {player.BaseMana}");
        Check(player.UsedMana == 6 && player.RemainingMana == 2, $"both are empty: 6 Mana minus the spell's 4 leaves {player.RemainingMana}");

        game = NewGame();
        player = game.Player1;
        SetHand(player, "BT_130");
        Play(game, "BT_130");
        Check(player.BaseMana == 10 && player.RemainingMana == 6, "at 10 crystals Overgrowth grows none: 10 left, 6 after paying 4");
        Check(player.HandZone.IsEmpty, $"no other card is added at the cap: hand [{string.Join(',', HandIds(player))}]");
    }

    // 雷霆绽放（SCH_427）：复原两个水晶；过载的两个下回合锁住，锁住的水晶复原不了。
    private static void LightningBloom()
    {
        var game = NewGame();
        var player = game.Player1;
        SetHand(player, "SCH_427");
        player.BaseMana = 10; player.UsedMana = 6; player.TemporaryMana = 0;
        PlayWithMana(game, "SCH_427");
        Check(player.RemainingMana == 6, $"Lightning Bloom refreshes 2 Mana Crystals: 4 left become {player.RemainingMana}");
        Check(player.OverloadOwed == 2 && player.OverloadLocked == 0, "Overload: (2) is owed for next turn");
        NextOwnTurn(game);
        Check(player.OverloadLocked == 2 && player.OverloadOwed == 0, "next turn two crystals are locked");
        Check(player.RemainingMana == 8, $"two of the ten crystals are locked: {player.RemainingMana} Mana");

        game = NewGame();
        player = game.Player1;
        SetHand(player, "SCH_427");
        player.BaseMana = 10; player.UsedMana = 8; player.OverloadLocked = 2; player.TemporaryMana = 0;
        Check(player.RemainingMana == 0, "eight spent and two locked leave no Mana");
        PlayWithMana(game, "SCH_427");
        Check(player.OverloadLocked == 2 && player.RemainingMana == 2,
            $"the two locked crystals stay locked; two of the eight spent ones are refreshed: {player.RemainingMana} Mana");

        // 同一回合过载得比下一回合的水晶还多：下一回合一点法力都没有（引擎把这个数算成负的，0 费的牌照常能打），
        // 多出来的过载不留到再下一回合。模拟器的不变量（sim/league/Runner.cs）按这一条放行。
        game = NewGame();
        player = game.Player1;
        SetHand(player, "SCH_427", "SCH_427", "SCH_427", "CS2_231", "CS2_168");
        player.BaseMana = 3; player.UsedMana = 0; player.TemporaryMana = 0;
        PlayWithMana(game, "SCH_427");
        PlayWithMana(game, "SCH_427");
        PlayWithMana(game, "SCH_427");
        Check(player.OverloadOwed == 6, $"three Lightning Blooms in one turn owe 6 Overload: {player.OverloadOwed}");
        NextOwnTurn(game);
        Check(player.BaseMana == 4 && player.OverloadLocked == 6 && player.RemainingMana == -2,
            $"next turn every one of the 4 crystals is locked; the engine counts the 2 extra as negative: {player.RemainingMana} left");
        Check(!player.Options().Any(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Card.Id == "CS2_168"),
            "a 1-cost card is not playable with every crystal locked");
        PlayWithMana(game, "CS2_231");
        Check(player.BoardZone.Any(m => m.Card.Id == "CS2_231"), "a 0-cost card is still playable");
        NextOwnTurn(game);
        Check(player.BaseMana == 5 && player.OverloadLocked == 0 && player.RemainingMana == 5,
            $"the turn after is free again: the extra Overload is not carried over ({player.RemainingMana} left)");
    }

    // 月光射线（TID_001）：对一个敌人 1 点伤害两次。
    private static void Moonbeam()
    {
        var game = NewGame();
        var player = game.Player1;
        SetHand(player, "TID_001");
        var senjin = Summon(game.Player2, "CS2_179");                 // CS2_179 Sen'jin Shieldmasta，3/5
        var targets = player.Options().Where(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Card.Id == "TID_001").Select(t => t.Target?.Id).ToList();
        Check(targets.Count == 2 && targets.Contains(game.Player2.Hero.Id) && targets.Contains(senjin.Id),
            "Moonbeam needs an enemy target: the enemy hero and the enemy minion are its only targets");
        Play(game, "TID_001", senjin.Id);
        Check(senjin.Health == 3 && senjin.Damage == 2, $"Moonbeam deals 1 damage twice: the 3/5 is at {senjin.Health} health");

        game = NewGame();
        player = game.Player1;
        SetHand(player, "TID_001");
        Summon(player, "CS2_142");                                    // CS2_142 Kobold Geomancer，法术伤害 +1
        senjin = Summon(game.Player2, "CS2_179");
        Play(game, "TID_001", senjin.Id);
        Check(senjin.Health == 1, $"each hit takes Spell Damage: 1 + 1 twice is 4 damage, the 3/5 is at {senjin.Health} health");

        game = NewGame();
        player = game.Player1;
        SetHand(player, "TID_001");
        var guardian = Summon(game.Player2, "EX1_023");                // EX1_023 Silvermoon Guardian，3/3 圣盾
        Play(game, "TID_001", guardian.Id);
        Check(!guardian.HasDivineShield && guardian.Health == 2 && guardian.Zone.Type == Zone.PLAY,
            $"the first hit removes the Divine Shield and the second deals 1: shield {guardian.HasDivineShield}, health {guardian.Health}");

        game = NewGame();
        player = game.Player1;
        SetHand(player, "TID_001");
        var squire = Summon(game.Player2, "EX1_008");                  // EX1_008 Argent Squire，1/1 圣盾
        Play(game, "TID_001", squire.Id);
        Check(squire.Zone.Type == Zone.GRAVEYARD && squire.Damage == 1,
            "the shield takes the first hit and the second kills the 1/1");

        game = NewGame();
        player = game.Player1;
        SetHand(player, "TID_001");
        var wisp = Summon(game.Player2, "CS2_231");                   // CS2_231 Wisp，1/1
        Play(game, "TID_001", wisp.Id);
        Check(wisp.Zone.Type == Zone.GRAVEYARD && wisp.Damage == 1,
            $"a 1-health minion dies to the first hit and is not hit again: damage {wisp.Damage}");
    }

    // 占领冷齿矿洞（AV_295）：抉择抽最低或最高费用的牌。
    private static void CaptureColdtoothMine()
    {
        foreach (int option in new[] { 1, 2 })
        {
            var game = NewGame();
            var player = game.Player1;
            SetHand(player);
            DeckOfOnly(player, "CS2_029", "CS2_168", "CS2_186");      // 从顶到底：火球术 4、鱼人袭击者 1、战争傀儡 7
            SetHand(player, "AV_295");
            player.BaseMana = 10; player.UsedMana = 0; player.TemporaryMana = 0;
            var options = player.Options().Where(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Card.Id == "AV_295").Select(t => t.ChooseOne).ToList();
            Check(options.SequenceEqual(new[] { 1, 2 }), "Capture Coldtooth Mine is played as one of its two choices");
            Play(game, "AV_295", option: option);
            string expected = option == 1 ? "CS2_168" : "CS2_186";
            string left = option == 1 ? "CS2_029,CS2_186" : "CS2_029,CS2_168";
            Check(HandIds(player).SequenceEqual(new[] { expected }),
                $"{(option == 1 ? "the first choice draws the lowest Cost card, the 1-cost CS2_168" : "the second choice draws the highest Cost card, the 7-cost CS2_186")}: hand [{string.Join(',', HandIds(player))}]");
            Check(DeckIds(player).SequenceEqual(left.Split(',')), $"the rest of the deck stays in order: [{string.Join(',', DeckIds(player))}]");
        }

        // 并列：最低的两张都是 2 费，随机抽其中一张。
        var tied = NewGame();
        var mine = tied.Player1;
        SetHand(mine);
        DeckOfOnly(mine, "CS2_120", "CS2_172", "CS2_179");            // 2、2、4
        SetHand(mine, "AV_295");
        Play(tied, "AV_295", option: 1);
        Check(HandIds(mine).Length == 1 && HandIds(mine)[0] != "CS2_179" && mine.HandZone[0].Cost == 2,
            $"with two cards tied for the lowest Cost one of them is drawn: [{string.Join(',', HandIds(mine))}]");
    }

    // 鼓舞（WON_014）：抉择长一个空水晶，或者抽一张牌。
    private static void Invigorate()
    {
        var game = NewGame();
        var player = game.Player1;
        SetHand(player, "WON_014");
        player.BaseMana = 5; player.UsedMana = 0; player.TemporaryMana = 0;
        PlayWithMana(game, "WON_014", option: 1);
        Check(player.BaseMana == 6 && player.RemainingMana == 3,
            $"the first choice gains an empty Mana Crystal: 5 crystals become {player.BaseMana}, {player.RemainingMana} Mana left after paying 2");
        Check(player.HandZone.IsEmpty, "the first choice draws nothing");

        game = NewGame();
        player = game.Player1;
        SetHand(player, "WON_014");
        int deck = player.DeckZone.Count;
        Play(game, "WON_014", option: 2);
        Check(player.HandZone.Count == 1 && player.DeckZone.Count == deck - 1 && player.BaseMana == 10,
            $"the second choice draws a card: hand {player.HandZone.Count}, deck {player.DeckZone.Count} was {deck}; no crystal is gained");
    }

    // 玛法里奥的礼物（GIFT_10）：发现一张临时的野性之怒、野性成长或横扫。
    private static void MalfurionsGift()
    {
        var game = NewGame();
        var player = game.Player1;
        SetHand(player, "GIFT_10");
        Play(game, "GIFT_10");
        var pending = Pending(game);
        Check(pending.Kind == DecisionKind.SuspendedEffect, "Malfurion's Gift waits for the player's pick");
        var offered = pending.Options.Select(o => game.IdEntityDic[o.EntityId].Card.Id).OrderBy(id => id).ToArray();
        Check(offered.SequenceEqual(new[] { "CS2_012", "CS2_013", "OG_047" }),
            $"the three offers are Swipe, Wild Growth and Feral Rage: [{string.Join(',', offered)}]");
        int chosen = pending.Options.First(o => game.IdEntityDic[o.EntityId].Card.Id == "CS2_013").EntityId;
        // 卡面说「发现」：选完发「在你发现一张牌后」，带着选中的那张。
        var listener = new MechanicProof.DiscoverListener(player);
        Answer(game, pending, chosen);
        listener.Remove();
        Check(listener.Raised == 1 && listener.LastSenderId == chosen,
            $"the pick raises the after-Discover event once with the picked card: {listener.Raised}, sender {listener.LastSenderId}");
        Check(HandIds(player).SequenceEqual(new[] { "CS2_013" }), $"the picked card goes into the hand: [{string.Join(',', HandIds(player))}]");
        Check(player.HandZone.Single().Cost == LeagueFacts.Resolve(game, Cards.FromId("CS2_013")).Cost,
            $"the copy is the league's Wild Growth: it costs {player.HandZone.Single().Cost}");
        Check(TemporaryRules.IsTemporary(player.HandZone.Single()), "the discovered card is Temporary");
        Check(game.HistoryFacts.Query.Discoveries().Any(f => f.ControllerId == player.Id), "picking one counts as a Discover");
        Check(!game.Resolution.HasSuspendedEffect && game.SpellCompletion == null, "nothing is left pending");
        Check(game.Process(EndTurnTask.Any(player)), "end turn is accepted");
        Check(player.HandZone.IsEmpty && GraveyardIds(player).Contains("CS2_013"),
            $"the Temporary card is discarded at the end of the turn: hand [{string.Join(',', HandIds(player))}]");
    }

    // 日蚀（DMF_058）：本回合施放的下一个法术施放两次。
    private static void SolarEclipse()
    {
        var game = NewGame();
        var player = game.Player1;
        int opponentHealth = game.Player2.Hero.Health;
        SetHand(player, "DMF_058", "CS2_168", "CS2_029", "CS2_029");
        Play(game, "DMF_058");
        Play(game, "CS2_168");                                         // 随从不消耗充能
        Play(game, "CS2_029", game.Player2.Hero.Id);
        Check(game.Player2.Hero.Damage == 12, $"the next spell casts twice: one Fireball deals 12, the opponent is at {game.Player2.Hero.Health} of {opponentHealth}");
        Play(game, "CS2_029", game.Player2.Hero.Id);
        Check(game.Player2.Hero.Damage == 18, "the spell after that casts once: 6 more, 18 in all");
        Check(!HasEnchant(player, "DMF_058e"), "the charge is spent");

        game = NewGame();
        player = game.Player1;
        SetHand(player, "DMF_058", "CS2_029");
        Play(game, "DMF_058");
        NextOwnTurn(game);
        Check(!HasEnchant(player, "DMF_058e"), "the charge does not outlive the turn");
        SetHand(player, "CS2_029");
        Play(game, "CS2_029", game.Player2.Hero.Id);
        Check(game.Player2.Hero.Damage == 6, "the first spell of the next turn casts once");
    }

    // 始祖龟旅行者（VAC_518）：亡语抽一张其他嘲讽随从牌，减 2 费。
    private static void TortollanTraveler()
    {
        Check(Cards.FromId("VAC_518").Taunt, "Tortollan Traveler has Taunt");
        var game = NewGame();
        var player = game.Player1;
        SetHand(player);
        DeckOfOnly(player, "CS2_168", "VAC_518", "CS2_121");          // 从顶到底：不带嘲讽的、另一张它自己、霜狼步兵（2 费嘲讽）
        var traveler = Summon(player, "VAC_518");
        Check(player.HandZone.IsEmpty, "nothing is drawn while Tortollan Traveler lives");
        Die(traveler);
        Check(HandIds(player).SequenceEqual(new[] { "CS2_121" }),
            $"the Deathrattle draws another Taunt minion, not itself and not the plain one: hand [{string.Join(',', HandIds(player))}]");
        Check(player.HandZone.Single().Cost == 0, $"its Cost is reduced by 2: 2 becomes {player.HandZone.Single().Cost}");
        Check(DeckIds(player).SequenceEqual(new[] { "CS2_168", "VAC_518" }), "the other two stay in the deck");

        game = NewGame();
        player = game.Player1;
        SetHand(player);
        DeckOfOnly(player, "CS2_168", "VAC_518");
        SetHand(player, Enumerable.Repeat("CS2_168", 10).ToArray());
        int graveyard = Others(player);
        traveler = Summon(player, "VAC_518");
        Die(traveler);
        Check(player.HandZone.Count == 10 && player.DeckZone.Count == 2 && Others(player) == graveyard,
            $"no other Taunt minion in the deck: nothing is drawn (deck {player.DeckZone.Count}, graveyard {Others(player)} was {graveyard})");

        game = NewGame();
        player = game.Player1;
        SetHand(player);
        DeckOfOnly(player, "CS2_168", "VAC_518", "CS2_121");
        SetHand(player, Enumerable.Repeat("CS2_168", 10).ToArray());
        graveyard = Others(player);
        traveler = Summon(player, "VAC_518");
        Die(traveler);
        Check(player.HandZone.Count == 10 && player.DeckZone.Count == 2 && Others(player) == graveyard + 1
            && player.GraveyardZone.Any(c => c.Card.Id == "CS2_121"),
            "with a full hand the drawn minion is burnt: deck 2 left, one more card in the graveyard");
    }

    // 墓地里除始祖龟旅行者以外的牌有几张（它自己死了也进墓地，不算在抽出来的牌里）。
    private static int Others(Controller player) => player.GraveyardZone.Count(c => c.Card.Id != "VAC_518");

    // 生命缚誓者的礼物（TTN_955）：抉择随机获取两张自然法术，或者手牌里的法术减 1 费。
    private static void LifebindersGift()
    {
        var game = NewGame();
        var player = game.Player1;
        SetHand(player, "TTN_955");
        Play(game, "TTN_955", option: 1);
        Check(player.HandZone.Count == 2 && player.HandZone.All(c => c.Card.Type == CardType.SPELL && c.Card[GameTag.SPELL_SCHOOL] == 4),
            $"the first choice gets 2 Nature spells: [{string.Join(',', HandIds(player))}]");
        // 打出抉择牌时引擎把母牌当来源，池按母牌取（和选项牌结算时一样）。
        var pool = OfflineCardPools.Candidates(game, player.HeroClass, OfflinePoolDeclarations.NatureSpell(), Cards.FromId("TTN_955").AssetId);
        Check(pool.Count > 3 && pool.Select(c => c.Class).Distinct().Count() > 1, $"the Nature pool spans more than one class: {pool.Count} spells");
        Check(player.HandZone.All(c => pool.Any(p => p.Id == c.Card.Id) && c.Card.Collectible && c.Card.Implemented),
            "the spells come from the match's Nature pool: collectible cards with a behaviour");

        game = NewGame();
        player = game.Player1;
        SetHand(player, "TTN_955", "CS2_029", "CS2_120", "CS2_013", "CS2_012");
        var before = player.HandZone.Where(c => c.Card.Id != "TTN_955").ToDictionary(c => c.Id, c => c.Cost);
        Play(game, "TTN_955", option: 2);
        Check(player.HandZone.Count == 4, $"the second choice adds no card: hand {player.HandZone.Count}");
        foreach (var pair in before)
        {
            var card = game.IdEntityDic[pair.Key];
            int expected = card.Card.Type == CardType.SPELL ? pair.Value - 1 : pair.Value;
            Check(card.Zone == player.HandZone && card.Cost == expected,
                $"{card.Card.Id} {(card.Card.Type == CardType.SPELL ? "is a spell and costs 1 less" : "is not a spell and keeps its Cost")}: {pair.Value} -> {card.Cost}");
        }
    }

    // 米斯塔·维斯塔（VAC_519）：战吼后 3 回合，再次使用这期间施放过的法术。
    private static void MistahVistah()
    {
        var game = NewGame();
        var player = game.Player1;
        SetHand(player, "VAC_519", "CS2_029");
        Play(game, "VAC_519");
        Check(HasEnchant(player, "VAC_519t3"), "the Battlecry arms a timer on the player");
        var vistah = player.BoardZone.Single(m => m.Card.Id == "VAC_519");
        Die(vistah);
        Check(HasEnchant(player, "VAC_519t3"), "the timer outlives the minion");
        Play(game, "CS2_029", game.Player2.Hero.Id);
        Check(game.Player2.Hero.Damage == 6, "the Fireball itself deals 6");
        NextOwnTurn(game);
        NextOwnTurn(game);
        Check(game.Player2.Hero.Damage == 6 && player.Hero.Damage == 0, "nothing is replayed before the third turn");
        Check(HasEnchant(player, "VAC_519t3"), "the timer is still armed after two turns");
        NextOwnTurn(game);
        Check(!HasEnchant(player, "VAC_519t3"), "the timer is gone after it fires");
        Check(player.Hero.Damage + game.Player2.Hero.Damage == 12,
            $"at the start of the third turn the Fireball is cast again at a random legal target: {player.Hero.Damage} + {game.Player2.Hero.Damage} damage in all");

        // 这期间打的两个法术都会再放一次；第三个回合开始之前放的不算。
        game = NewGame();
        player = game.Player1;
        int health = player.Hero.Health + game.Player2.Hero.Health;
        SetHand(player, "VAC_519", "CS2_029");
        Play(game, "VAC_519");
        Die(player.BoardZone.Single(m => m.Card.Id == "VAC_519"));
        Play(game, "CS2_029", game.Player2.Hero.Id);
        NextOwnTurn(game);
        SetHand(player, "TID_001");
        Play(game, "TID_001", game.Player2.Hero.Id);
        Check(game.Player2.Hero.Damage == 8, "a Fireball and a Moonbeam on the opponent hero: 6 + 2");
        NextOwnTurn(game);
        NextOwnTurn(game);
        Check(health - player.Hero.Health - game.Player2.Hero.Health == 16,
            $"both are replayed for 6 + 2 more: {health - player.Hero.Health - game.Player2.Hero.Health} damage in all");
    }

    // 在挂着的选择里选绑着牌库里 original 的那个选项。
    private static void PickBound(Game game, IPlayable original)
    {
        var pending = Pending(game);
        Answer(game, pending, pending.Options.First(o => game.IdEntityDic[game.IdEntityDic[o.EntityId][DiscoverRealRules.BoundEntity]] == original).EntityId);
    }

    // 瑞亚丝塔萨（WW_824）和纯净龙巢（WW_824t）。
    private static void Rheastrasza()
    {
        // 牌表里有重复：不召唤。
        var game = NewGame();
        var player = game.Player1;
        SetHand(player, "WW_824");
        Play(game, "WW_824");
        Check(player.BoardZone.All(m => m.Card.Id != "WW_824t"), "a deck with duplicates summons nothing");

        // 开局有重复、现在牌库里已经没有了：问的是开局那副，照样不召唤。
        game = LeagueCardsProof.NewGame(true, Copies("CS2_168", 2).Concat(new[] { "CS2_120", "CS2_121", "CS2_179", "CS2_186", "CS2_200", "CS2_162", "CS2_172", "CS2_231", "WW_824" }.Select(Cards.FromId)),
            Copies("CS2_168", 10));
        player = game.Player1;
        SetHand(player);
        foreach (var card in player.DeckZone.Where(c => c.Card.Id == "CS2_168").ToArray())
            player.SetasideZone.Add(player.DeckZone.Remove(card));
        Check(player.DeckZone.Count > 0 && DeckIds(player).Distinct().Count() == player.DeckZone.Count, "no duplicates are left in the deck");
        SetHand(player, "WW_824");
        Play(game, "WW_824");
        Check(player.BoardZone.All(m => m.Card.Id != "WW_824t"), "a deck that started with duplicates summons nothing, even now that they are drawn");

        // 开局没有重复：召唤纯净龙巢。
        var distinct = new[] { "WW_824", "CS2_168", "CS2_120", "CS2_121", "CS2_179", "CS2_186", "CS2_200", "CS2_162", "CS2_172", "CS2_231", "CS2_029", "OG_047" };
        game = LeagueCardsProof.NewGame(true, distinct.Select(Cards.FromId), Copies("CS2_168", 10));
        player = game.Player1;
        Check(player.DeckCards.Select(c => c.Id).Distinct().Count() == player.DeckCards.Count, "the deck started without duplicates");
        SetHand(player);
        SetHand(player, "WW_824");
        Play(game, "WW_824");
        var nest = player.BoardZone.SingleOrDefault(m => m.Card.Id == "WW_824t");
        Check(nest != null, "a deck that started without duplicates summons the Purified Dragon Nest");
        Check(nest != null && nest.AttackDamage == 0 && nest.Health == 1 && nest.Untouchable,
            $"the Nest is a 0/1 that cannot be touched: {(nest == null ? "no Nest" : $"{nest.AttackDamage}/{nest.Health}, untouchable {nest.Untouchable}")}");
        Check(nest != null && !player.BoardZone.Interactable.Contains(nest) && player.BoardZone.SlotCount == 2,
            "the Nest takes a board slot but effects do not see it");

        // 回合开始：发现一张龙牌，减 4 费。
        NextOwnTurn(game);
        Check(player.Choice != null && player.Choice.Choices.Count == 3, "at the start of the turn the Nest opens a Discover with three Dragons");
        var dragons = player.Choice.Choices.Select(id => game.IdEntityDic[id]).ToArray();
        Check(dragons.All(d => d.Card.IsRace(Race.DRAGON)), $"the offers are Dragons: [{string.Join(",", dragons.Select(d => d.Card.Id))}]");
        var dragon = dragons[0];
        Pick(player, dragon);
        Check(player.Choice == null && dragon.Zone == player.HandZone, "the picked Dragon goes into the hand");
        Check(dragon.Cost == Cards.FromId(dragon.Card.Id).Cost - 4, $"it costs (4) less: {Cards.FromId(dragon.Card.Id).Cost} -> {dragon.Cost}");
        Check(nest.Zone == player.BoardZone, "the Nest stays");

        // 开局没有重复、现在牌库已经空了：照样召唤。
        game = LeagueCardsProof.NewGame(true, distinct.Select(Cards.FromId), Copies("CS2_168", 10));
        player = game.Player1;
        SetHand(player);
        DeckOfOnly(player);
        SetHand(player, "WW_824");
        Play(game, "WW_824");
        Check(player.DeckZone.IsEmpty && player.BoardZone.Any(m => m.Card.Id == "WW_824t"),
            "a deck that started without duplicates still summons the Nest when it is empty now");
    }

    // 月光指引（DED_002）：发现牌库里一张牌的复制，本回合打出复制就抽本体。
    private static void MoonlitGuidance()
    {
        var game = NewGame();
        var player = game.Player1;
        SetHand(player);
        DeckOfOnly(player, "CS2_186", "CS2_168", "CS2_120");
        int deck = player.DeckZone.Count;
        var original = player.DeckZone.First(c => c.Card.Id == "CS2_186");
        SetHand(player, "DED_002");
        Play(game, "DED_002");
        var pending = Pending(game);
        Check(pending.Kind == DecisionKind.SuspendedEffect && pending.Options.Count == 3, "Moonlit Guidance waits for the player's pick");
        var offered = pending.Options.Select(o => game.IdEntityDic[game.IdEntityDic[o.EntityId][DiscoverRealRules.BoundEntity]]).ToArray();
        Check(offered.Select(p => p.Id).OrderBy(id => id).SequenceEqual(player.DeckZone.Select(p => p.Id).OrderBy(id => id).ToArray()),
            "the three offers are bound to the three cards of the deck");
        int chosen = pending.Options.First(o => game.IdEntityDic[game.IdEntityDic[o.EntityId][DiscoverRealRules.BoundEntity]].Id == original.Id).EntityId;
        // 卡面说「发现」：选完发「在你发现一张牌后」，带着选中的那张（标记由 DiscoverThenContinueTask 的准备步骤做；
        // 选项绑着牌库里的原实体，事件带的是原实体——DiscoverRealRules.Completed 的 BoundEntity 重定向）。
        var listener = new MechanicProof.DiscoverListener(player);
        Answer(game, pending, chosen);
        listener.Remove();
        Check(listener.Raised == 1 && listener.LastSenderId == original.Id,
            $"the pick raises the after-Discover event once, with the deck card the offer is bound to: {listener.Raised}, sender {listener.LastSenderId}, bound {original.Id}");
        Check(player.HandZone.Count == 1 && player.HandZone[0].Card.Id == "CS2_186" && player.HandZone[0].Id != original.Id,
            "the pick puts a copy of the War Golem into the hand");
        Check(original.Zone == player.DeckZone && player.DeckZone.Count == deck, "the original stays in the deck");
        var copy = player.HandZone[0];
        Check(HasEnchant(copy, "DED_002e"), "the copy carries the link to the original");
        Play(game, "CS2_186");
        Check(player.HandZone.Single().Id == original.Id && player.DeckZone.Count == deck - 1,
            "playing the copy the same turn draws the original from the deck");
        Check(!HasEnchant(player, "DED_002e") && !HasEnchant(copy, "DED_002e"), "the link is gone once it has drawn");

        // 本回合没打出：下回合再打，不抽。本体放在牌库底，下回合开始抽走的不是它。
        game = NewGame();
        player = game.Player1;
        SetHand(player);
        DeckOfOnly(player, "CS2_168", "CS2_120", "CS2_186");
        original = player.DeckZone.First(c => c.Card.Id == "CS2_186");
        SetHand(player, "DED_002");
        Play(game, "DED_002");
        PickBound(game, original);
        copy = player.HandZone.Single();
        NextOwnTurn(game);
        Check(!HasEnchant(copy, "DED_002e"), "the link does not outlive the turn");
        int hand = player.HandZone.Count;
        deck = player.DeckZone.Count;
        Play(game, "CS2_186");
        Check(player.HandZone.Count == hand - 1 && player.DeckZone.Count == deck && original.Zone == player.DeckZone,
            "a copy played on a later turn draws nothing");

        // 本体已经不在牌库里：打出复制不抽牌。
        game = NewGame();
        player = game.Player1;
        SetHand(player);
        DeckOfOnly(player, "CS2_186", "CS2_168", "CS2_120");
        original = player.DeckZone.First(c => c.Card.Id == "CS2_186");
        SetHand(player, "DED_002");
        Play(game, "DED_002");
        pending = Pending(game);
        Answer(game, pending, pending.Options.First(o => game.IdEntityDic[game.IdEntityDic[o.EntityId][DiscoverRealRules.BoundEntity]].Id == original.Id).EntityId);
        Generic.Draw(player, original);
        Check(original.Zone == player.HandZone && player.HandZone.Count == 2, "the original is drawn into the hand next to its copy");
        deck = player.DeckZone.Count;
        Play(game, "CS2_186");
        Check(player.HandZone.Single().Id == original.Id && player.DeckZone.Count == deck,
            "playing the copy while the original is already in hand draws nothing else");

        // 牌库空：没有选择，什么都不发生。
        game = NewGame();
        player = game.Player1;
        SetHand(player);
        DeckOfOnly(player);
        SetHand(player, "DED_002");
        int health = player.Hero.Health;
        Play(game, "DED_002");
        Check(player.Choice == null && !game.Resolution.HasSuspendedEffect && game.SpellCompletion == null, "an empty deck opens no choice");
        Check(player.HandZone.IsEmpty && player.Hero.Health == health && GraveyardIds(player).Contains("DED_002"),
            "the spell resolves into the graveyard without drawing or fatigue");
    }

    // 水栖形态（TSC_654）：探底；法力够就抽，不够放到牌库顶。
    private static void AquaticForm()
    {
        foreach (int used in new[] { 0, 6, 10 })
        {
            var game = NewGame();
            var player = game.Player1;
            SetHand(player);
            DeckOfOnly(player, "CS2_120", "CS2_186", "CS2_168", "CS2_029");   // 从顶到底：2、7、1、4；牌库底三张是 186、168、029
            SetHand(player, "TSC_654");
            var fireball = player.DeckZone[0];
            var bottom = new[] { "CS2_186", "CS2_168", "CS2_029" };
            Play(game, "TSC_654");
            var pending = Pending(game);
            var offered = pending.Options.Select(o => game.IdEntityDic[game.IdEntityDic[o.EntityId][DiscoverRealRules.BoundEntity]].Card.Id).ToArray();
            Check(offered.OrderBy(id => id).SequenceEqual(bottom.OrderBy(id => id)), $"the dredge offers the bottom three cards: [{string.Join(',', offered)}]");
            player.UsedMana = used;
            Answer(game, pending, pending.Options.First(o => game.IdEntityDic[game.IdEntityDic[o.EntityId][DiscoverRealRules.BoundEntity]] == fireball).EntityId);
            bool affordable = 10 - used >= fireball.Cost;
            if (affordable)
                Check(HandIds(player).SequenceEqual(new[] { "CS2_029" }) && player.HandZone.Single().Id == fireball.Id
                    && DeckIds(player).SequenceEqual(new[] { "CS2_120", "CS2_186", "CS2_168" }),
                    $"with {10 - used} Mana the 4-cost pick is drawn this turn");
            else
                Check(player.HandZone.IsEmpty && player.DeckZone.Count == 4 && player.DeckZone.TopCard.Id == fireball.Id
                    && DeckIds(player).SequenceEqual(new[] { "CS2_029", "CS2_120", "CS2_186", "CS2_168" }),
                    $"with {10 - used} Mana the 4-cost pick is put on top of the deck, not drawn: [{string.Join(',', DeckIds(player))}]");
        }

        var empty = NewGame();
        var emptyHand = empty.Player1;
        SetHand(emptyHand);
        DeckOfOnly(emptyHand);
        SetHand(emptyHand, "TSC_654");
        int health = emptyHand.Hero.Health;
        Play(empty, "TSC_654");
        Check(emptyHand.Choice == null && !empty.Resolution.HasSuspendedEffect && emptyHand.Hero.Health == health && emptyHand.HandZone.IsEmpty,
            "an empty deck opens no choice: no draw, no fatigue");
    }

    // 星夜露宿（VAC_907）：选择三次。
    private static void SleepUnderTheStars()
    {
        var game = NewGame();
        var player = game.Player1;
        SetHand(player, "VAC_907");
        Play(game, "VAC_907");
        Check(player.RemainingMana == 2, "Sleep Under the Stars costs 8: 2 Mana left");
        var pending = Pending(game);
        string[] offers = pending.Options.Select(o => game.IdEntityDic[o.EntityId].Card.Id).OrderBy(id => id).ToArray();
        Check(offers.SequenceEqual(new[] { "VAC_907t1", "VAC_907t2", "VAC_907t3" }), $"the three offers are draw two, five Armor and refresh three: [{string.Join(',', offers)}]");
        Answer(game, pending, pending.Options.First(o => game.IdEntityDic[o.EntityId].Card.Id == "VAC_907t3").EntityId);
        Check(player.RemainingMana == 5, $"refreshing 3 Mana Crystals: 2 become {player.RemainingMana}");
        Check(GraveyardIds(player).Contains("VAC_907t3"), "the picked option is cast and goes to the graveyard");
        pending = Pending(game);
        offers = pending.Options.Select(o => game.IdEntityDic[o.EntityId].Card.Id).OrderBy(id => id).ToArray();
        Check(offers.SequenceEqual(new[] { "VAC_907t1", "VAC_907t2", "VAC_907t3" }), "the second choice offers the same three");
        Answer(game, pending, pending.Options.First(o => game.IdEntityDic[o.EntityId].Card.Id == "VAC_907t2").EntityId);
        Check(player.Hero.Armor == 5, $"5 Armor: {player.Hero.Armor}");
        pending = Pending(game);
        Check(pending.Options.Count == 3, "the third choice offers three");
        Answer(game, pending, pending.Options.First(o => game.IdEntityDic[o.EntityId].Card.Id == "VAC_907t1").EntityId);
        Check(player.HandZone.Count == 2 && player.DeckZone.Count == 8, $"draw 2 cards: hand {player.HandZone.Count}, deck {player.DeckZone.Count}");
        Check(!game.Resolution.HasSuspendedEffect && game.SpellCompletion == null && game.GetPendingDecisions().Single().Kind == DecisionKind.Options,
            "after the third pick the spell is done and only the ordinary options are pending");
        Check(GraveyardIds(player).Contains("VAC_907"), "Sleep Under the Stars itself is in the graveyard");

        // 可以三次都选同一个。
        game = NewGame();
        player = game.Player1;
        SetHand(player, "VAC_907");
        Play(game, "VAC_907");
        for (int pick = 0; pick < 3; pick++)
        {
            var again = Pending(game);
            Answer(game, again, again.Options.First(o => game.IdEntityDic[o.EntityId].Card.Id == "VAC_907t2").EntityId);
        }
        Check(player.Hero.Armor == 15, $"picking Armor three times gives 15 Armor: {player.Hero.Armor}");

        // 被别的效果间接施放：不等回答，自己随机选完。
        game = NewGame();
        player = game.Player1;
        SetHand(player, "VAC_907");
        var spell = (Spell)player.HandZone.Single();
        player.BaseMana = 10; player.UsedMana = 0;
        player.HandZone.Remove(spell);
        Check(AutoPlayRules.Play(spell, player.Hero), "an indirect cast of Sleep Under the Stars resolves");
        Check(player.Choice == null && !game.Resolution.HasSuspendedEffect && GraveyardIds(player).Contains("VAC_907"),
            $"the indirect cast answers its own three choices: armor {player.Hero.Armor}, hand {player.HandZone.Count}, Mana {player.RemainingMana}");
    }

    // 冒烟局：这一批 15 张加 15 张引擎自带行为的简单随从（嘲讽、冲锋和两个战吼，各一张、互不重复）组成一副
    // 30 张各不相同的牌表（没有重复，瑞亚丝塔萨的条件成立），两边同一副，贪心对贪心、固定种子。
    // 每局要打完、有一边赢，每一步之后不变量成立，15 张每张至少被打出一次。
    private static readonly string[] Fillers =
    {
        "CS2_231", "CS2_168", "CS2_120", "CS2_172", "CS2_121", "CS2_179", "CS2_162", "CS2_187",
        "CS2_186", "CS2_200", "CS2_201", "CS2_213", "EX1_023", "EX1_011", "EX1_066"
    };

    private static void Smoke()
    {
        var deckList = new Deck {
            HeroDbfId = Cards.HeroCard(CardClass.DRUID).AssetId, Format = FormatType.FT_WILD,
            CardDbfIds = Batch.Concat(Fillers).Select(id => Cards.FromId(id)).GroupBy(card => card.AssetId).ToDictionary(group => group.Key, group => group.Count())
        };
        var deck = DeckList.FromCode(DeckSerializer.Serialize(deckList, includeComments: false), "druid-batch-13-smoke", "Druid batch 13 smoke");
        Check(deck.Cards.Count == 30 && deck.Cards.All(card => Batch.Contains(card.Id) || Fillers.Contains(card.Id)),
            $"the smoke deck holds the 15 cards of the batch and 15 fillers: {deck.Cards.Count}");
        Check(deck.Cards.Select(card => card.Identity).Distinct().Count() == 30, "the smoke deck has no duplicates");
        Check(deck.Cards.All(card => card.Implemented), "every card of the smoke deck has a behaviour");

        var played = new Dictionary<string, int>();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        const int Seeds = 40;
        int[] outcome = new int[3];   // 下标是赢家（1、2），平局记在 0
        int finished = 0;
        for (int seed = 1; seed <= Seeds; seed++)
        {
            var spec = new GameSpec(deck, deck, Seed: seed, FirstPlayer: seed % 2 == 1 ? 1 : 2);
            var result = Runner.Play(spec, Policies.Create("greedy", seed * 2), Policies.Create("greedy", seed * 2 + 1),
                (game, task, step) => {
                    if (task.PlayerTaskType == PlayerTaskType.PLAY_CARD) played[task.Source.Card.Id] = played.GetValueOrDefault(task.Source.Card.Id) + 1;
                },
                check: true);
            string detail = result.Finished ? "" : Diagnose(spec);
            Check(result.Finished, $"greedy vs greedy, seed {seed} did not finish: {result.Error}{detail}");
            Check(result.Tied || result.Winner == 1 || result.Winner == 2,
                $"greedy vs greedy, seed {seed} finished without a result: {result.Error}");
            if (result.Winner == 1 || result.Winner == 2) finished++;
            outcome[result.Winner]++;
        }
        clock.Stop();
        Console.WriteLine($"  druid smoke, greedy vs greedy, {Seeds} games: player 1 won {outcome[1]}, player 2 won {outcome[2]}, tied {outcome[0]} in {clock.Elapsed.TotalSeconds:F1} s");
        Check(finished == Seeds, $"{finished} of {Seeds} smoke games have a winner");
        var never = Batch.Where(id => !played.ContainsKey(id)).ToArray();
        Check(never.Length == 0, $"never played in {Seeds} smoke games: {string.Join(", ", never)}");
        Console.WriteLine($"  every card of the batch was played; the least played one was played {Batch.Min(id => played.GetValueOrDefault(id))} times");
    }

    private static string Side(Game game, Controller player) => player == game.Player1 ? "p1" : "p2";

    private static string Describe(Game game, PlayerTask task)
    {
        string action = task.PlayerTaskType != PlayerTaskType.PLAY_CARD ? task.PlayerTaskType.ToString()
            : $"play {task.Source.Card.Id}" + (task.ChooseOne > 0 ? $" option {task.ChooseOne}" : "");
        return $"{Side(game, task.Controller)} turn {game.Turn} {action}";
    }

    private static string Mana(Controller player) =>
        $"{Side(player.Game, player)} crystals {player.BaseMana} of {player[GameTag.MAXRESOURCES]}, temporary {player.TemporaryMana},"
        + $" used {player.UsedMana}, overload owed {player.OverloadOwed} locked {player.OverloadLocked}, {player.RemainingMana} left";

    // 没打完的局用同一个种子再跑一遍不带检查的，记下不变量第一次被破坏的那一步：动作、出错前最后的动作、双方当时的法力。
    private static string Diagnose(GameSpec spec)
    {
        var trace = new Queue<string>();
        string found = null;
        try
        {
            Runner.Play(spec, Policies.Create("greedy", spec.Seed * 2), Policies.Create("greedy", spec.Seed * 2 + 1), (game, task, step) => {
                trace.Enqueue(Describe(game, task));
                while (trace.Count > 12) trace.Dequeue();
                var problems = Invariants.Check(game);
                if (problems.Count == 0) return;
                found = $"replay: {string.Join("; ", problems)} after step {step} [{Describe(game, task)}];"
                    + $" mana {Mana(game.Player1)}; {Mana(game.Player2)}; before it: {string.Join(" > ", trace)}";
                throw new OperationCanceledException();
            });
        }
        catch (OperationCanceledException) { }
        catch (Exception error) { found = found ?? $"replay: {error.GetType().Name}: {error.Message}"; }
        return found == null ? " (the replay did not repeat it)" : $" ({found})";
    }
}
