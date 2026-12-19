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
        Console.WriteLine("PASS cthun: the t4 Fanatics flank the body (first at the body's own slot, second on its new right)");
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

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception("cthun: " + message);
    }
}
