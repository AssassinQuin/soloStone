using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 愤怒的女祭司（TOY_400t5，引擎文件 Sets/League/TOY_400t5.cs）：7 费 6/7 恶魔，
// 「At the end of your turn, deal 6 damage randomly split among all enemies.」。
// 一张牌一组断言：卡表数值、自己回合结束 6 发随机打向敌人（1/1 的小猪接住恰好 1 发、
// 其余 5 发给敌方英雄）、对面回合结束不再打、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class TOY_400t5Proof
{
    private const string Id = "TOY_400t5";
    private const string Boar = MechanicProof.Boar;

    [GroupProof("card-TOY_400t5")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        SplitSixAtMyTurnEnd();
        OpponentsTurnEndDoesNothing();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 7 && card.Class == CardClass.DEMONHUNTER
            && card.Rarity == Rarity.RARE && !card.Collectible && card[GameTag.CARDRACE] == (int)Race.DEMON
            && card[GameTag.ATK] == 6 && card[GameTag.HEALTH] == 7,
            $"Priestess of Fury is a 7 mana 6/7 Demon: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
    }

    // 回合结束 6 发 1 点随机分：1/1 的小猪最多接一发就死，其余 5 发都落在敌方英雄上（总数钉死 6）。
    private static void SplitSixAtMyTurnEnd()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        var boar = LeagueCardsProof.Summon(foe, Boar);
        var priestess = LeagueCardsProof.Summon(player, Id);
        Check(priestess.AttackDamage == 6 && priestess.Health == 7, "the 6/7 is on the board");
        MechanicProof.EndTurn(player);
        Check(boar.Zone.Type == Zone.GRAVEYARD, "the 1/1 Boar took exactly one missile and died");
        Check(foe.Hero.Health == 25, $"the other 5 missiles hit the enemy hero: {foe.Hero.Health} health");
    }

    // 对面的回合结束不触发（触发只认自己的回合结束）。
    private static void OpponentsTurnEndDoesNothing()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        LeagueCardsProof.Summon(player, Id);
        MechanicProof.EndTurn(player);
        Check(foe.Hero.Health == 24, "my turn end dealt all 6 to the empty enemy side");
        MechanicProof.EndTurn(foe);
        Check(foe.Hero.Health == 24, $"the enemy turn end dealt nothing: {foe.Hero.Health} health");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("priestess-of-fury-fe", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Priestess of Fury was played in the smoke games");
        Console.WriteLine("  Priestess of Fury was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
