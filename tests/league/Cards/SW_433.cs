using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;

// 寻求指引任务线（SW_433，引擎文件 Sets/League/SW_433.cs）：1 费牧师任务线，三段按打出那一刻的实付费用
// 数「2、3、4 / 5、6 / 7、8」各一张，一段完成当场奖励（前两段从你的牌库发现一张牌——复制进手，牌库不动）
// 并把下一段送进手牌；最后一段奖励圣徒泽瑞拉（5 费 7/7 嘲讽），她战吼把净化的碎片（10 费，消灭敌方英雄）洗进牌库。
// 一张牌一组断言：卡表数值；打出进任务位（秘闻区）；进度按实付费用推进、每个费用只数一张、减费到正好那个
// 费用的算；换段；泽瑞拉的数值、嘲讽、洗入；净化的碎片消灭敌方英雄；末尾冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class SeekGuidanceProof
{
    private const string Id = "SW_433";
    private const string StageTwo = "SW_433t";
    private const string StageThree = "SW_433t2";
    private const string Xyrella = "SW_433t3";
    private const string Shard = "SW_433t3a";

    // 经典牌当假人（都查过卡表）：1 费石牙野猪不用，2 费血沼迅猛龙（MechanicProof.Raptor）、3 费岩浆暴怒者
    // CS2_118（5/1，两张）、4 费石槌保卫者（MechanicProof.Taunt，3/5 嘲讽）、5 费棘背湾保镖 CS2_187（5/4 嘲讽）、
    // 7 费战争魔像（MechanicProof.Golem）和 CS2_161 拉文霍德刺客（7/5）、8 费铁皮树人 CS2_232（8/8）。
    private const string TwoCost = MechanicProof.Raptor;
    private const string ThreeCost = "CS2_118";
    private const string FourCost = MechanicProof.Taunt;
    private const string FiveCost = "CS2_187";
    private const string SevenCost = MechanicProof.Golem;
    private const string SevenCostAlt = "CS2_161";
    private const string EightCost = "CS2_232";

    [GroupProof("card-SW_433")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, StageTwo, StageThree, Xyrella, Shard);
        Numbers();
        var game = TheLine();
        PurifiedShard(game);
        Smoke();
    }

    private static string Flat(string text) => System.Text.RegularExpressions.Regex.Replace(
        text.Replace("[x]", "").Replace("<b>", "").Replace("</b>", ""), @"\s+", " ");

    // 卡表数值（行由 facts/league/wild.json 给，行为配在 SeekGuidance 里）。
    private static void Numbers()
    {
        var quest = Cards.FromId(Id);
        Check(quest.Type == CardType.SPELL && quest.Cost == 1 && quest.Class == CardClass.PRIEST
            && quest.Rarity == Rarity.LEGENDARY && quest.IsQuest && quest[SabberStoneCore.Actions.QuestRules.QuestlineTag] == 1
            && quest[(GameTag)1192] == 1 && Flat(quest.Text).Contains("Questline: Play a 2, 3, and 4-Cost card"),
            $"Seek Guidance is a 1 mana Priest legendary questline spell: {quest.Type}, {quest.Cost} mana, {quest.Class}, " +
            $"IsQuest {quest.IsQuest}, QUESTLINE {quest[SabberStoneCore.Actions.QuestRules.QuestlineTag]}, 1192 {quest[(GameTag)1192]}, text {Flat(quest.Text)}");
        var stageTwo = Cards.FromId(StageTwo);
        Check(stageTwo.Type == CardType.SPELL && stageTwo.Cost == 1 && stageTwo.IsQuest
            && stageTwo[SabberStoneCore.Actions.QuestRules.QuestlineTag] == 1
            && Flat(stageTwo.Text).Contains("Questline: Play a 5 and 6-Cost card"),
            $"Discover the Void Shard is a 1 mana questline spell: {stageTwo.Cost} mana, IsQuest {stageTwo.IsQuest}, text {Flat(stageTwo.Text)}");
        var stageThree = Cards.FromId(StageThree);
        Check(stageThree.Type == CardType.SPELL && stageThree.Cost == 1 && stageThree.IsQuest
            && stageThree[SabberStoneCore.Actions.QuestRules.QuestlineTag] == 1
            && Flat(stageThree.Text).Contains("Questline: Play a 7 and 8-Cost card. Reward: Xyrella, the Sanctified"),
            $"Illuminate the Void is a 1 mana questline spell: {stageThree.Cost} mana, IsQuest {stageThree.IsQuest}, text {Flat(stageThree.Text)}");
        var xyrella = Cards.FromId(Xyrella);
        Check(xyrella.Type == CardType.MINION && xyrella.Cost == 5 && xyrella[GameTag.ATK] == 7 && xyrella[GameTag.HEALTH] == 7
            && xyrella[GameTag.TAUNT] == 1 && xyrella[GameTag.BATTLECRY] == 1 && xyrella[GameTag.CARDRACE] == 2
            && xyrella.Class == CardClass.PRIEST && Flat(xyrella.Text).Contains("Shuffle the Purified Shard into your deck"),
            $"Xyrella, the Sanctified is a 5 mana 7/7 Priest Draenei (CARDRACE 2) with Taunt and Battlecry: {xyrella.Cost} mana, " +
            $"{xyrella[GameTag.ATK]}/{xyrella[GameTag.HEALTH]}, race {xyrella[GameTag.CARDRACE]}, taunt {xyrella[GameTag.TAUNT]}, " +
            $"battlecry {xyrella[GameTag.BATTLECRY]}, text {Flat(xyrella.Text)}");
        var shard = Cards.FromId(Shard);
        Check(shard.Type == CardType.SPELL && shard.Cost == 10 && shard.Class == CardClass.PRIEST
            && Flat(shard.Text).Contains("Destroy the enemy hero"),
            $"Purified Shard is a 10 mana Priest spell: {shard.Cost} mana, {shard.Class}, text {Flat(shard.Text)}");
    }

    private static void Kill(Game game, ICharacter minion) => MechanicProof.Damage(game, minion, minion.Health);

    // 手里有两张同名的时候用 First（MechanicProof.InHand 的 Single 见到两张会抛）。
    private static IPlayable FirstInHand(Controller player, string id) => player.HandZone.First(c => c.Card.Id == id);

    // 整条任务线打完：三段各自推进、各自奖励、换段；圣徒泽瑞拉上场把净化的碎片洗进牌库。
    private static Game TheLine()
    {
        var game = MechanicProof.NewGame(MechanicProof.Deck(
            TwoCost, ThreeCost, ThreeCost, FourCost, FiveCost, SevenCost, SevenCostAlt, EightCost), MechanicProof.Deck());
        var player = game.Player1;

        // 第一段：打出后进任务位（秘闻区），总进度 3，还没有进度。
        MechanicProof.SetHand(player, Id, TwoCost, ThreeCost, ThreeCost, FourCost);
        var stage1 = MechanicProof.InHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, stage1);
        Check(stage1.Zone == player.SecretZone && stage1[GameTag.QUEST_PROGRESS_TOTAL] == 3 && stage1[GameTag.QUEST_PROGRESS] == 0,
            $"Seek Guidance installs into the quest slot at 0/3: zone {stage1.Zone.Type}, progress {stage1[GameTag.QUEST_PROGRESS]}/{stage1[GameTag.QUEST_PROGRESS_TOTAL]}");

        // 3 费的岩浆暴怒者数一格；第二张减费到 2，按打出那一刻的实付费用数成 2（印刷费用是 3）。
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, FirstInHand(player, ThreeCost));
        Check(stage1[GameTag.QUEST_PROGRESS] == 1, $"a 3-cost card counts one step: progress {stage1[GameTag.QUEST_PROGRESS]}");
        MechanicProof.Mana(player, 10);
        var discounted = FirstInHand(player, ThreeCost);
        CostRules.AddModifier((Playable)discounted, EffectOperator.SUB, 1);
        Check(discounted.Cost == 2, $"the second Magma Rager is discounted to 2 in hand: {discounted.Cost}");
        MechanicProof.Play(player, discounted);
        Check(stage1[GameTag.QUEST_PROGRESS] == 2,
            $"the card discounted to 2 counts as a 2-cost card at the cost actually paid: progress {stage1[GameTag.QUEST_PROGRESS]}");

        // 同一个费用只数一张：第二张 2 费（印刷 2 的血沼迅猛龙）不再推进。
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, TwoCost));
        Check(stage1[GameTag.QUEST_PROGRESS] == 2, $"a second 2-cost card does not count again: progress {stage1[GameTag.QUEST_PROGRESS]}");

        // 4 费的石槌保卫者凑满，一段完成：奖励当场开「从你的牌库中发现」，下一段发现虚空碎片进手。
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, FourCost));
        Check(stage1[GameTag.QUEST_PROGRESS] == 3 && stage1.Zone == player.GraveyardZone,
            $"the 4-cost card completes the stage and it moves to the graveyard: progress {stage1[GameTag.QUEST_PROGRESS]}, zone {stage1.Zone.Type}");
        Check(player.HandZone.Any(c => c.Card.Id == StageTwo) && MechanicProof.PendingOptions(game, player) == 3,
            $"the reward waits for a discover among three offers and Discover the Void Shard is in the hand: {string.Join(", ", MechanicProof.Hand(player))}");

        // 发现的池是牌库里现有的牌；选中的是一张复制进手牌，牌库不动。
        var deckIdentities = player.DeckZone.Select(c => c.Card.Id).Distinct().ToList();
        var pending = game.GetPendingDecisions().First(d => d.ControllerId == player.Id && d.Kind != DecisionKind.Options);
        var offers = pending.Options.Select(o => (IPlayable)game.IdEntityDic[o.EntityId]).ToList();
        Check(offers.Count == 3 && offers.All(o => deckIdentities.Contains(o.Card.Id) && o.Card.Id != Shard),
            "the reward discovers among the cards of the deck");
        Console.WriteLine("  stage 1 discover pool (deck identities): " + string.Join(", ", deckIdentities)
            + "; offers: " + string.Join(", ", offers.Select(o => o.Card.Id)));
        int deckBefore = player.DeckZone.Count;
        var picked = MechanicProof.Answer(game, player, p => p.Card.Id == TwoCost);
        Check(player.DeckZone.Count == deckBefore && player.DeckZone.Count(c => c.Card.Id == picked.Card.Id) >= 1
            && player.HandZone.Count(c => c.Card.Id == picked.Card.Id) == 1,
            $"the discovered card enters the hand as a copy and the deck is untouched: deck {player.DeckZone.Count} of {deckBefore}, " +
            $"hand {string.Join(", ", MechanicProof.Hand(player))}");

        // 第二段：5 费的棘背湾保镖数一格；战争魔像减费到 6，按实付 6 数成第二格，一段完成。
        MechanicProof.SetHand(player, StageTwo, FiveCost, SevenCost);
        var stage2 = MechanicProof.InHand(player, StageTwo);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, stage2);
        Check(stage2.Zone == player.SecretZone && stage2[GameTag.QUEST_PROGRESS_TOTAL] == 2 && stage2[GameTag.QUEST_PROGRESS] == 0,
            $"Discover the Void Shard installs at 0/2: zone {stage2.Zone.Type}, progress {stage2[GameTag.QUEST_PROGRESS]}/{stage2[GameTag.QUEST_PROGRESS_TOTAL]}");
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, FiveCost));
        Check(stage2[GameTag.QUEST_PROGRESS] == 1, $"a 5-cost card counts one step: progress {stage2[GameTag.QUEST_PROGRESS]}");
        MechanicProof.Mana(player, 10);
        var golem = MechanicProof.InHand(player, SevenCost);
        CostRules.AddModifier((Playable)golem, EffectOperator.SUB, 1);
        Check(golem.Cost == 6, $"the War Golem is discounted to 6 in hand: {golem.Cost}");
        MechanicProof.Play(player, golem);
        Check(stage2[GameTag.QUEST_PROGRESS] == 2 && stage2.Zone == player.GraveyardZone,
            $"the card discounted to 6 counts as a 6-cost card and completes the stage: progress {stage2[GameTag.QUEST_PROGRESS]}, zone {stage2.Zone.Type}");
        Check(player.HandZone.Any(c => c.Card.Id == StageThree) && MechanicProof.PendingOptions(game, player) == 3,
            "the second reward discovers and Illuminate the Void is in the hand");
        var picked2 = MechanicProof.Answer(game, player);
        Check(player.HandZone.Count(c => c.Card.Id == picked2.Card.Id) == 1 && player.DeckZone.Count(c => c.Card.Id == picked2.Card.Id) >= 1,
            $"the second reward's copy is in the hand and the deck keeps its card: hand {string.Join(", ", MechanicProof.Hand(player))}");

        // 第三段：7、8 费各一张；奖励圣徒泽瑞拉进手，没有第三次发现。腾两个格子给后面两段。
        Kill(game, player.BoardZone.First(m => m.Card.Id == ThreeCost));
        Kill(game, player.BoardZone.Last(m => m.Card.Id == ThreeCost));
        Check(player.BoardZone.Count(m => m.Card.Id == ThreeCost) == 0, "the two Magma Ragers died");
        MechanicProof.SetHand(player, StageThree, SevenCostAlt, EightCost);
        var stage3 = MechanicProof.InHand(player, StageThree);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, stage3);
        Check(stage3.Zone == player.SecretZone && stage3[GameTag.QUEST_PROGRESS_TOTAL] == 2 && stage3[GameTag.QUEST_PROGRESS] == 0,
            $"Illuminate the Void installs at 0/2: zone {stage3.Zone.Type}, progress {stage3[GameTag.QUEST_PROGRESS]}/{stage3[GameTag.QUEST_PROGRESS_TOTAL]}");
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, SevenCostAlt));
        Check(stage3[GameTag.QUEST_PROGRESS] == 1, $"a 7-cost card counts one step: progress {stage3[GameTag.QUEST_PROGRESS]}");
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, EightCost));
        Check(stage3[GameTag.QUEST_PROGRESS] == 2 && stage3.Zone == player.GraveyardZone,
            $"the 8-cost card completes the questline: progress {stage3[GameTag.QUEST_PROGRESS]}, zone {stage3.Zone.Type}");
        Check(player.HandZone.Any(c => c.Card.Id == Xyrella) && MechanicProof.PendingOptions(game, player) == 0,
            $"the final reward Xyrella, the Sanctified is in the hand and no discover waits: {string.Join(", ", MechanicProof.Hand(player))}");

        // 圣徒泽瑞拉：5 费 7/7 嘲讽，战吼把一张净化的碎片洗进牌库。
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Xyrella));
        var xyrellaMinion = player.BoardZone.Single(m => m.Card.Id == Xyrella);
        Check(xyrellaMinion.AttackDamage == 7 && xyrellaMinion.Health == 7 && xyrellaMinion.HasTaunt,
            $"Xyrella, the Sanctified enters play as a 7/7 with Taunt: {xyrellaMinion.AttackDamage}/{xyrellaMinion.Health}, taunt {xyrellaMinion.HasTaunt}");
        Check(player.DeckZone.Count(c => c.Card.Id == Shard) == 1,
            $"the Battlecry shuffled one Purified Shard into the deck: {player.DeckZone.Count(c => c.Card.Id == Shard)} in {player.DeckZone.Count} cards");
        return game;
    }

    // 净化的碎片：10 费消灭敌方英雄，对局就此结束。
    private static void PurifiedShard(Game game)
    {
        var player = game.Player1;
        var shard = player.DeckZone.First(c => c.Card.Id == Shard);
        Generic.Draw(player, shard);
        Check(shard.Zone == player.HandZone, "the Purified Shard is drawn to the hand");
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, shard);
        Check(game.State == State.COMPLETE && game.Player2.PlayState == PlayState.LOST,
            $"playing the Purified Shard destroys the enemy hero and ends the game: state {game.State}, player 2 {game.Player2.PlayState}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("seek-guidance", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Seek Guidance was played in the smoke games");
        Console.WriteLine("  Seek Guidance was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
