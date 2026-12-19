using System;
using System.Linq;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 硕铠鼠（ULD_258，引擎文件 Sets/League/ULD_258.cs，登记在 LeagueCards.cs）：6 费 4/8 的战士野兽传说随从，嘲讽，
// 「在你的回合结束时，使你手牌中所有嘲讽随从牌获得+2/+2。」
// 一张牌一组断言：有行为（本体和 ULD_258e 各一段）、卡表数值、回合结束时手里的嘲讽随从 +2/+2（非嘲讽的不动）、
// 对面的回合结束不再加一次（自己的回合结束才发）、每个自己的回合结束都发（后进手的也轮到）、打出后 buff 跟着走、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class ULD_258Proof
{
    private const string Id = "ULD_258";
    private const string Enchant = "ULD_258e";

    [GroupProof("card-ULD_258")]
    internal static void Run()
    {
        Check(Cards.FromId(Id).Implemented && Cards.FromId(Id).Power?.Trigger != null,
            "Armagedillo has a behaviour: an end-of-turn Trigger");
        Check(Cards.FromId(Enchant).Implemented && Cards.FromId(Enchant).Power?.Enchant != null,
            "Tough (ULD_258e) carries the +2/+2 enchant");
        Numbers();
        BuffsHandTauntsAtOwnTurnEnd();
        PlayedTauntKeepsTheBuff();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 6 && card[GameTag.ATK] == 4
            && card[GameTag.HEALTH] == 8 && card.Class == CardClass.WARRIOR && card.Rarity == Rarity.LEGENDARY
            && card[GameTag.TAUNT] == 1 && card.IsRace(Race.BEAST),
            $"Armagedillo is a 6 mana 4/8 Taunt Beast Warrior Legendary: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
    }

    // 打出硕铠鼠，手里一只嘲讽的森金御盾大师、一只小精灵：自己回合结束，森金 +2/+2（3/5 -> 5/7），小精灵不动。
    // 对面的回合结束不再加；自己下一个回合结束再加一次（7/9）；之后换一只新的嘲讽随从进手：先不加，下一次回合结束才加。
    private static void BuffsHandTauntsAtOwnTurnEnd()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var opponent = game.Player2;
        MechanicProof.SetHand(player, Id, MechanicProof.Taunt, MechanicProof.Wisp);
        game.DeathProcessingAndAuraUpdate();
        Check(MechanicProof.InHand(player, MechanicProof.Taunt)[GameTag.ATK] == 3,
            "the Sen'jin in hand starts at 3 Attack");
        MechanicProof.Mana(player, 6);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        MechanicProof.EndTurn(player);

        var taunt = MechanicProof.InHand(player, MechanicProof.Taunt);
        Check(taunt[GameTag.ATK] == 5 && taunt[GameTag.HEALTH] == 7,
            $"at the end of your turn the hand Taunt got +2/+2: {taunt[GameTag.ATK]}/{taunt[GameTag.HEALTH]}");
        var wisp = MechanicProof.InHand(player, MechanicProof.Wisp);
        Check(wisp[GameTag.ATK] == 1 && wisp[GameTag.HEALTH] == 1,
            $"the Wisp in hand is untouched: {wisp[GameTag.ATK]}/{wisp[GameTag.HEALTH]}");

        MechanicProof.EndTurn(opponent);   // 对面的回合结束，回到自己
        Check(taunt[GameTag.ATK] == 5 && taunt[GameTag.HEALTH] == 7,
            $"the opponent's turn end adds nothing: {taunt[GameTag.ATK]}/{taunt[GameTag.HEALTH]}");

        MechanicProof.EndTurn(player);     // 自己的第二个回合结束
        Check(taunt[GameTag.ATK] == 7 && taunt[GameTag.HEALTH] == 9,
            $"every end of your turn buffs again: {taunt[GameTag.ATK]}/{taunt[GameTag.HEALTH]}");

        MechanicProof.EndTurn(game.Player2);   // 回到自己
        // 新的嘲讽随从在自己回合中途进手：立刻不加，到下一次自己的回合结束才加。
        MechanicProof.SetHand(player, MechanicProof.Taunt);
        taunt = MechanicProof.InHand(player, MechanicProof.Taunt);
        Check(taunt[GameTag.ATK] == 3 && taunt[GameTag.HEALTH] == 5,
            $"a Taunt that arrives after the trigger is not buffed retroactively: {taunt[GameTag.ATK]}/{taunt[GameTag.HEALTH]}");
        MechanicProof.EndTurn(player);
        Check(taunt[GameTag.ATK] == 5 && taunt[GameTag.HEALTH] == 7,
            $"the next end of your turn buffs it too: {taunt[GameTag.ATK]}/{taunt[GameTag.HEALTH]}");
    }

    // 加过 buff 的嘲讽随从打出后还是 5/7：手牌上的数值 buff 是永久的，跟着实体走。
    private static void PlayedTauntKeepsTheBuff()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id, MechanicProof.Taunt);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 6);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        MechanicProof.EndTurn(player);
        var taunt = MechanicProof.InHand(player, MechanicProof.Taunt);
        Check(taunt[GameTag.ATK] == 5 && taunt[GameTag.HEALTH] == 7,
            $"the hand Taunt got +2/+2: {taunt[GameTag.ATK]}/{taunt[GameTag.HEALTH]}");

        MechanicProof.EndTurn(game.Player2);   // 回到自己
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, taunt);
        var inPlay = player.BoardZone.First(m => m.Card.Id == MechanicProof.Taunt);
        Check(player.BoardZone.Count == 2, "the Sen'jin is played");
        Check(inPlay.AttackDamage == 5 && inPlay.Health == 7,
            $"the buff follows the minion into play: {inPlay.AttackDamage}/{inPlay.Health}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("armagedillo", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Armagedillo was played in the smoke games");
        Console.WriteLine("  Armagedillo was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
