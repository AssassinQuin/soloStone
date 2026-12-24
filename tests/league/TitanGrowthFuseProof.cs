using System;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using LeagueSim;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Triggers;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

// 自行生长（TTN_903t）的抽牌保险丝（2026-12-24）：「抽到即触发、触发又洗回牌库」的牌让「手牌满 / 牌库空」
// 两个停止条件永远不成立，无界抽牌循环把一次模拟挂满一局（round-6 采样第 10 局实证：CPU 满转、43 分钟 9.3GB）。
// 修复 = 循环上界（成功的抽让牌库至少少一张，上界 = 进循环时的牌库张数）。这里给牌库真牌挂 DRAW 触发
// （洗回它自己——翡翠 idols 族的回灌形态），跑一次自行生长任务，钉住：触发真的武装了（金丝雀不空转）、
// 循环在保险丝内终止、终态手牌/牌库账目自洽。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class TitanGrowthFuseProof
{
    private static int _recycles;   // 洗回触发真的 firing 的计数（金丝雀不空转的凭据）
    private static void Check(bool value, string message) => Proof.Check(value, message);

    [GroupProof("league-titan-growth-fuse")]
    internal static void Run()
    {
        Game game = LeagueCardsProof.NewGame(true, Enumerable.Repeat(Cards.FromId("CS2_168"), 30),
            Enumerable.Repeat(Cards.FromId("CS2_168"), 30));
        Controller me = game.Player1;
        me.BaseMana = 10;

        // 回灌形态：牌库第一张真牌上手工武装一个 DRAW 触发——被抽到就把「它自己」洗回牌库
        // （翡翠 idols 族：抽一张还一张）。写法同 AfterDiscoverProof 的手工监听器。
        IPlayable deckCard = me.DeckZone[0];
        Trigger drawTrigger = new Trigger(TriggerType.DRAW)
        {
            TriggerSource = TriggerSource.FRIENDLY,
            SingleTask = new CustomTask((g, c, s, t, stack) => { _recycles++; Generic.ShuffleIntoDeck(c, s, (IPlayable)s); }),
        }.Activate(deckCard);

        int deckBefore = me.DeckZone.Count;
        var clock = Stopwatch.StartNew();
        game.TaskQueue.Enqueue(Cards.FromId("TTN_903t").Power.PowerTask, me, me.Hero, null);
        game.ProcessTasks();
        clock.Stop();

        Check(_recycles > 0, $"the DRAW trigger fired and recycled ({_recycles} times; the canary is not vacuous)");
        Check(clock.Elapsed.TotalSeconds < 10, $"the growth draw loop terminates inside the fuse ({clock.Elapsed.TotalSeconds:F1}s)");
        Check(me.HandZone.Count <= 10, $"the hand never exceeds its capacity ({me.HandZone.Count})");
        Check(me.DeckZone.Count + me.HandZone.Count + me.GraveyardZone.Count >= deckBefore,
            "no cards vanished across the draws and recycles (zone accounting)");
    }
}
