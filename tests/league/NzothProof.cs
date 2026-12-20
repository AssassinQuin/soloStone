using System.Linq;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 恩佐斯，梦境之末（BE_017，引擎文件 Sets/BE/NzothDreamsEnd.cs）：「唤梦」分支（BE_017t3，Call）把发现的
// 亡语随从召唤在恩佐斯身旁的右侧一格，不落场尾（零售；重演库两局独立复现——16_19_43_12-28 第 28 步、
// 14_19_14_53-17 第 29 步的盘面：恩佐斯在格 N、被召唤的随从在 N+1）。C'ThunRules 的狂热者夹位是同一家族
// 的 beside 路，克苏恩的 proof 在 CthunProof。激活与作答的口径沿用 AnsweredChoicesProof。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class NzothProof
{
    private const string Nzoth = "BE_017", Call = "BE_017t3";

    [GroupProof("nzoth")]
    internal static void Run()
    {
        CallSummonsBesideTheBody();
        Console.WriteLine("PASS nzoth: the Call branch summons the discovered deathrattle minion right beside N'Zoth, not at the tail");
    }

    // 场面 [小精灵, 恩佐斯, 石拳食人魔]：唤梦召出的随从落在恩佐斯右侧（槽 2），石拳食人魔被挤到场尾。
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
