// 恩佐斯，梦境之末（BE_017，行为在 CardSets/BE/NzothDreamsEnd.cs，激活与可用性在 Actions/OldGodRules.cs）。
// 这组断言钉住重演库对上过的四个口径：召唤技能把发现牌落在本体右侧一格（11_08_46_21-06 第 43 行，
// CATA_723 落在本体旁；16_19_43_12-28 整局对上、恩佐斯 16 次激活）、手牌费用按已召唤的亡语随从数递减
// （11_08_46_21-06 手牌费用 14→13）、操纵把友方亡语随从的亡语触发两次（25_18_57_05-01 第 34→35 行，
// 假面狂欢者的亡语两次各落一只牌库随从的 2/2 复制）、满场时不开召唤而大军照开。
using System.Linq;
using LeagueSim;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.PlayerTasks;
using static MechanicProof;

internal static class BE_017Proof
{
    private const string Nzoth = "BE_017";
    private const string Dinosaur = "UNG_830"; // 残暴的恐龙统领：5 费 5/5 亡语

    // 本体是 Sets/BE 的 StandardCard 登记（不在 LeagueVersions 里），不跑 Registered 的次数断言。
    [GroupProof("card-BE_017")]
    internal static void Run()
    {
        CallSummonsBesideTheBody();
        CostFollowsDeathrattleSummons();
        MasteryTriggersDeathrattleTwice();
        FullBoardClosesTheCall();
    }

    // 恩佐斯的召唤（t3）：发现并召唤一个 5 费以上亡语随从，落位在本体右侧一格，不是场尾。
    private static void CallSummonsBesideTheBody()
    {
        var game = NewGame();
        var player = game.Player1;
        var nzoth = LeagueCardsProof.Summon(player, Nzoth);

        Check(game.Process(new ActivateOldGodTask(player, nzoth)), "the activation processes");
        AnswerChoice(game, player, "BE_017t3", "the ability pick");
        var picked = Answer(game, player); // 召唤技能自己的发现，答第一张就够

        var board = player.BoardZone;
        Check(board.Count == 2, $"the discovered minion joined the body: {board.Count}");
        Check(board[0].Card.Id == Nzoth && board[1].Card.Id == picked.Card.Id,
            "the summon landed on the body's right, not at the board's end: "
            + string.Join(", ", board.Select(m => m.Card.Id)));
        Check(game.IdEntityDic[nzoth.Id].ZonePosition == 0, "the body kept its slot");
    }

    // 卡面「每召唤过一个亡语随从，费用便减少（1）点」：只有亡语随从的进场计数，非亡语不计数。
    private static void CostFollowsDeathrattleSummons()
    {
        var game = NewGame();
        var player = game.Player1;
        SetHand(player, Nzoth);
        Check(InHand(player, Nzoth).Cost == 15, $"with no deathrattle summons the card shows its base 15: {InHand(player, Nzoth).Cost}");

        Mana(player, 5);
        SetHand(player, Dinosaur, Nzoth);
        Play(player, InHand(player, Dinosaur));
        Check(InHand(player, Nzoth).Cost == 14, $"one deathrattle summon reduces to 14: {InHand(player, Nzoth).Cost}");

        SetHand(player, Wisp, Nzoth);
        Play(player, InHand(player, Wisp));
        Check(InHand(player, Nzoth).Cost == 14, $"a non-deathrattle summon does not count: {InHand(player, Nzoth).Cost}");
    }

    // 恩佐斯的操纵（t4）：触发另一个友方亡语随从的亡语，触发两次。真局里这两次各落了一只牌库随从的 2/2 复制。
    private static void MasteryTriggersDeathrattleTwice()
    {
        var game = NewGame();
        var player = game.Player1;
        LeagueCardsProof.Summon(player, "REV_015"); // 假面狂欢者：亡语召唤牌库另一随从的 2/2 复制；牌库全是小精灵
        var nzoth = LeagueCardsProof.Summon(player, Nzoth);

        Check(game.Process(new ActivateOldGodTask(player, nzoth)), "the activation processes");
        AnswerChoice(game, player, "BE_017t4", "the ability pick");
        Answer(game, player); // 目标选择：场上唯一的亡语友方随从

        var board = player.BoardZone;
        var copies = board.Where(m => m.Card.Id == Wisp).ToList();
        Check(board.Count == 4, $"two triggers each dropped a deck copy: {board.Count}");
        Check(copies.Count == 2 && copies.All(c => c.AttackDamage == 2 && c.Health == 2),
            "the two triggered copies are 2/2 (the Masked Reveler's transform): "
            + string.Join(", ", copies.Select(c => c.AttackDamage + "/" + c.Health)));
    }

    // 满场时召唤（t3）不开（落位无空位），大军（t5）照开，操纵（t4）因没有亡语友方随从也不开。
    private static void FullBoardClosesTheCall()
    {
        var game = NewGame();
        var player = game.Player1;
        for (int i = 0; i < 6; i++) LeagueCardsProof.Summon(player, Wisp);
        var nzoth = LeagueCardsProof.Summon(player, Nzoth);

        Check(game.Process(new ActivateOldGodTask(player, nzoth)), "the activation processes");
        var pending = game.GetPendingDecisions().SingleOrDefault(d => d.Kind != DecisionKind.Options);
        Check(pending != null, "a choice is pending");
        var offers = pending.Options.Select(o => game.IdEntityDic[o.EntityId].Card.Id).ToArray();
        Check(!offers.Contains("BE_017t3") && offers.Contains("BE_017t5") && !offers.Contains("BE_017t4"),
            "a full board closes the Call and the Mastery but keeps the Army: " + string.Join(", ", offers));
    }

    private static void AnswerChoice(Game game, Controller player, string cardId, string what)
    {
        var pending = game.GetPendingDecisions().SingleOrDefault(d => d.Kind != DecisionKind.Options);
        Check(pending != null, what + ": a choice is pending");
        int pick = pending.Options.Select(o => o.EntityId).First(id => game.IdEntityDic[id].Card.Id == cardId);
        Check(game.TryAnswer(new DecisionAnswer(pending.Id, player.Id, new[] { pick }), out string error),
            what + ": answered with " + cardId + ": " + error);
    }
}
