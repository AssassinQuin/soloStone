using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

// 雷诺·杰克逊（CORE_LOE_011，核心系列的重印，引擎文件 Sets/League/CORE_LOE_011.cs）：6 费 4/6 中立传说。
// 「战吼：如果你的牌库里没有相同的牌，则为你的英雄恢复所有生命值。」
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class CORE_LOE_011Proof
{
    private const string Id = "CORE_LOE_011";

    [GroupProof("card-CORE_LOE_011")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        var card = Cards.FromId(Id);
        Check(card.Cost == 6 && card[GameTag.ATK] == 4 && card[GameTag.HEALTH] == 6 && card.Type == CardType.MINION
            && card[GameTag.BATTLECRY] == 1 && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.LEGENDARY,
            "Reno Jackson (Core) is a 6 mana 4/6 neutral legend with a Battlecry");
        Check(card.Identity.Equals(Cards.FromId("LOE_011").Identity),
            "the Core reprint is one card with Reno Jackson (LOE_011) for every rule that compares cards");
        HealsWithNoDuplicates();
        HealsNothingWithDuplicates();
    }

    // 牌库里没有相同的牌：受伤的英雄回满。
    private static void HealsWithNoDuplicates()
    {
        var game = MechanicProof.NewGame(NoDuplicates(), MechanicProof.Deck());
        var player = game.Player1;
        Check(player.DeckZone.Select(c => c.Card.Identity).Distinct().Count() == player.DeckZone.Count,
            "the deck really holds no two cards that are the same card");
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 6);
        MechanicProof.Damage(game, player.Hero, 12);
        Check(player.Hero.Damage == 12, "the hero is at 18 before");
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.Hero.Damage == 0 && player.Hero.Health == 30, $"with no duplicates in the deck he fully heals the hero: {player.Hero.Health}");
        Check(player.BoardZone.Any(m => m.Card.Id == Id && m.AttackDamage == 4 && m.Health == 6), "he is in play as a 4/6");
    }

    // 牌库里有相同的牌（小精灵）：不回血。
    private static void HealsNothingWithDuplicates()
    {
        var game = MechanicProof.NewGame(MechanicProof.Deck(), MechanicProof.Deck());
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 6);
        MechanicProof.Damage(game, player.Hero, 12);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.Hero.Damage == 12, $"with duplicates in the deck the hero is not healed: {player.Hero.Health}");
    }

    // 三十张身份各不相同的牌：雷诺加二十九张经典可收集随从（按资产编号排）。
    private static List<Card> NoDuplicates() => new[] { Cards.FromId(Id) }.Concat(Cards.All
            .Where(c => c.Collectible && c.Type == CardType.MINION && c.Set == CardSet.EXPERT1 && c.Id != Id)
            .DistinctBy(c => c.Identity).OrderBy(c => c.AssetId).Take(29)).ToList();

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
