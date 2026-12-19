using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

// 古尔丹之颅（TOY_401t，引擎文件 Sets/League/TOY_401t.cs）：5 费法术，初版印刷，
// 「Draw 3 cards. Outcast: Reduce their Cost by (3).」。
// 一张牌一组断言：卡表数值（5 费，初版；现代 6 费）、流放位打出：抽的三张（牌库顶定死的两张
// 2 费随从和一把 2 费武器）都变 0 费、非流放位打出：照价 2 费、注册表里没有费用附魔的行
// （构造定义，见引擎文件类注释）、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class TOY_401tProof
{
    private const string Id = "TOY_401t";
    private const string Discount = "BT_601e";   // 「Costs (3) less.」：构造的定义，注册表里没有

    [GroupProof("card-TOY_401t")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        OutcastDrawDiscountsThree();
        MiddleDrawKeepsPrices();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.SPELL && card.Cost == 5 && card.Class == CardClass.DEMONHUNTER
            && card.Rarity == Rarity.RARE && !card.Collectible && card[GameTag.OUTCAST] == 1,
            $"Skull of Gul'dan (first edition) is a 5 mana Outcast spell: {card.Cost} mana, outcast {card[GameTag.OUTCAST]}");
        // 费用附魔是构造的定义：tokens.txt 没列、facts 三份文件都没有行（引擎文件类注释的总账）。
        MechanicProof.Registered(Discount);   // 正规登记（2026-12-19）
    }

    // 牌库顶按顺序放 CS2_120、CS2_121、CS2_106（各 2 费）；流放位（最右）打出：三张都变 0 费。
    private static void OutcastDrawDiscountsThree()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, MechanicProof.Wisp, Id);
        LeagueCardsProof.PutOnTop(player, "CS2_106", "CS2_121", "CS2_120");
        Check(player.DeckZone.TopCard.Card.Id == "CS2_120", "the Crocolisk is on top of the deck");
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.HandZone.Count(c => c.Card.Id == "CS2_120" || c.Card.Id == "CS2_121" || c.Card.Id == "CS2_106") == 3,
            "the three cards were drawn");
        foreach (string drawn in new[] { "CS2_120", "CS2_121", "CS2_106" })
            Check(MechanicProof.InHand(player, drawn).Cost == 0,
                $"{drawn} was discounted to 0 by the Outcast: {MechanicProof.InHand(player, drawn).Cost}");
        Check(player.RemainingMana == 5, $"5 Mana was paid: {player.RemainingMana} left");
    }

    // 手牌中间（非流放位）打出：抽的三张照价 2 费。
    private static void MiddleDrawKeepsPrices()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, MechanicProof.Wisp, Id, MechanicProof.Raptor);
        LeagueCardsProof.PutOnTop(player, "CS2_106", "CS2_121", "CS2_120");
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        // CS2_106 炽炎战斧的现行表价是 3（2016 年从 2 削的）：引擎的 CS2_106 就是现行 3 费那张，
        // 「保持原价」按各自的现行表价断言。
        int[] printed = { 2, 2, 3 };
        for (int i = 0; i < 3; i++)
        {
            var held = MechanicProof.InHand(player, new[] { "CS2_120", "CS2_121", "CS2_106" }[i]);
            Check(held.Cost == printed[i],
                $"{new[] { "CS2_120", "CS2_121", "CS2_106" }[i]} kept its table cost {printed[i]}: {held.Cost}");
        }
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("skull-of-guldan-fe", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Skull of Gul'dan was played in the smoke games");
        Console.WriteLine("  Skull of Gul'dan was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
