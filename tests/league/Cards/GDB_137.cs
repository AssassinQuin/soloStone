using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

// 明澈圣契（GDB_137，引擎文件 Sets/League/GDB_137.cs）：3 费圣骑士普通神圣法术，圣契，
// 「抽两张随从牌。如果此牌法力值消耗为（0）点，使他们获得+2/+1。」
// 一张牌一组断言：卡表数值、付完是 0 时抽到的两张随从牌各 +2/+1（打出来是加过的）、付完不是 0 时只抽不加、
// 牌库里没有随从牌就不抽也不吃疲劳、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class LibramOfClarityProof
{
    private const string Id = "GDB_137", Enchant = "GDB_137e1";
    private const string Boar = MechanicProof.Boar, Raptor = MechanicProof.Raptor, Coin = MechanicProof.Coin;

    [GroupProof("card-GDB_137")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Enchant);
        Numbers();
        AtZeroCostTheyGrow();
        AtThreeManaTheyDoNot();
        NothingToDraw();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.SPELL && card.Cost == 3 && card.Class == CardClass.PALADIN && card.Rarity == Rarity.COMMON
            && card[GameTag.SPELL_SCHOOL] == 5 && card.Text.Contains("+2/+1"),
            $"Libram of Clarity is a 3 mana Paladin common Holy spell: {card.Cost} mana, class {card.Class}, rarity {card.Rarity}, school {card[GameTag.SPELL_SCHOOL]}");
        var enchant = Cards.FromId(Enchant);
        Check(enchant.Type == CardType.ENCHANTMENT && enchant.Text.Contains("+2/+1"), $"Clarity is the enchantment: {enchant.Type}, {enchant.Text}");
    }

    // 牌库里的随从牌只有迅猛龙（3/2）和野猪（1/1）。3 颗水晶打出，付完是 0：两张都抽到，各 +2/+1；把迅猛龙打出来是 5/3。
    private static void AtZeroCostTheyGrow()
    {
        var game = OnlyMinionsInDeck(Raptor, Boar);
        var player = game.Player1;
        MechanicProof.Mana(player, 3);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var hand = MechanicProof.Hand(player);
        Check(player.RemainingMana == 0 && hand.OrderBy(id => id).SequenceEqual(new[] { Boar, Raptor }.OrderBy(id => id)),
            $"two minions drawn: {string.Join(", ", hand)}");
        Check(MechanicProof.InHand(player, Raptor)[GameTag.ATK] == 5 && MechanicProof.InHand(player, Raptor)[GameTag.HEALTH] == 3
            && MechanicProof.InHand(player, Boar)[GameTag.ATK] == 3 && MechanicProof.InHand(player, Boar)[GameTag.HEALTH] == 2,
            $"they got +2/+1: Raptor {MechanicProof.InHand(player, Raptor)[GameTag.ATK]}/{MechanicProof.InHand(player, Raptor)[GameTag.HEALTH]}, "
            + $"Boar {MechanicProof.InHand(player, Boar)[GameTag.ATK]}/{MechanicProof.InHand(player, Boar)[GameTag.HEALTH]}");
        MechanicProof.Mana(player, 3);
        var raptor = (SabberStoneCore.Model.Entities.Minion)MechanicProof.InHand(player, Raptor);
        MechanicProof.Play(player, raptor);
        Check(raptor.Zone == player.BoardZone && raptor.AttackDamage == 5 && raptor.Health == 3, $"the Raptor comes down as 5/3: {raptor.AttackDamage}/{raptor.Health}");
    }

    // 10 颗水晶打出，付完不是 0：抽两张随从牌，不加。
    private static void AtThreeManaTheyDoNot()
    {
        var game = OnlyMinionsInDeck(Raptor, Boar);
        var player = game.Player1;
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(MechanicProof.Hand(player).Length == 2 && MechanicProof.InHand(player, Raptor)[GameTag.ATK] == 3
            && MechanicProof.InHand(player, Boar)[GameTag.HEALTH] == 1,
            $"drawn without the bonus: Raptor {MechanicProof.InHand(player, Raptor)[GameTag.ATK]}/{MechanicProof.InHand(player, Raptor)[GameTag.HEALTH]}, "
            + $"Boar {MechanicProof.InHand(player, Boar)[GameTag.ATK]}/{MechanicProof.InHand(player, Boar)[GameTag.HEALTH]}");
    }

    // 牌库里没有随从牌：打出后手牌不变，英雄不吃疲劳。
    private static void NothingToDraw()
    {
        var game = OnlyMinionsInDeck();
        var player = game.Player1;
        MechanicProof.Mana(player, 3);
        MechanicProof.SetHand(player, Id, Coin);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(MechanicProof.Hand(player).SequenceEqual(new[] { Coin }) && player.Hero.Health == 30,
            $"nothing drawn, no fatigue: hand [{string.Join(", ", MechanicProof.Hand(player))}], {player.Hero.Health} Health");
    }

    // 一号玩家的牌库里除了这几张随从牌都是幸运币（MechanicProof.Deck 用小精灵填满，小精灵也是随从牌）。
    private static Game OnlyMinionsInDeck(params string[] minionIds) =>
        MechanicProof.NewGame(minionIds.Select(Cards.FromId).Concat(Enumerable.Repeat(Cards.FromId(Coin), 30 - minionIds.Length)),
            MechanicProof.Deck());

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("libram-of-clarity", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Libram of Clarity was played in the smoke games");
        Console.WriteLine("  Libram of Clarity was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
