// 恩佐斯，梦境之末（BE_017，引擎文件 Sets/BE/NzothDreamsEnd.cs，OldGodRules 挂钩）：
// 召唤分支 beside 落位、满场时的技能选择、操纵分支的亡语召唤落亡语主右侧。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class NzothProof
{
    private const string Nzoth = "BE_017", Call = "BE_017t3", Mastery = "BE_017t4", Holder = "FP1_002", Token = "FP1_002t";

    [GroupProof("nzoth")]
    internal static void Run()
    {
        CallSummonsBesideTheBody();
        MasterySummonsBesideTheHolder();
        MasterySummonsBesideTheHolder(withLocation: true);
        FullBoardLimitsCallOnly();
        SwapUsedMaskBetweenCopies();
        Console.WriteLine("PASS nzoth: the Call branch summons the discovered deathrattle minion right beside N'Zoth, not at the tail,"
            + " and the Mastery branch's deathrattle summons land right beside the targeted holder");
    }

    // 重演认回的掩码校正（OldGodRules.SwapUsedMask）：同卡复制体在记录里不可分辨，认回时掩码可能
    // 配错格——分支在这只身上已用、在同卡兄弟身上未用时交换两只掩码，让记录的分支可答。
    private static void SwapUsedMaskBetweenCopies()
    {
        var used = (SabberStoneCore.Enums.GameTag)32700;  // OldGodRules 的已用掩码（私有常量，按数值取）
        var game = LeagueCardsProof.NewGame(true, Nzoth);
        var me = game.Player1;
        LeagueCardsProof.Summon(game, MechanicProof.Wisp);       // 槽 0
        Minion a = LeagueCardsProof.Summon(game, Nzoth);         // 槽 1：掩码记 t6 已用（第 2 位）
        Minion b = LeagueCardsProof.Summon(game, Nzoth);         // 槽 2：掩码记 t3 已用（第 0 位）
        a[used] = 4;
        b[used] = 1;

        Check(!OldGodRules.SwapUsedMask(a, "BE_017t3"), "a branch this body has not used is not a swap case");
        Check(OldGodRules.SwapUsedMask(a, "BE_017t6"), "a used branch offered by a same-card sibling swaps the masks");
        Check(a[used] == 1 && b[used] == 4, $"the masks exchanged whole: a={a[used]}, b={b[used]}");

        PlayerTask activate = MechanicProof.Find(me, PlayerTaskType.ACTIVATE_OLD_GOD, a);
        Check(activate != null && game.Process(activate), "activating the first copy is accepted after the swap");
        IPlayable domain = MechanicProof.Answer(game, me, option => option.Card.Id == "BE_017t6");
        Check(domain != null, "the Domain branch (BE_017t6) is now among the first copy's offers");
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

    // 操纵激活的亡语召唤落在亡语主右侧一格（不是任务自带的落位）：实机 game-2026_12_30_18_59_51-03 第 180 步，
    // TIME_872 落在被操纵的 TTN_700 右侧；鬼灵爬行者的亡语衍生物要全部贴在爬行者右侧，本体与恩佐斯都不挪格。
    private static void MasterySummonsBesideTheHolder(bool withLocation = false)
    {
        var game = LeagueCardsProof.NewGame(true, Nzoth);
        var me = game.Player1;
        // 地标占物理格，随从枚举不含它。两种布局的亡语主都在同一个物理格。
        if (withLocation) me.BoardZone.Add((BoardObject)Entity.FromCard(me, Cards.FromId("VAC_522")));
        else LeagueCardsProof.Summon(game, MechanicProof.Wisp);
        Minion nzoth = LeagueCardsProof.Summon(game, Nzoth);    // 槽 1
        Minion holder = LeagueCardsProof.Summon(game, Holder);  // 槽 2：鬼灵爬行者，亡语两只 1/1 幽灵狼
        Check(holder.HasDeathrattle, "the mastery target carries a deathrattle");

        PlayerTask activate = MechanicProof.Find(me, PlayerTaskType.ACTIVATE_OLD_GOD, nzoth);
        Check(activate != null && game.Process(activate), "activating the Old God is accepted");
        IPlayable ability = MechanicProof.Answer(game, me, option => option.Card.Id == Mastery);
        Check(ability != null, "the Mastery branch (BE_017t4) is among the abilities offered");
        IPlayable aimed = MechanicProof.Answer(game, me, option => option.Card.Id == Holder);
        Check(aimed != null, "the Mastery's target pick is pending and answered");

        var ids = me.BoardZone.Slots.Select(m => m.Card.Id).ToArray();
        Check(me.BoardZone.SlotCount == 7 && me.BoardZone.Count == (withLocation ? 6 : 7),
            $"both activations summoned their tokens: {string.Join(", ", ids)}");
        Check(me.BoardZone.Slots.Select((m, i) => m.ZonePosition == i).All(ok => ok), "physical positions agree");
        Check(ids[2] == Holder, $"the holder keeps his slot: {string.Join(", ", ids)}");
        Check(ids.Take(2).SequenceEqual(new[] { withLocation ? "VAC_522" : MechanicProof.Wisp, Nzoth }), "initial slots stay intact");
        Check(ids.Skip(3).All(id => id == Token),
            $"the deathrattle tokens sit right beside the holder (slots 4-7), not at the task's own landing: {string.Join(", ", ids)}");
        Check(game.IdEntityDic[nzoth.Id].ZonePosition == 1, "N'Zoth keeps his slot");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
