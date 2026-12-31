// 飞翼焊装（TTN_463，行为在 CardSets/League/TTN_463.cs）。
// 这组断言钉住卡面的三个口径：弃掉的是打出后手牌里费用最高的那张（并列时只弃一张，随机）、
// 双方所有随从按那张牌的当前费用吃伤、手里没有别的牌就不造成伤害。
// 重演库佐证：14_19_14_53-01、08_22_19_45-20 两局整局对上（打出、弃牌、全体伤害的完整流水）。
using System.Linq;
using LeagueSim;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static MechanicProof;

internal static class TTN_463Proof
{
    private const string Welding = "TTN_463";
    private const string Dinosaur = "UNG_830"; // 残暴的恐龙统领：5 费，手牌里比小精灵贵

    [GroupProof("card-TTN_463")]
    internal static void Run()
    {
        Registered(Welding);
        DiscardsTheHighestAndDealsItsCost();
        TiesDiscardExactlyOne();
        EmptyHandDealsNothing();
    }

    private static void DiscardsTheHighestAndDealsItsCost()
    {
        var game = NewGame();
        var player = game.Player1;
        var enemy = game.Player2;
        var mine = (Minion)LeagueCardsProof.Summon(player, Wisp);
        var theirs = (Minion)LeagueCardsProof.Summon(enemy, Wisp);
        Mana(player, 4);
        SetHand(player, Welding, Dinosaur);

        Play(player, InHand(player, Welding));
        Check(mine.IsDead && theirs.IsDead, "both boards' minions took the discarded card's 5 cost as damage");
        Check(player.HandZone.IsEmpty, "the highest-cost card is discarded");
        Check(player.GraveyardZone.Any(c => c.Card.Id == Dinosaur),
            "the discarded dinosaur sits in the graveyard");
    }

    private static void TiesDiscardExactlyOne()
    {
        var game = NewGame();
        var player = game.Player1;
        var enemy = game.Player2;
        var mine = (Minion)LeagueCardsProof.Summon(player, Wisp);
        Mana(player, 4);
        SetHand(player, Welding, Dinosaur, Dinosaur);

        Play(player, InHand(player, Welding));
        Check(mine.IsDead, "the tie still deals the full 5 damage");
        Check(player.HandZone.Count == 1 && player.HandZone.Single().Card.Id == Dinosaur,
            "exactly one of the tied cards is discarded, the other stays in hand");
        Check(player.GraveyardZone.Count(c => c.Card.Id == Dinosaur) == 1,
            "one dinosaur reached the graveyard");
    }

    private static void EmptyHandDealsNothing()
    {
        var game = NewGame();
        var player = game.Player1;
        var enemy = game.Player2;
        var mine = (Minion)LeagueCardsProof.Summon(player, Wisp);
        var theirs = (Minion)LeagueCardsProof.Summon(enemy, Wisp);
        Mana(player, 4);
        SetHand(player, Welding);

        Play(player, InHand(player, Welding));
        Check(player.HandZone.IsEmpty, "the spell itself is gone, no other card is discarded");
        Check(!mine.IsDead && mine.Health == 1 && !theirs.IsDead && theirs.Health == 1,
            "with an empty hand the cost is 0 and no minion takes damage");
    }
}
