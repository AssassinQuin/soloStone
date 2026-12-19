using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 希希集（TOY_913，引擎文件 Sets/League/TOY_913.cs）：3 费 4/4 的恶魔猎手传说随从，
// 「战吼，流放，亡语：随机获取一张初版恶魔猎手卡牌（品相完美）。」
// 一张牌一组断言：卡表数值、三个触发各给一张（非两端一张、两端两张、死一张）、给的牌都在初版池里、
// 初版池的 11 张定义齐全且数值是初版（品相完美）、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class TOY_913Proof
{
    private const string Id = "TOY_913";

    // 初版池（和引擎文件里那份一致）：卡表里的初版印刷。
    private static readonly string[] FirstEdition =
    {
        "TOY_400t3", "TOY_913t2", "TOY_913t1", "TOY_401t2", "TOY_400t8",
        "TOY_401t", "TOY_400t6", "TOY_400t4", "TOY_400t7", "TOY_913t3", "TOY_400t5",
    };

    private static readonly string[] Fillers = { MechanicProof.Wisp, MechanicProof.Raptor, MechanicProof.Boar };

    [GroupProof("card-TOY_913")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        FirstEditionPool();
        BattlecryGrantsOne();
        OutcastGrantsASecond();
        RightEdgeGrantsTwo();
        DeathrattleGrantsOne();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 3 && card[GameTag.ATK] == 4 && card[GameTag.HEALTH] == 4
            && card.Class == CardClass.DEMONHUNTER && card.Rarity == Rarity.LEGENDARY
            && card[GameTag.BATTLECRY] == 1 && card[GameTag.OUTCAST] == 1 && card[GameTag.DEATHRATTLE] == 1,
            $"Ci'Cigi is a 3 mana 4/4 Demon Hunter legendary with Battlecry, Outcast and Deathrattle: "
            + $"{card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}, class {card.Class}, rarity {card.Rarity}, "
            + $"battlecry {card[GameTag.BATTLECRY]}, outcast {card[GameTag.OUTCAST]}, deathrattle {card[GameTag.DEATHRATTLE]}");
    }

    // 初版池：11 张定义都在引擎里，数值是初版（品相完美）的几处抽样。
    private static void FirstEditionPool()
    {
        foreach (string id in FirstEdition)
            Check(!Cards.FromId(id).Collectible, id + " is a non-collectible first-edition printing");
        Check(Cards.FromId("TOY_400t3").Cost == 0, "first-edition Twin Slice costs 0: " + Cards.FromId("TOY_400t3").Cost);
        Check(Cards.FromId("TOY_400t4").Cost == 5 && Cards.FromId("TOY_400t4")[GameTag.ATK] == 10 && Cards.FromId("TOY_400t4")[GameTag.HEALTH] == 6,
            "first-edition Imprisoned Antaen is a 5 mana 10/6");
        Check(Cards.FromId("TOY_913t2").Cost == 1 && Cards.FromId("TOY_913t2")[GameTag.ATK] == 2 && Cards.FromId("TOY_913t2")[GameTag.HEALTH] == 2,
            "first-edition Battlefiend is a 1 mana 2/2");
        Check(Cards.FromId("TOY_400t5").Cost == 7 && Cards.FromId("TOY_400t5")[GameTag.ATK] == 6 && Cards.FromId("TOY_400t5")[GameTag.HEALTH] == 7,
            "first-edition Priestess of Fury is a 7 mana 6/7");
    }

    private static bool IsFromPool(Controller player) =>
        player.HandZone.All(c => c.Card.Id == Id || FirstEdition.Contains(c.Card.Id)
            || Fillers.Contains(c.Card.Id));   // 场景自己的占位随从不算「池外」

    // 非两端打出：战吼给一张。
    private static void BattlecryGrantsOne()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Fillers[0], Id, Fillers[1]);   // 希希集在中间（不在边缘，奇偶连击不发动）
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.BoardZone.Count(m => m.Card.Id == Id) == 1, "Ci'Cigi is on the board");
        Check(player.HandZone.Count == 3 && player.HandZone.Count(c => FirstEdition.Contains(c.Card.Id)) == 1,
            $"the Battlecry granted exactly one first-edition card: [{string.Join(", ", MechanicProof.Hand(player))}]");
        Check(IsFromPool(player), "nothing outside the pool entered the hand");
    }

    // 左端打出：流放成立，战吼加流放给两张。
    private static void OutcastGrantsASecond()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id, Fillers[0], Fillers[1], Fillers[2]);   // 希希集在最左
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.HandZone.Count(c => FirstEdition.Contains(c.Card.Id)) == 2,
            $"played from the left edge, two first-edition cards were granted: [{string.Join(", ", MechanicProof.Hand(player))}]");
        Check(IsFromPool(player), "nothing outside the pool entered the hand");
    }

    // 右端打出：流放成立，战吼加流放给两张（MechanicProof.Play 落左边的随从，希希集保持右端）。
    private static void RightEdgeGrantsTwo()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Fillers[0], Fillers[1], Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.HandZone.Count(c => FirstEdition.Contains(c.Card.Id)) == 2,
            $"played from the right edge, two first-edition cards were granted: [{string.Join(", ", MechanicProof.Hand(player))}]");
    }

    // 亡语给一张。
    private static void DeathrattleGrantsOne()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Fillers[0], Id, Fillers[1]);   // 希希集在中间（非边缘：只有战吼给一张）
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        int before = player.HandZone.Count;
        MechanicProof.Damage(game, player.BoardZone.First(m => m.Card.Id == Id), 4);
        Check(player.BoardZone.Count == 0, "Ci'Cigi died");
        Check(player.HandZone.Count == before + 1 && player.HandZone.Count(c => FirstEdition.Contains(c.Card.Id)) == 2,
            $"the Deathrattle granted one more first-edition card: [{string.Join(", ", MechanicProof.Hand(player))}]");
        Check(IsFromPool(player), "nothing outside the pool entered the hand");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("cicigi", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Ci'Cigi was played in the smoke games");
        Console.WriteLine("  Ci'Cigi was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
