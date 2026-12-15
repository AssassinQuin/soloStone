using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 艾雅·黑掌（WON_136，引擎文件 Sets/League/WON_136.cs）：6 费 6/3 的中立传说随从，
// 「战吼，亡语：召唤一个青玉魔像。」断言：卡表数值、战吼召唤 1/1 的青玉魔像、亡语召唤 2/2 的（每个玩家独立计数）、
// 对面的第一只也是 1/1、满场时计数不动（下一只还是原尺寸）、冒烟。
internal static class WON_136Proof
{
    private const string Id = "WON_136";

    [GroupProof("card-WON_136")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        JadeGolemsGrow();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 6 && card[GameTag.ATK] == 6 && card[GameTag.HEALTH] == 3
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.LEGENDARY && card[GameTag.DEATHRATTLE] == 1
            && card[GameTag.BATTLECRY] == 1,
            $"Aya Blackpaw is a 6 mana 6/3 neutral legendary with a Battlecry and a Deathrattle: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        var golem = Cards.FromId("CFM_712_t01");
        Check(golem.Type == CardType.MINION && !golem.Collectible && golem.Cost == 1
            && golem[GameTag.ATK] == 1 && golem[GameTag.HEALTH] == 1,
            "the Jade Golem base definition (CFM_712_t01) is a 1 mana 1/1");
    }

    private static void JadeGolemsGrow()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var opponent = game.Player2;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        // 对面也来一只：召唤不发声吼，打死它走亡语——对面计数从 1 起，出 1/1。
        LeagueCardsProof.Summon(opponent, Id);
        MechanicProof.Damage(game, opponent.BoardZone[0], 3);
        Check(opponent.BoardZone.Count == 1 && opponent.BoardZone[0].Card.Id == "CFM_712_t01" && opponent.BoardZone[0].AttackDamage == 1,
            $"the opponent's first Jade Golem (via its deathrattle) is a 1/1: {Board(opponent)}");
        // 我的第一只：战吼出 1/1；打死艾雅（亡语）出 2/2；第二只艾雅的战吼出 3/3（对面那只不算在我的计数里）。
        MechanicProof.Mana(player, 6);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var aya = player.BoardZone.First(m => m.Card.Id == Id);
        var golem = player.BoardZone.Last(m => m.Card.Id == "CFM_712_t01");
        Check(golem.AttackDamage == 1 && golem.Health == 1 && golem.Cost == 1,
            $"my first Jade Golem is a 1/1: {golem.AttackDamage}/{golem.Health}");
        MechanicProof.Damage(game, aya, 3);
        Check(player.BoardZone.Count(m => m.Card.Id == "CFM_712_t01") == 2
            && player.BoardZone.Any(m => m.Card.Id == "CFM_712_t01" && m.AttackDamage == 2 && m.Health == 2 && m.Cost == 2),
            $"Aya's Deathrattle summoned the 2/2 Jade Golem beside the 1/1: {string.Join(", ", player.BoardZone.Select(m => m.Card.Id + " " + m.AttackDamage + "/" + m.Health + " cost " + m.Cost))}");
        // 第二只艾雅：战吼出 3/3。
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 6);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var third = player.BoardZone.Last(m => m.Card.Id == "CFM_712_t01");
        Check(third.AttackDamage == 3 && third.Health == 3 && third.Cost == 3,
            $"my second Aya's battlecry summons the 3/3 (the opponent's golem did not count): {Board(player)}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("aya-blackpaw", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Aya Blackpaw was played in the smoke games");
        Console.WriteLine("  Aya Blackpaw was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static string Board(Controller player) => string.Join(", ", player.BoardZone.Select(m => m.Card.Id));

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
