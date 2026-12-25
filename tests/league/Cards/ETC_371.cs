using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

// 因扎（ETC_371，引擎文件 Sets/League/ETC_371.cs）的逐卡证明：卡表数值、卡面文本、
// 持续附魔不在注册表（运行时构造）、打过载牌本局减 1 费（手上原价的过载牌立刻降价、
// 打出去按减过的价付钱）、非过载牌不降、换回合仍然有效（本局口径）、末尾一行冒烟局。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class InzahProof
{
    private const string Id = "ETC_371";
    private const string Enchant = "ETC_371e1";
    private const string TotemGolem = "AT_052";     // 2 费随从，过载 1
    private const string Fireball = "CS2_029";      // 4 费法术，不过载

    [GroupProof("card-ETC_371")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        OverloadCardsCostOneLessForTheRestOfTheGame();
        OnlyOverloadCardsAreDiscounted();
        TheDiscountSurvivesTurnChanges();
        Smoke();
    }

    // 卡表行（facts/league/wild.json）的真实数值——生成器预填，不许手抄。
    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 5 && card[GameTag.ATK] == 5 && card[GameTag.HEALTH] == 5
            && card.Class == CardClass.SHAMAN && card.Rarity == Rarity.LEGENDARY,
            $"Inzah is a 5 mana {card[GameTag.ATK]}/{card[GameTag.HEALTH]} {card.Class} legendary: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        string text = System.Text.RegularExpressions.Regex.Replace(
            card.Text.Replace("[x]", "").Replace("<b>", "").Replace("</b>", "").Replace("\n", " "), @"\s+", " ");
        Check(text.Contains("Battlecry: For the rest of the game, your Overload cards cost (1) less."), $"its text: {text}");
        Check(Cards.FromId(Enchant) != null,
            "the playerbound enchantment ETC_371e1 has a league row (facts definition; its behaviour lives in the main card's runtime construction)");
    }

    // 打出因扎：手上的图腾魔像 2→1、打出去付 1；火球 4 费不降。
    private static void OverloadCardsCostOneLessForTheRestOfTheGame()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id, TotemGolem);
        var golem = MechanicProof.InHand(player, TotemGolem);
        Check(golem.Cost == 2, "Totem Golem costs 2 before Inzah");
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(golem.Cost == 1, $"the overload card in hand is discounted at once: {golem.Cost}");
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, TotemGolem));
        Check(player.RemainingMana == 9, $"it was paid at the discounted price: {player.RemainingMana} left");
    }

    // 非过载牌不降：火球还是 4 费。
    private static void OnlyOverloadCardsAreDiscounted()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id, Fireball);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(MechanicProof.InHand(player, Fireball).Cost == 4,
            $"a non-overload card keeps its price: {MechanicProof.InHand(player, Fireball).Cost}");
    }

    // 本局口径：换过回合再上手一张过载牌，还是减 1 费。
    private static void TheDiscountSurvivesTurnChanges()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(game.Player2);
        MechanicProof.SetHand(player, TotemGolem);
        game.AuraUpdate();   // SetHand 直调 AddHand 不走任务循环；真对局里进手后在同一任务结算末 flush（AuraUpdate），这里补同一步
        Check(MechanicProof.InHand(player, TotemGolem).Cost == 1,
            $"the next turn's overload cards are discounted too: {MechanicProof.InHand(player, TotemGolem).Cost}");
    }

    // 冒烟：他在贪心对局里打完一整局。
    private static void Smoke()
    {
        var run = MechanicProof.Smoke("inzah", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Inzah was played in the smoke games");
        Console.WriteLine($"  Inzah was played {run.Played.GetValueOrDefault(Id)} times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
