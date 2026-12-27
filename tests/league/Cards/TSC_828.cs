// 女祭司瓦丽丝琪（TSC_828，引擎文件 Sets/League/TSC_828.cs）：1 费 1/1 传说随从「战吼：在本回合
// 每施放过一张法术，就复原一个空法力水晶」。一组断言：卡表数值、施放一张法术复原一个水晶、两张复原
// 两个、一张没施放过就不复原（暗影视界当无事的计数法术——牌库没法术时它的发现不开，施放干净结算）。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

internal static class TSC_828Proof
{
    private const string Id = "TSC_828", Visions = "UNG_029";

    [GroupProof("card-TSC_828")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        RestoresOnePerSpellCast();
        RestoresNothingWithoutSpells();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 1
                && card[GameTag.ATK] == 1 && card[GameTag.HEALTH] == 1
                && card.Rarity == Rarity.LEGENDARY && card[GameTag.ELITE] == 1 && card[GameTag.BATTLECRY] == 1,
            $"Priestess Valishj is a 1 mana 1/1 legendary minion with a Battlecry: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
    }

    // 满水晶 10：施放一张 2 费法术再上它（1 费）——花 3、复原 1，剩 8；两张法术花 5、复原 2，剩 7。
    private static void RestoresOnePerSpellCast()
    {
        foreach ((int spells, int expected) in new[] { (1, 8), (2, 7) })
        {
            var game = MechanicProof.NewGame();
            var player = game.Player1;
            var hand = Enumerable.Repeat(Visions, spells).Concat(new[] { Id });
            MechanicProof.SetHand(player, hand.ToArray());
            MechanicProof.Mana(player, 10);
            foreach (var playable in player.HandZone.Where(c => c.Card.Id == Visions).ToArray())
                MechanicProof.Play(player, playable);
            Check(player.CardsPlayedThisTurn.Count(c => c.Type == CardType.SPELL) == spells,
                $"{spells} spell(s) cast before the battlecry");
            MechanicProof.Play(player, MechanicProof.InHand(player, Id));
            Check(player.RemainingMana == expected,
                $"{spells} spell(s) restore {spells} crystal(s): remaining {player.RemainingMana} (expected {expected})");
        }
    }

    // 本回合一张法术都没施放过：上它不复原任何水晶（满 10 用 1 剩 9）。
    private static void RestoresNothingWithoutSpells()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        Check(player.CardsPlayedThisTurn.Count(c => c.Type == CardType.SPELL) == 0, "no spell cast this turn");
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.RemainingMana == 9,
            $"no spell, no restore: remaining {player.RemainingMana} (expected 9)");
    }

    private static void Smoke()
    {
        // 冒烟牌表恰好 15 张（每张 ×2 成 30）：Classics 跳过一张给 Id 和 Visions 腾位。
        var run = MechanicProof.Smoke("priestess-valishj", new[] { Id, Visions }.Concat(MechanicProof.Classics.Skip(1)).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Priestess Valishj was played in the smoke games");
        Console.WriteLine("  Priestess Valishj was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
