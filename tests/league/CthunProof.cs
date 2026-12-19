using System;
using System.Linq;
using LeagueSim;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;

// 克苏恩（Old God）机制证明：BE_013 克苏恩，帝国之眼的外部技能分支。
// 2026-12-19 的重演库诊断（game-2026_12_16_19_43_12-27 第 22 步）：BE_013t4「召唤两个 2/2 嘲讽狂热者」
// 在实机里两个狂热者夹住本体（盘面 [.., 狂热者, 本体, 狂热者, ..]，本体右移一位），引擎原来把两个都排在
// 本体右边。CthunRules 的 t4 分支照记录修了落位；这里钉住 ×1 倍率（ExternalAbility 这条路，multiplier
// 缺省）下夹住的形状。×3（四技能全触发后的翻倍）走 OnBoardRecipe 的另一条支路（SummonBlock 循环，
// position + i*2），两条支路同布局但代码不同——那条还没有断言盖着（2026-12-19 评审 [P3]），真实用例
// 要先把四技能都触发一遍（Ledger 凑满 15），记在 tracker 的 E 清单里。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class CthunProof
{
    [GroupProof("cthun")]
    internal static void Run()
    {
        FanaticsFlankTheBody();
        FanaticsFlankAtQuadrupled();
        Console.WriteLine("PASS cthun: the t4 Fanatics flank the body (first at the body's own slot, second on its new right),"
            + " and the quadrupled 6/9 Fanatics flank it too after the four external uses fill the shared ledger");
    }

    private static void FanaticsFlankTheBody()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        LeagueCardsProof.Summon(player, MechanicProof.Wisp);                 // 槽 1
        var cthun = LeagueCardsProof.Summon(player, "BE_013");               // 槽 2
        Check(cthun != null && cthun.ZonePosition == 1, "C'Thun sits on board at the second slot");

        CthunRules.ExternalAbility("client/BE_013/proof").Process(game, player, cthun, null);
        var pending = game.GetPendingDecisions().SingleOrDefault(d => d.Kind != DecisionKind.Options);
        Check(pending != null, "the ability opens its choice among the four C'Thun abilities");
        int pick = pending.Options.Select(o => o.EntityId)
            .First(id => game.IdEntityDic[id].Card.Id == "BE_013t4");
        Check(game.TryAnswer(new DecisionAnswer(pending.Id, pending.ControllerId, new[] { pick }), out string error),
            "answering the choice with the t4 Fanatics succeeds: " + error);

        var board = player.BoardZone;
        Check(board.Count == 4, $"two Fanatics joined the two board members: {board.Count}");
        var ids = board.Slots.Select(m => m.Card.Id).ToArray();
        Check(ids.SequenceEqual(new[] { MechanicProof.Wisp, "BE_013t5", "BE_013", "BE_013t5" }),
            "the Fanatics flank the body (first took the body's slot, the body shifted right): " + string.Join(", ", ids));
        Check(game.IdEntityDic[cthun.Id].ZonePosition == 2, "the body moved one slot to the right");
    }

    // ×3 倍率（四技能全触发后的翻四倍）：账本（Ledger）是同管线共享的——先用别只古神形态的四次外部
    // 技能把四个位凑满（t1、t2、t4、t3 各一次；glare 的选目标用场上那只对方诱饵答），再走
    // ActivateOldGodTask 激活克苏恩之眼（OnBoardRecipe 那条路才算 Number3），它的 t4 召出两只 6/9，
    // 同样夹住本体。外部 t4 那次的两只 2/2 留在场上（倍率 1），与 6/9 一起都在账上。
    private static void FanaticsFlankAtQuadrupled()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var bait = LeagueCardsProof.Summon(game.Player2, MechanicProof.Wisp);   // glare 的选目标用
        var cthun = LeagueCardsProof.Summon(player, "BE_013");
        string[] order = { "BE_013t1", "BE_013t2", "BE_013t4", "BE_013t3" };
        for (int i = 0; i < 4; i++)
        {
            CthunRules.ExternalAbility("client/BE_013/quad" + i).Process(game, player, cthun, null);
            AnswerCthunChoice(game, player, order[i], $"progress use {i + 1}");
            // glare（t3）答完分支还挂着选目标：把目标用那只诱饵答掉。
            AnswerFirstPending(game, player, $"glare target {i + 1}");
        }
        Check(CthunRules.Progress(player) == 15, "the four external uses filled the shared ledger: " + CthunRules.Progress(player));

        Check(game.Process(new SabberStoneCore.Tasks.PlayerTasks.ActivateOldGodTask(player, cthun)),
            "the Old-God activation processes");
        AnswerCthunChoice(game, player, "BE_013t4", "the activation");

        var board = player.BoardZone;
        var big = board.Slots.Where(m => m.Card.Id == "BE_013t5")
            .Cast<SabberStoneCore.Model.Entities.Minion>().Where(f => f.AttackDamage == 6).ToList();
        Check(big.Count == 2, $"two 6/9 Fanatics summoned by the quadrupled activation: {big.Count}");
        Check(big.All(f => f.AttackDamage == 6 && f.BaseHealth == 9),
            "the activation's Fanatics are 6/9: " + string.Join(", ", big.Select(f => f.AttackDamage + "/" + f.BaseHealth)));
        int bodyPos = game.IdEntityDic[cthun.Id].ZonePosition;
        var ids = board.Slots.Select(m => m.Card.Id).ToArray();
        Check(ids[bodyPos] == "BE_013" && ids[bodyPos - 1] == "BE_013t5" && ids[bodyPos + 1] == "BE_013t5",
            "the 6/9 Fanatics flank the body: " + string.Join(", ", ids));
    }

    private static void AnswerCthunChoice(Game game, Controller player, string cardId, string what)
    {
        var pending = game.GetPendingDecisions().SingleOrDefault(d => d.Kind != DecisionKind.Options);
        Check(pending != null, $"{what}: a choice is pending");
        int pick = pending.Options.Select(o => o.EntityId).First(id => game.IdEntityDic[id].Card.Id == cardId);
        Check(game.TryAnswer(new DecisionAnswer(pending.Id, pending.ControllerId, new[] { pick }), out string error),
            $"{what}: answered with {cardId}: " + error);
    }

    private static void AnswerFirstPending(Game game, Controller player, string what)
    {
        var pending = game.GetPendingDecisions().SingleOrDefault(d => d.Kind != DecisionKind.Options);
        if (pending == null) return;
        int pick = pending.Options.Select(o => o.EntityId).First();
        Check(game.TryAnswer(new DecisionAnswer(pending.Id, pending.ControllerId, new[] { pick }), out string error),
            $"{what}: answered with the first offer: " + error);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception("cthun: " + message);
    }
}
