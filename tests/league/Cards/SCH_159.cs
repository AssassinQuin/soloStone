using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 裂心者伊露希亚（SCH_159，引擎文件 Sets/League/SCH_159.cs）的逐卡证明：卡表数值、卡面文本、
// 替换手牌（复本进手、原手收起、对手手牌不动）、回合结束换回（原手按原序回来、复本离开对局）、
// 复本打出就归我（换回时场上还在、手里没有）、对手空手时自己空手、末尾一行冒烟局。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class MindrenderIlluciaProof
{
    private const string Id = "SCH_159";
    private const string Fireball = "CS2_029";    // 4 费法术
    private const string Frostbolt = "CS2_024";   // 2 费法术

    [GroupProof("card-SCH_159")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        ReplacesHandWithCopiesOfOpponents();
        HandsComeBackAtEndOfTurn();
        APlayedCopyStaysMine();
        EmptyOpponentHandLeavesMeEmpty();
        Smoke();
    }

    // 卡表行（facts/league/wild.json）的真实数值——生成器预填，不许手抄。
    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 3 && card[GameTag.ATK] == 1 && card[GameTag.HEALTH] == 3
            && card.Class == CardClass.PRIEST && card.Rarity == Rarity.LEGENDARY,
            $"Mindrender Illucia is a 3 mana {card[GameTag.ATK]}/{card[GameTag.HEALTH]} {card.Class} legendary: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        string text = System.Text.RegularExpressions.Regex.Replace(
            card.Text.Replace("[x]", "").Replace("<b>", "").Replace("</b>", "").Replace("\n", " "), @"\s+", " ");
        Check(text.Contains("Battlecry: Replace your hand with a copy of your opponent's until end of turn."), $"its text: {text}");
    }

    // 打出伊露希亚：手牌变成对手手牌从左到右的复制；对手手牌原样不动。
    private static void ReplacesHandWithCopiesOfOpponents()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        MechanicProof.SetHand(player, Id, MechanicProof.Wisp);
        MechanicProof.SetHand(foe, Fireball, Frostbolt);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(MechanicProof.Hand(player).SequenceEqual(new[] { Fireball, Frostbolt }),
            $"her hand is a copy of the opponent's, left to right: {string.Join(", ", MechanicProof.Hand(player))}");
        Check(MechanicProof.Hand(foe).SequenceEqual(new[] { Fireball, Frostbolt }),
            "the opponent keeps their own hand");
        var borrowed = player.HandZone[0];
        Check(borrowed.Controller == player && borrowed.Card.Id == Fireball,
            "the copy is a new entity under my control");
    }

    // 回合结束换回：原手牌按原顺序回到手上（伊露希亚本体不在手），复本离开对局（REMOVEDFROMGAME，不在墓地）。
    private static void HandsComeBackAtEndOfTurn()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        MechanicProof.SetHand(player, Id, MechanicProof.Wisp, Fireball);
        MechanicProof.SetHand(foe, Frostbolt);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(MechanicProof.Hand(player).Single() == Frostbolt, "she borrows the lone opponent card");
        int copyId = player.HandZone.Single().Id;
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(foe);
        // 对手回合结束、我方回合开始正常抽一张（全小精灵牌表的顶张）——换回的原手按原序占前两位。
        Check(MechanicProof.Hand(player).Take(2).SequenceEqual(new[] { MechanicProof.Wisp, Fireball })
            && MechanicProof.Hand(player).Length == 3,
            $"her original hand is back in its original order (plus the turn-start draw): {string.Join(", ", MechanicProof.Hand(player))}");
        Check(game.IdEntityDic[copyId][GameTag.ZONE] == (int)Zone.REMOVEDFROMGAME,
            "the spent copy left the game: tagged REMOVEDFROMGAME");
        Check(!player.GraveyardZone.Any(p => p.Id == copyId), "the spent copy is not in the graveyard");
    }

    // 复本打出去就是我的：借来的小精灵上场，换回时它还在场上，手里没有它。
    private static void APlayedCopyStaysMine()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        MechanicProof.SetHand(player, Id);
        MechanicProof.SetHand(foe, MechanicProof.Wisp);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        MechanicProof.Mana(player, 10);
        var copy = player.HandZone.Single();
        Check(copy.Card.Id == MechanicProof.Wisp, "she borrowed the wisp copy");
        MechanicProof.Play(player, copy);
        Check(player.BoardZone.Any(m => m.Card.Id == MechanicProof.Wisp), "the played copy is on my board");
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(foe);
        Check(player.BoardZone.Any(m => m.Card.Id == MechanicProof.Wisp),
            "the played copy stays mine through the swap-back");
        Check(MechanicProof.Hand(player).Length == 1,
            "her original hand was empty, so nothing returns; the hand holds only the turn-start draw");
    }

    // 对手空手：自己空手到回合结束。
    private static void EmptyOpponentHandLeavesMeEmpty()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        MechanicProof.SetHand(player, Id, MechanicProof.Wisp);
        MechanicProof.SetHand(foe);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.HandZone.IsEmpty, "the opponent has no cards: her hand is empty");
        MechanicProof.EndTurn(player);
        Check(MechanicProof.Hand(player).SequenceEqual(new[] { MechanicProof.Wisp }),
            "her original hand is back after the turn");
    }

    // 冒烟：她在贪心对局里打完一整局。
    private static void Smoke()
    {
        var run = MechanicProof.Smoke("illucia", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Mindrender Illucia was played in the smoke games");
        Console.WriteLine($"  Mindrender Illucia was played {run.Played.GetValueOrDefault(Id)} times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
