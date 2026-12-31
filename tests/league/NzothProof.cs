using System.Linq;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 恩佐斯，梦境之末（BE_017）的召唤落位与满场时的技能选择。
internal static class NzothProof
{
    private const string Nzoth = "BE_017", Call = "BE_017t3";

    [GroupProof("nzoth")]
    internal static void Run()
    {
        CallSummonsBesideTheBody();
        FullBoardLimitsCallOnly();
        Console.WriteLine("PASS nzoth: the Call branch summons the discovered deathrattle minion right beside N'Zoth, not at the tail");
    }

    private static void FullBoardLimitsCallOnly()
    {
        var game = LeagueCardsProof.NewGame(true, Nzoth);
        var me = game.Player1;
        var body = LeagueCardsProof.Summon(game, Nzoth);
        while (!me.BoardZone.IsFull) LeagueCardsProof.Summon(game, MechanicProof.Wisp);
        var activate = MechanicProof.Find(me, PlayerTaskType.ACTIVATE_OLD_GOD, body);
        Check(activate != null && game.Process(activate), "other abilities remain usable on a full board");
        var ids = me.Choice.Choices.Select(id => game.IdEntityDic[id].Card.Id).ToArray();
        Check(!ids.Contains(Call) && ids.Contains("BE_017t5") && ids.Contains("BE_017t6"),
            "a full board blocks Call but allows Army and Domain");
        MechanicProof.Answer(game, me, option => option.Card.Id == "BE_017t5");
        Check(me.BoardZone.IsFull && me.Choice == null, "Army can resolve without a free slot");
    }

    // 恩佐斯的召唤把新随从放在本体右侧，石拳食人魔被挤到场尾。
    private static void CallSummonsBesideTheBody()
    {
        var game = LeagueCardsProof.NewGame(true, Nzoth);
        var me = game.Player1;
        LeagueCardsProof.Summon(game, MechanicProof.Wisp);    // 槽 0
        Minion nzoth = LeagueCardsProof.Summon(game, Nzoth);  // 槽 1
        LeagueCardsProof.Summon(game, MechanicProof.Ogre);    // 槽 2
        Check(nzoth.ZonePosition == 1, "N'Zoth sits on board at the second slot");

        PlayerTask activate = MechanicProof.Find(me, PlayerTaskType.ACTIVATE_OLD_GOD, nzoth);
        Check(activate != null && game.Process(activate), "activating the Old God is accepted");
        IPlayable call = MechanicProof.Answer(game, me, option => option.Card.Id == Call);
        Check(call != null, "the Call branch (BE_017t3) is among the abilities offered");
        IPlayable picked = MechanicProof.Answer(game, me);
        Check(picked != null, "the Call's discover is pending and answered");

        var board = me.BoardZone;
        var ids = board.Slots.Select(m => m.Card.Id).ToArray();
        Check(board.Count == 4, $"the discovered minion joined the board: {string.Join(", ", ids)}");
        Check(ids[2] == picked.Card.Id, $"the summon sits right beside N'Zoth (slot 2), not at the tail: {string.Join(", ", ids)}");
        Check(ids[3] == MechanicProof.Ogre, "the Ogre was pushed to the tail");
        Check(game.IdEntityDic[nzoth.Id].ZonePosition == 1, "N'Zoth keeps his slot");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
