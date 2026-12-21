using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 银蛇（WW_808，引擎文件 Sets/League/WW_808.cs）：3 费 2/3 的猎人普通野兽随从，突袭、剧毒，
// 「快枪：在本回合中获得免疫。」一组断言：卡表数值、快枪打出时获得免疫、回合结束免疫消失、
// 不是快枪时没有免疫、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class WW_808Proof
{
    private const string Id = "WW_808", Enchant = "WW_808e";

    [GroupProof("card-WW_808")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Enchant);
        Numbers();
        QuickdrawGivesImmuneThisTurn();
        NoQuickdrawNoImmune();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 3 && card[GameTag.ATK] == 2 && card[GameTag.HEALTH] == 3
            && card.Class == CardClass.HUNTER && card.Rarity == Rarity.COMMON && card.IsRace(Race.BEAST) && card[GameTag.RUSH] == 1
            && card[GameTag.POISONOUS] == 1,
            $"Silver Serpent is a 3 mana 2/3 Hunter common Beast with Rush and Poisonous: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        var enchant = Cards.FromId(Enchant);
        Check(enchant.Type == CardType.ENCHANTMENT && enchant.Implemented, $"WW_808e is the Immune enchantment: {enchant.Type}");
    }

    private static void QuickdrawGivesImmuneThisTurn()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 3);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var minion = player.BoardZone.Single(m => m.Card.Id == Id);
        Check(minion[GameTag.IMMUNE] == 1, $"Quickdraw gives it Immune: {minion[GameTag.IMMUNE]}");
        MechanicProof.EndTurn(player);
        Check(minion[GameTag.IMMUNE] == 0, $"the Immunity ends with the turn: {minion[GameTag.IMMUNE]}");
    }

    private static void NoQuickdrawNoImmune()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(game.Player2);
        MechanicProof.Mana(player, 3);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var minion = player.BoardZone.Single(m => m.Card.Id == Id);
        Check(minion[GameTag.IMMUNE] == 0, $"without Quickdraw it is not Immune: {minion[GameTag.IMMUNE]}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("silver-serpent", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Silver Serpent was played in the smoke games");
        System.Console.WriteLine("  Silver Serpent was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
