using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client.Sets.League;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 栽赃者（MAW_005，引擎文件 Sets/League/MAW_005.cs）：3 费 3/3 的萨满稀有随从，「战吼：将3张栽赃牌洗入你
// 对手的牌库。当抽到栽赃牌时，使其过载（2）。」一组断言：卡表数值、战吼洗 3 张进对手牌库、抽到时施放并
// 过载（2）、下回合锁 2 个水晶、三张连抽过载叠到 6、冒烟。
// 衍生物 MAW_005t 的行还没进 tokens.txt：proof 里的 MAW_005t 断言要等行生成、LeagueCards 登记后才通过。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class FramesterProof
{
    private const string Id = "MAW_005", Framed = "MAW_005t";

    [GroupProof("card-MAW_005")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        ShufflesThreeIntoTheOpponentDeck();
        DrawnCastOverloadsTheDrawer();
        TheOverloadLocksNextTurnsCrystals();
        ThreeDrawsStackToSix();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 3 && card[GameTag.ATK] == 3 && card[GameTag.HEALTH] == 3
            && card.Class == CardClass.SHAMAN && card.Rarity == Rarity.RARE && card[GameTag.BATTLECRY] == 1,
            $"Framester is a 3 mana 3/3 Shaman rare with a battlecry: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        string text = System.Text.RegularExpressions.Regex.Replace(card.Text.Replace("[x]", "").Replace("<b>", "").Replace("</b>", ""), @"\s+", " ");
        Check(text.Contains("Shuffle 3 'Framed'") && text.Contains("Overload for (2)"), $"his text: {text}");
        var framed = Cards.FromId(Framed);
        Check(framed.Type == CardType.SPELL && framed.Cost == 0 && framed.Class == CardClass.SHAMAN
            && framed[GameTag.OVERLOAD] == 2 && framed[GameTag.CASTSWHENDRAWN] == 1 && framed.Implemented,
            $"Framed is a 0 mana Shaman spell, Casts When Drawn, Overload (2), with behaviour: cost {framed.Cost}, overload {framed[GameTag.OVERLOAD]}, drawn {framed[GameTag.CASTSWHENDRAWN]}");
        string framedText = System.Text.RegularExpressions.Regex.Replace(framed.Text.Replace("[x]", "").Replace("<b>", "").Replace("</b>", ""), @"\s+", " ");
        Check(framedText.Contains("Casts When Drawn") && framedText.Contains("Overload"), $"its text: {framedText}");
    }

    // 战吼把恰好 3 张栽赃洗进对手牌库，我方牌库一张都没有。
    private static void ShufflesThreeIntoTheOpponentDeck()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        int foeDeckBefore = foe.DeckZone.Count;
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(foe.DeckZone.Count(m => m.Card.Id == Framed) == 3,
            $"exactly three Framed cards are shuffled into the opponent's deck: {foe.DeckZone.Count(m => m.Card.Id == Framed)}");
        Check(foe.DeckZone.Count == foeDeckBefore + 3, "the foe's deck grew by exactly 3");
        Check(player.DeckZone.All(p => p.Card.Id != Framed), "my deck holds no Framed");
    }

    // 对手抽到一张：抽到时施放，过载（2）记在抽牌人身上，法术进墓地（不在手牌），英雄不掉血。
    private static void DrawnCastOverloadsTheDrawer()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        int foeHandBefore = foe.HandZone.Count;
        var framed = foe.DeckZone.First(m => m.Card.Id == Framed);
        Generic.Draw(foe, foe.DeckZone.ToList().IndexOf(framed));
        Check(foe.OverloadOwed == 2, $"drawing a Framed overloads the drawer for (2): owed {foe.OverloadOwed}");
        Check(foe.HandZone.Count == foeHandBefore && foe.HandZone.All(p => p.Card.Id != Framed),
            "the cast Framed is not in the drawer's hand");
        Check(foe.GraveyardZone.Any(p => p.Card.Id == Framed), "the cast Framed went to the graveyard");
        Check(foe.Hero.Damage == 0, "the Framed cast itself deals no damage");
        Check(player.OverloadOwed == 0, "my overload is untouched");
    }

    // 回合结束：欠的过载变成下回合锁住的 2 个水晶。
    private static void TheOverloadLocksNextTurnsCrystals()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var framed = foe.DeckZone.First(m => m.Card.Id == Framed);
        Generic.Draw(foe, foe.DeckZone.ToList().IndexOf(framed));
        Check(foe.OverloadOwed == 2, "Overload (2) is owed for the drawer's next turn");
        MechanicProof.EndTurn(player);
        Check(foe.OverloadLocked == 2 && foe.OverloadOwed == 0, "next turn two crystals are locked for the drawer");
        MechanicProof.EndTurn(foe);
    }

    // 三张连抽：过载叠到 6。
    private static void ThreeDrawsStackToSix()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        for (int i = 0; i < 3; i++)
        {
            var framed = foe.DeckZone.First(m => m.Card.Id == Framed);
            Generic.Draw(foe, foe.DeckZone.ToList().IndexOf(framed));
        }
        Check(foe.OverloadOwed == 6, $"three drawn Framed cards owe 6 Overload: {foe.OverloadOwed}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("framester", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Framester was played in the smoke games");
        Console.WriteLine($"  Framester was played {run.Played.GetValueOrDefault(Id)} times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
