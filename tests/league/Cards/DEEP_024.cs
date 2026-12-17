using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 亮石旋岩虫（DEEP_024，引擎文件 Sets/League/DEEP_024.cs）：4 费 4/4 的牧师元素随从，「吸血。快枪：
// 造成5点伤害。锻造：将快枪变为战吼。」和它的锻造形态 DEEP_024t（「已锻造 吸血。战吼：造成5点伤害。」）。
// 断言：两张的卡表数值（吸血标签、锻造目标；基牌没有战吼标签、锻造版有）；不是快枪的回合打出只是个
// 4/4、没有目标箭头也没有伤害；快枪的回合打出要目标，5 点伤害带吸血回 5；锻造花 2 费原地换成 DEEP_024t，
// 打出时战吼要目标、5 点伤害带吸血（和快枪无关的回合也发生）；冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class DEEP_024Proof
{
    private const string Id = "DEEP_024", Forged = "DEEP_024t";

    [GroupProof("card-DEEP_024")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Forged);
        Numbers();
        OffTheQuickdrawTurnJustStats();
        QuickdrawDealsFiveWithLifesteal();
        ForgedBattlecryDealsFiveWithLifesteal();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 4 && card[GameTag.ATK] == 4 && card[GameTag.HEALTH] == 4
            && card.Class == CardClass.PRIEST && card.LifeSteal && card[(GameTag)2785] == 1
            && card.ForgeTarget == Forged && card[(GameTag)2905] == 1 && card[GameTag.BATTLECRY] == 0,
            $"Glowstone Gyreworm is a 4 mana 4/4 Priest Elemental: lifesteal {card.LifeSteal}, forge target "
            + $"{card.ForgeTarget}, quickdraw {card[(GameTag)2905]}, plain battlecry tag {card[GameTag.BATTLECRY]}");
        Check(card.Races.Contains(Race.ELEMENTAL), "it is an Elemental");
        var forgedCard = Cards.FromId(Forged);
        Check(forgedCard.Cost == 4 && forgedCard[GameTag.ATK] == 4 && forgedCard[GameTag.HEALTH] == 4
            && forgedCard.Class == CardClass.PRIEST && forgedCard.LifeSteal
            && forgedCard[GameTag.BATTLECRY] == 1 && forgedCard[(GameTag)2905] == 0
            && forgedCard.ForgeTarget == null,
            $"the Forged one is a 4 mana 4/4 with Lifesteal and a plain Battlecry: battlecry "
            + $"{forgedCard[GameTag.BATTLECRY]}, quickdraw {forgedCard[(GameTag)2905]}");
    }

    private static void OffTheQuickdrawTurnJustStats()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var opponent = game.Player2;
        // SetHand 走 AddHandPhase，KeywordRules 记进手的回合——第一回合摆进手，过两个回合它就不再是
        // 「这一回合进的手牌」（QuickdrawProof 的同款口径）。
        MechanicProof.SetHand(player, Id);
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(opponent);            // 回到一号玩家的下一个回合
        MechanicProof.Mana(player, 4);
        var gyreworm = MechanicProof.InHand(player, Id);
        Check(!KeywordRules.EnteredHandThisTurn(gyreworm), "set up: the card is not from this turn's hand");
        var plays = MechanicProof.Finds(player, PlayerTaskType.PLAY_CARD, gyreworm);
        Check(plays.Length == 1 && plays[0].Target == null,
            $"off the quickdraw turn there is no target arrow: {plays.Length} plays, target {plays[0].Target?.Id ?? -1}");
        Check(game.Process(plays[0]), "the play without a target is accepted");
        var minion = player.BoardZone.Single();
        Check(minion.Card.Id == Id && minion.AttackDamage == 4 && minion.Health == 4 && minion.Damage == 0,
            $"it is just a 4/4: {minion.AttackDamage}/{minion.Health}, damage {minion.Damage}");
        Check(opponent.Hero.Health == 30 && player.Hero.Health == 30 && player.Hero.Armor == 0,
            $"no damage was dealt and none was healed: enemy {opponent.Hero.Health}, own {player.Hero.Health}");
    }

    private static void QuickdrawDealsFiveWithLifesteal()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var opponent = game.Player2;
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(opponent);
        // 快枪的前一半：这张牌是这一回合进的手牌（牌顶抽上来，QuickdrawProof 同款）。
        LeagueCardsProof.PutOnTop(player, Id);
        Generic.Draw(player);
        var gyreworm = MechanicProof.InHand(player, Id);
        Check(KeywordRules.EnteredHandThisTurn(gyreworm), "set up: the card entered the hand this turn");
        MechanicProof.Damage(game, player.Hero, 5);   // 自己的英雄先受 5 点，等吸血把命回回来
        MechanicProof.Mana(player, 4);
        Check(MechanicProof.Find(player, PlayerTaskType.PLAY_CARD, gyreworm) == null,
            "on the quickdraw turn a targetless play is not offered while a target exists");
        var targetPlay = MechanicProof.Find(player, PlayerTaskType.PLAY_CARD, gyreworm, opponent.Hero);
        Check(targetPlay != null, "the enemy hero is offered as the target");
        Check(game.Process(targetPlay), "the quickdraw play is accepted");
        var minion = player.BoardZone.Single();
        Check(minion.Card.Id == Id && minion.Health == 4 && minion.Damage == 0,
            $"the 4/4 itself is intact: {minion.AttackDamage}/{minion.Health}, damage {minion.Damage}");
        Check(opponent.Hero.Health == 25, $"the quickdraw dealt 5 to the enemy hero: {opponent.Hero.Health}");
        Check(player.Hero.Health == 30, $"lifesteal healed my hero back: {player.Hero.Health}");
    }

    private static void ForgedBattlecryDealsFiveWithLifesteal()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var opponent = game.Player2;
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(opponent);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 8);
        var card = MechanicProof.InHand(player, Id);
        var forge = MechanicProof.Find(player, PlayerTaskType.HAND_ACTION, card);
        Check(forge is HandActionTask, "the Forge card offers the hand action");
        Check(game.Process(forge), "forging is accepted");
        var forged = MechanicProof.InHand(player, Forged);
        Check(forged.Id == card.Id, $"the card became the Forged one in place: {forged.Card.Id}");
        Check(player.RemainingMana == 6, $"forging costs 2 mana: {player.RemainingMana} left");
        MechanicProof.Damage(game, player.Hero, 5);
        // 锻造版是普通战吼：哪回合打出都发生（和快枪无关），还是要目标。
        Check(MechanicProof.Find(player, PlayerTaskType.PLAY_CARD, forged) == null,
            "the forged battlecry needs a target while one exists");
        var targetPlay = MechanicProof.Find(player, PlayerTaskType.PLAY_CARD, forged, opponent.Hero);
        Check(targetPlay != null, "the enemy hero is offered as the battlecry target");
        Check(game.Process(targetPlay), "the forged play is accepted");
        Check(opponent.Hero.Health == 25, $"the battlecry dealt 5 to the enemy hero: {opponent.Hero.Health}");
        Check(player.Hero.Health == 30, $"the forged minion's lifesteal healed my hero: {player.Hero.Health}");
        var minion = player.BoardZone.Single();
        Check(minion.Card.Id == Forged && minion.Health == 4 && minion.Damage == 0,
            $"the forged minion is on the board: {minion.Card.Id} {minion.AttackDamage}/{minion.Health}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("glowstone-gyreworm", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Glowstone Gyreworm was played in the smoke games");
        Console.WriteLine("  Glowstone Gyreworm was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
