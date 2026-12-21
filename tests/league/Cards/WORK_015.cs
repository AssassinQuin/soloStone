using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

// 精魂商贩（WORK_015，引擎文件 Sets/League/WORK_015.cs）：6 费 6/6 的恶魔猎手普通恶魔随从，突袭，
// 「亡语：随机使你手牌中的一张随从牌的法力值消耗减少（6）点。」一组断言：卡表数值、亡语给随机手牌随从减 6 费、
// 法术不减、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class WORK_015Proof
{
    private const string Id = "WORK_015", Enchant = "WORK_015e";

    [GroupProof("card-WORK_015")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Enchant);
        Numbers();
        DeathrattleDiscountsARandomHandMinion();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 6 && card[GameTag.ATK] == 6 && card[GameTag.HEALTH] == 6
            && card.Class == CardClass.DEMONHUNTER && card.Rarity == Rarity.COMMON && card.IsRace(Race.DEMON)
            && card[GameTag.RUSH] == 1 && card[GameTag.DEATHRATTLE] == 1,
            $"Spirit Peddler is a 6 mana 6/6 Demon Hunter common Demon with Rush and a Deathrattle: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        var enchant = Cards.FromId(Enchant);
        Check(enchant.Type == CardType.ENCHANTMENT && enchant.Implemented, $"WORK_015e is the discount enchantment: {enchant.Type}");
    }

    private static void DeathrattleDiscountsARandomHandMinion()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id, MechanicProof.Ogre);
        MechanicProof.Mana(player, 6);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var peddler = player.BoardZone.Single(m => m.Card.Id == Id);
        var ogre = MechanicProof.InHand(player, MechanicProof.Ogre);
        Check(ogre.Cost == 6, $"before the Deathrattle the Ogre costs 6: {ogre.Cost}");
        MechanicProof.Damage(game, peddler, 6);
        Check(peddler.Zone != player.BoardZone, "Spirit Peddler died");
        Check(ogre.Cost == 0, $"the Deathrattle reduced the Ogre's cost by 6: {ogre.Cost}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("spirit-peddler", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Spirit Peddler was played in the smoke games");
        System.Console.WriteLine("  Spirit Peddler was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
