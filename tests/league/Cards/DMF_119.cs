using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 邪恶低语（DMF_119，引擎文件 Sets/League/DMF_119.cs）：1 费术士法术，「弃掉你手牌中法力值消耗最低的牌。使你的所有随从获得+1/+1。」
// 断言跟着这组：卡表数值、弃掉当前费用最低的手牌、平手取最靠左的一张、全体随从 +1/+1（空手也加）、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class DMF_119Proof
{
    private const string Id = "DMF_119";

    [GroupProof("card-DMF_119")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, "DMF_119e");
        Numbers();
        DiscardsTheLowestCostCard();
        TiesGoToTheLeftMostCard();
        BuffsAllMinionsEvenWithEmptyHand();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.SPELL && card.Collectible && card.Cost == 1 && card.Class == CardClass.WARLOCK,
            $"Wicked Whispers is a 1 mana Warlock spell: {card.Cost} mana");
    }

    private static void DiscardsTheLowestCostCard()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var ogre = LeagueCardsProof.Summon(player, MechanicProof.Ogre);
        MechanicProof.SetHand(player, MechanicProof.Wisp, MechanicProof.Raptor, MechanicProof.Taunt, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 1);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(!player.HandZone.Any(p => p.Card.Id == MechanicProof.Wisp), "the 0-cost Wisp was discarded");
        Check(player.HandZone.Any(p => p.Card.Id == MechanicProof.Raptor) && player.HandZone.Any(p => p.Card.Id == MechanicProof.Taunt),
            "the higher-cost cards stayed in hand: " + string.Join(", ", player.HandZone.Select(p => p.Card.Id)));
        Check(ogre.AttackDamage == 7 && ogre.Health == 8, $"the minion got +1/+1: Ogre {ogre.AttackDamage}/{ogre.Health}");
    }

    private static void TiesGoToTheLeftMostCard()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        LeagueCardsProof.Summon(player, MechanicProof.Wisp);
        // 硬币和小精灵都是 0 费：平手，弃最靠左的硬币。
        MechanicProof.SetHand(player, MechanicProof.Coin, MechanicProof.Wisp, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 1);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(!player.HandZone.Any(p => p.Card.Id == MechanicProof.Coin), "among equal-cost cards the left-most one (the Coin) was discarded");
        Check(player.HandZone.Any(p => p.Card.Id == MechanicProof.Wisp), "the right equal-cost card stayed in hand");
    }

    private static void BuffsAllMinionsEvenWithEmptyHand()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var ogre = LeagueCardsProof.Summon(player, MechanicProof.Ogre);
        var wisp = LeagueCardsProof.Summon(player, MechanicProof.Wisp);
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 1);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.HandZone.Count == 0, "nothing was discarded from an empty hand");
        Check(ogre.AttackDamage == 7 && ogre.Health == 8 && wisp.AttackDamage == 2 && wisp.Health == 2,
            $"every friendly minion got +1/+1: Ogre {ogre.AttackDamage}/{ogre.Health}, Wisp {wisp.AttackDamage}/{wisp.Health}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("wicked-whispers", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Wicked Whispers was played in the smoke games");
        Console.WriteLine("  Wicked Whispers was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
