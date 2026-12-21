using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

// 小丑鱼（TID_004，引擎文件 Sets/League/TID_004.cs）：3 费 3/2 的萨满普通鱼人随从，
// 「战吼：你的下两张鱼人牌的法力值消耗减少（2）点。」一组断言：卡表数值、手牌里的鱼人牌减 2 费、只减下两张、
// 非鱼人不减、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class TID_004Proof
{
    private const string Id = "TID_004", Aura = "TID_004e", Discount = "TID_004e2";
    private const string Murloc = "CS2_173"; // Bluegill Warrior, 2 mana Murloc

    [GroupProof("card-TID_004")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Aura, Discount);
        Numbers();
        DiscountsTheNextTwoMurlocs();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 3 && card[GameTag.ATK] == 3 && card[GameTag.HEALTH] == 2
            && card.Class == CardClass.SHAMAN && card.Rarity == Rarity.COMMON && card.IsRace(Race.MURLOC) && card[GameTag.BATTLECRY] == 1,
            $"Clownfish is a 3 mana 3/2 Shaman common Murloc with a Battlecry: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        var discount = Cards.FromId(Discount);
        Check(discount.Type == CardType.ENCHANTMENT && discount.Implemented, $"TID_004e2 is the cost enchantment: {discount.Type}");
    }

    private static void DiscountsTheNextTwoMurlocs()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id, Murloc, Murloc, Murloc, MechanicProof.Boar);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var murlocs = player.HandZone.Where(p => p.Card.Id == Murloc).ToArray();
        Check(murlocs.Length == 3 && murlocs.All(m => m.Cost == 0),
            $"all three Murlocs in hand cost 2 less: {string.Join(", ", murlocs.Select(m => m.Cost))}");
        Check(MechanicProof.InHand(player, MechanicProof.Boar).Cost == 1, "a non-Murloc keeps its cost");

        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, player.HandZone.First(p => p.Card.Id == Murloc));
        var left = player.HandZone.Where(p => p.Card.Id == Murloc).ToArray();
        Check(left.Length == 2 && left.All(m => m.Cost == 0),
            $"after the first Murloc the next one is still discounted: {string.Join(", ", left.Select(m => m.Cost))}");

        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, player.HandZone.First(p => p.Card.Id == Murloc));
        var last = player.HandZone.Single(p => p.Card.Id == Murloc);
        Check(last.Cost == 2, $"after the second Murloc the discount is gone: cost {last.Cost}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("clownfish", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Clownfish was played in the smoke games");
        System.Console.WriteLine("  Clownfish was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
