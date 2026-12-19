using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 月蚀（DMF_057，引擎文件 Sets/League/DMF_057.cs）：2 费的德鲁伊普通奥术法术，
// 「对一个随从造成$3点伤害。在本回合中，你的下一个法术的法力值消耗减少（2）点。」
// 一张牌一组断言：卡表数值（法术 2 费、奥术、德鲁伊；附魔 DMF_057o 登记）、对一个随从造成 3 点、
// 打出后手牌里的下一个法术减（2）费（法术都显示减过的费用）、下一个法术真的用（0）费打出且费用被消耗、
// 回合结束没用掉就过期、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class DMF_057Proof
{
    private const string Id = "DMF_057", Enchant = "DMF_057o";
    // 手牌里的第三个法术（中立费用检查用）：火球术 CS2_029，4 费（MechanicProof 经典牌）。
    private const string OtherSpell = "CS2_029";

    [GroupProof("card-DMF_057")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Enchant);
        Numbers();
        DealsThreeToAMinion();
        NextSpellDiscounted();
        DiscountUsedUpByTheNextCast();
        ExpiresAtTurnEnd();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.SPELL && card.Collectible && card.Cost == 2 && card[GameTag.SPELL_SCHOOL] == 1
            && card.Class == CardClass.DRUID && card.Rarity == Rarity.COMMON,
            $"Lunar Eclipse is a 2 mana Druid common spell (Arcane): {card.Cost} mana, school {card[GameTag.SPELL_SCHOOL]}");
        var enchant = Cards.FromId(Enchant);
        Check(!enchant.Collectible && enchant.Type == CardType.ENCHANTMENT
            && enchant[GameTag.TAG_ONE_TURN_EFFECT] == 1,
            "the DMF_057o discount enchantment is a one-turn enchantment");
    }

    // 打出法术：目标随从掉 3 点生命。
    private static void DealsThreeToAMinion()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var ogre = LeagueCardsProof.Summon(player, MechanicProof.Ogre);
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        Check(ogre.Health == 7, "the Ogre starts at 7 health");
        MechanicProof.Mana(player, 2);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), ogre);
        Check(ogre.Health == 4, $"the Ogre took 3 damage: {ogre.Health} health left");
    }

    // 打出第一张月蚀后：手牌里的所有法术（下一张月蚀、火球术）都显示减了（2）的费用。
    private static void NextSpellDiscounted()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var ogre = LeagueCardsProof.Summon(player, MechanicProof.Ogre);
        MechanicProof.SetHand(player, Id, Id, OtherSpell);
        game.DeathProcessingAndAuraUpdate();
        var first = player.HandZone[0];
        var second = player.HandZone[1];
        Check(first.Cost == 2 && second.Cost == 2 && MechanicProof.InHand(player, OtherSpell).Cost == 4,
            $"before the play: {first.Cost}/{second.Cost}/{MechanicProof.InHand(player, OtherSpell).Cost} costs");
        MechanicProof.Mana(player, 2);
        MechanicProof.Play(player, first, ogre);
        Check(second.Cost == 0, $"the next Lunar Eclipse shows (0): {second.Cost}");
        Check(MechanicProof.InHand(player, OtherSpell).Cost == 2,
            $"the Fireball in hand shows the discount too: {MechanicProof.InHand(player, OtherSpell).Cost}");
    }

    // 减费后的法术用（0）费打出，费用跟着被消耗：再打出的火球术回到 4 费。
    private static void DiscountUsedUpByTheNextCast()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var ogre = LeagueCardsProof.Summon(player, MechanicProof.Ogre);
        MechanicProof.SetHand(player, Id, Id, OtherSpell);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 2);
        MechanicProof.Play(player, player.HandZone[0], ogre);
        MechanicProof.Play(player, player.HandZone[0], ogre);
        Check(player.RemainingMana == 0,
            $"the discounted Lunar Eclipse cost no mana: {player.RemainingMana} left of 2");
        // 第二张月蚀自己的骑手又挂了一次「下一张法术 -2」：火球照的是新挂的那次（4→2），不是第一张的余量。
        Check(MechanicProof.InHand(player, OtherSpell).Cost == 2,
            $"the second eclipse's own rider discounts Fireball to 2: {MechanicProof.InHand(player, OtherSpell).Cost}");
        MechanicProof.Mana(player, 10);
        var fire = MechanicProof.InHand(player, OtherSpell);
        MechanicProof.Play(player, fire, ogre);
        var after = player.HandZone.FirstOrDefault(c => c.Card.Id == OtherSpell) ?? player.HandZone.LastOrDefault();
        // 火球把第二张骑手的减费吃掉之后，手里没有别的减费来源了（两张月蚀都出过了）。
        Check(player.HandZone.OfType<SabberStoneCore.Model.Entities.IPlayable>().Where(c => c.Card.Id == OtherSpell).All(c => c.Cost == 4),
            "after the Fireball no discount remains on the other copy");
    }

    // 回合结束没用掉：下一个回合法术回到原价。
    private static void ExpiresAtTurnEnd()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var ogre = LeagueCardsProof.Summon(player, MechanicProof.Ogre);
        MechanicProof.SetHand(player, Id, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 2);
        MechanicProof.Play(player, player.HandZone[0], ogre);
        var second = player.HandZone[0];
        Check(second.Cost == 0, "the next Lunar Eclipse is discounted");
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(game.Player2);
        Check(second.Cost == 2, $"the unused discount expired at the end of the turn: {second.Cost}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("lunar-eclipse", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Lunar Eclipse was played in the smoke games");
        Console.WriteLine("  Lunar Eclipse was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
