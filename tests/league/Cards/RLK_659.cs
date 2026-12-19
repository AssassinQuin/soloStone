using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 阿努布雷坎（RLK_659，引擎文件 Sets/League/RLK_659.cs）：8 费 7/7 的德鲁伊传说亡灵随从，
// 「战吼：获得5点护甲值。在本回合中，你的下三个随从牌用护甲值代替法力值来支付。」
// 一张牌一组断言：卡表数值（8 费 7/7、亡灵、德鲁伊、传说；附魔 RLK_659e 登记）、战吼得 5 点护甲、
// 下三个随从按费用扣护甲、法力一分不动（0 费随从也占一格充能）、第四个随从回到法力支付、
// 护甲不够时随从出不来（法力再多也不行）、充能随出牌走完附魔撤掉、自己打出的那一次不算充能、
// 回合结束充能过期（下一个回合回到法力支付）、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class RLK_659Proof
{
    private const string Id = "RLK_659", Enchant = "RLK_659e";
    private const string Wisp = MechanicProof.Wisp, Boar = MechanicProof.Boar, Raptor = MechanicProof.Raptor,
        Ogre = MechanicProof.Ogre;

    [GroupProof("card-RLK_659")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Enchant);
        Numbers();
        BattlecryGrantsArmor();
        ThreeMinionsCostArmor();
        NotEnoughArmorStopsThePlay();
        OwnPlayIsNotACharge();
        ChargesExpireAtTurnEnd();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 8 && card[GameTag.ATK] == 7
            && card[GameTag.HEALTH] == 7 && card.Class == CardClass.DRUID && card.Rarity == Rarity.LEGENDARY
            && card.IsRace(Race.UNDEAD) && card[GameTag.BATTLECRY] == 1,
            $"Anub'Rekhan is an 8 mana 7/7 Druid legendary Undead with a Battlecry: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        var enchant = Cards.FromId(Enchant);
        Check(!enchant.Collectible && enchant.Type == CardType.ENCHANTMENT
            && enchant[GameTag.TAG_ONE_TURN_EFFECT] == 1,
            "the RLK_659e charge enchantment is a one-turn enchantment");
    }

    private static Game AnubRekhanInPlay(out Controller player)
    {
        var game = MechanicProof.NewGame();
        player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 8);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        return game;
    }

    // 战吼：英雄获得 5 点护甲，充能附魔带上 3 格充能。
    private static void BattlecryGrantsArmor()
    {
        AnubRekhanInPlay(out var player);
        Check(player.Hero.Armor == 5, $"the battlecry granted 5 Armor: {player.Hero.Armor}");
        var actor = player.AppliedEnchantments?.FirstOrDefault(e => e.Card.Id == Enchant);
        Check(actor != null && actor[GameTag.TAG_SCRIPT_DATA_NUM_1] == 3,
            "the charge enchantment is armed on the controller with three charges");
        Check(player.RemainingMana == 0, $"the 8 mana were spent: {player.RemainingMana}");
    }

    // 下三个随从：按各自的费用扣护甲，法力不动（打阿努布雷坎用的 8 费已经是 0），0 费随从占一格充能、不扣护甲。
    private static void ThreeMinionsCostArmor()
    {
        var game = AnubRekhanInPlay(out var player);
        MechanicProof.SetHand(player, Boar, Raptor, Wisp, Ogre);
        game.DeathProcessingAndAuraUpdate();
        Check(MechanicProof.Find(player, PlayerTaskType.PLAY_CARD, MechanicProof.InHand(player, Ogre)) == null,
            "a 6-cost minion is not offered with 5 armor (armor pays instead of mana)");
        MechanicProof.Play(player, MechanicProof.InHand(player, Boar));
        Check(player.Hero.Armor == 4 && player.RemainingMana == 0,
            $"the 1-cost Boar cost 1 Armor: armor {player.Hero.Armor}, mana {player.RemainingMana}");
        MechanicProof.Play(player, MechanicProof.InHand(player, Raptor));
        Check(player.Hero.Armor == 2 && player.RemainingMana == 0,
            $"the 2-cost Raptor cost 2 Armor: armor {player.Hero.Armor}, mana {player.RemainingMana}");
        MechanicProof.Play(player, MechanicProof.InHand(player, Wisp));
        Check(player.Hero.Armor == 2,
            $"the 0-cost Wisp used a charge but no armor: armor {player.Hero.Armor}");
        Check(player.AppliedEnchantments == null || !player.AppliedEnchantments.Any(e => e.Card.Id == Enchant),
            "the charge enchantment is removed after the third minion");
        MechanicProof.Mana(player, 6);
        MechanicProof.Play(player, MechanicProof.InHand(player, Ogre));
        Check(player.RemainingMana == 0 && player.Hero.Armor == 2,
            $"the fourth minion costs mana again: mana {player.RemainingMana}, armor {player.Hero.Armor}");
    }

    // 护甲不够的随从出不来：法力顶满也一样（护甲代替的是法力，不是加项）。
    private static void NotEnoughArmorStopsThePlay()
    {
        var game = AnubRekhanInPlay(out var player);
        MechanicProof.SetHand(player, Ogre);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 10);
        Check(MechanicProof.Find(player, PlayerTaskType.PLAY_CARD, MechanicProof.InHand(player, Ogre)) == null,
            "a minion costing more than the armor is not playable even with full mana");
    }

    // 阿努布雷坎自己的那次出牌不算「下三个」：战吼之后三格充能一格没少，第一个随从用护甲支付。
    private static void OwnPlayIsNotACharge()
    {
        var game = AnubRekhanInPlay(out var player);
        var actor = player.AppliedEnchantments?.FirstOrDefault(e => e.Card.Id == Enchant);
        Check(actor != null, "the charge enchantment is armed after the battlecry");
        MechanicProof.SetHand(player, Boar);
        game.DeathProcessingAndAuraUpdate();
        Check(actor[GameTag.TAG_SCRIPT_DATA_NUM_1] == 3,
            "no charge was consumed by Anub'Rekhan's own play: three left");
        MechanicProof.Play(player, MechanicProof.InHand(player, Boar));
        Check(player.Hero.Armor == 4 && player.RemainingMana == 0,
            $"the first minion after the battlecry is paid with Armor: armor {player.Hero.Armor}, mana {player.RemainingMana}");
        Check(actor[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2, "the Boar consumed one charge: two left");
    }

    // 回合结束充能过期：下一个回合随从回到法力支付。
    private static void ChargesExpireAtTurnEnd()
    {
        var game = AnubRekhanInPlay(out var player);
        MechanicProof.SetHand(player, Boar);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(game.Player2);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Boar));
        Check(player.Hero.Armor == 5 && player.RemainingMana == 9,
            $"after the turn ends the minion costs mana again: armor {player.Hero.Armor}, mana {player.RemainingMana}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("anubrekhan-armor", new[] { Id, Boar, Raptor, Wisp }.Concat(MechanicProof.Classics.Take(11)).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Anub'Rekhan was played in the smoke games");
        Console.WriteLine("  Anub'Rekhan was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
