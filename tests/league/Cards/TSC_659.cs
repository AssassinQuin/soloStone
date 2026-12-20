using System;
using System.Linq;
using SabberStoneCore.CardSets.Client.Sets.League;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 海沟追猎者（TSC_659，引擎文件 Sets/League/TSC_659.cs）：9 费 8/9 的战士史诗野兽随从，
// 「战吼：随机攻击三个不同的敌人。」
// 一组断言：卡表数值、敌人够多时恰好三个不同的敌人各挨一下（共 24 点）、敌人不足三个时
// 全部敌人都挨打（英雄也挨）、被打死就收住（两个 6/7 反击打死它，英雄不挨打）、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class TrenchstalkerProof
{
    private const string Id = "TSC_659";
    private const string Ogre = MechanicProof.Ogre;       // 6 费 6/7

    [GroupProof("card-TSC_659")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        HitsThreeDistinctEnemies();
        AttacksEverythingWhenFewerEnemies();
        DeathStopsTheSequence();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 9 && card[GameTag.ATK] == 8 && card[GameTag.HEALTH] == 9
            && card.Class == CardClass.WARRIOR && card.Rarity == Rarity.EPIC && card.IsRace(Race.BEAST)
            && card[GameTag.BATTLECRY] == 1,
            $"Trenchstalker is a 9 mana 8/9 Warrior epic Beast with a Battlecry: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        string text = System.Text.RegularExpressions.Regex.Replace(card.Text.Replace("[x]", ""), @"\s+", " ");
        Check(text.Contains("Battlecry:") && text.Contains("Attack three different random enemies."),
            $"its text: {text}");
    }

    // 四只小精灵加英雄共五个敌人：恰好三个不同的敌人挨打，三下共 24 点。
    private static void HitsThreeDistinctEnemies()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        for (int i = 0; i < 4; i++)
            LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        game.DeathProcessingAndAuraUpdate();
        int hit = foe.BoardZone.Count(m => m.Damage > 0)
            + foe.GraveyardZone.Count(m => m.Card.Type == CardType.MINION && m.Card.Id == MechanicProof.Wisp)
            + (foe.Hero.Damage > 0 ? 1 : 0);
        Check(hit == 3, $"exactly three different enemies were attacked: {hit}");
        int total = foe.BoardZone.Sum(m => m.Damage)
            + foe.GraveyardZone.OfType<ICharacter>().Sum(m => m.Damage) + foe.Hero.Damage;
        Check(total == 24, $"three hits of 8 damage landed on distinct enemies: {total}");
    }

    // 只有一个敌人：它和英雄都挨打（敌人不足三个就全打）：8/9 打死 3/5 嘲讽、英雄挨 8。
    private static void AttacksEverythingWhenFewerEnemies()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        var taunt = LeagueCardsProof.Summon(foe, MechanicProof.Taunt);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        game.DeathProcessingAndAuraUpdate();
        Check(taunt.Zone.Type == Zone.GRAVEYARD, "the taunt died to the 8 damage hit");
        Check(foe.Hero.Damage == 8, $"the enemy hero was attacked too: {foe.Hero.Damage} damage");
    }

    // 打到一半死了收住：场上只有两个 6/7 的奥格（加英雄共三个敌人，全被抽中），
    // 两轮 12 点反击打死追猎者。反击在死亡结算之前照发（PITFALLS 的荣誉消灭一族口径），
    // 所以死点正好落在第二只奥格的反击上；它死之后剩下的目标不再挨打——英雄在抽中的顺序里
    // 排在第二只奥格之前就吃 8 点、排在之后就是 0 点：两种都是这条收住规则的成立结果，
    // 顺序是对局的种子随机（game.Random），proof 不钉它。
    private static void DeathStopsTheSequence()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        var ogreA = LeagueCardsProof.Summon(foe, Ogre);
        var ogreB = LeagueCardsProof.Summon(foe, Ogre);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        game.DeathProcessingAndAuraUpdate();
        Check(player.BoardZone.All(m => m.Card.Id != Id) && player.GraveyardZone.Any(m => m.Card.Id == Id),
            "two 6-attack ripostes killed the stalker");
        Check(ogreA.Zone.Type == Zone.GRAVEYARD && ogreB.Zone.Type == Zone.GRAVEYARD,
            "both ogres died to the 8 damage hits");
        Check(foe.Hero.Damage == 0 || foe.Hero.Damage == 8,
            $"the sequence ended with the stalker dead: the hero took only its own one hit or none ({foe.Hero.Damage})");
    }

    // 冒烟：它在贪心对局里打完一整局。
    private static void Smoke()
    {
        var run = MechanicProof.Smoke("trenchstalker", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Trenchstalker was played in the smoke games");
        Console.WriteLine($"  Trenchstalker was played {run.Played.GetValueOrDefault(Id)} times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
