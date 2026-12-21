using System;
using System.Linq;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.CardSets.Client.Sets.League;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 多彩龙卵（DRG_086，引擎文件 Sets/League/DRG_086.cs，登记在 LeagueCards.cs）：5 费 0/3 的中立史诗随从，
// 「战吼：秘密发现一条龙作为孵化对象。亡语：破壳而出！」断言：卡表数值、战吼挂起的发现答完之后蛋上记着选中的龙、
// 亡语变身成那条龙（满状态）、选中的牌不在手上（秘密）、冒烟。
internal static class DRG_086Proof
{
    private const string Id = "DRG_086";

    [GroupProof("card-DRG_086")]
    internal static void Run()
    {
        Check(Cards.FromId(Id).Implemented && Cards.FromId(Id).Power?.DeathrattleTask != null, "Chromatic Egg has a behaviour: a Deathrattle");
        Check(EffectModules.ByDbfId.ContainsKey(59721), "the egg enchantment is registered (its own card file carries it)");
        Numbers();
        SecretDiscoverThenHatch();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 5 && card[GameTag.ATK] == 0 && card[GameTag.HEALTH] == 3
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.EPIC && card[GameTag.DEATHRATTLE] == 1,
            $"Chromatic Egg is a 5 mana 0/3 neutral epic with a Deathrattle: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
    }

    private static void SecretDiscoverThenHatch()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 5);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        // 战吼挂起了一个发现；回答它（三选一，Answer 选第一份可打的答案）。
        MechanicProof.Answer(game, player);
        var egg = player.BoardZone[0];
        Check(egg.Card.Id == Id, $"the egg is in play: {egg.Card.Id}");
        Check(player.HandZone.Count(p => p.Card.IsRace(Race.DRAGON)) == 0,
            "the picked dragon is NOT in hand (secretly discovered)");
        int pickId = egg[ChromaticEgg.EggPick];
        Check(pickId != 0 && game.IdEntityDic[pickId].Card.IsRace(Race.DRAGON),
            $"the egg remembers the picked dragon ({game.IdEntityDic[pickId].Card.Id})");
        string pickedDragon = game.IdEntityDic[pickId].Card.Id;
        MechanicProof.Damage(game, egg, 3);
        Check(player.BoardZone.Count == 1 && player.BoardZone[0].Card.Id == pickedDragon
            && player.BoardZone[0].Health == game.IdEntityDic[pickId].Card[GameTag.HEALTH],
            $"the egg hatched into the picked dragon at full stats: {Board(player)}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("chromatic-egg", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Chromatic Egg was played in the smoke games");
        Console.WriteLine("  Chromatic Egg was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static string Board(Controller player) => string.Join(", ", player.BoardZone.Select(m => m.Card.Id));

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
