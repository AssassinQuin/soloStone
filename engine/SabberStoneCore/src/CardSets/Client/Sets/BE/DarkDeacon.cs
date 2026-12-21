using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class DarkDeacon
    {
        internal const int DbfId = 132348;
        // 触发门槛是几次暗影法术：卡面文本「If you've cast a Shadow spell while holding this」（卡表
        // cards.en.json / cards.zh.json 的 BE_012 行，单数、无数值），一次就够。旧的 Math.Max(0, 2 - casts)
        // 是误读。记录真相（2026-12-11 库 game-2026_12_11_22_11_40-02）：BE_012 第 37 步（0 基 36）打出并在
        // pick BE_013t1 上开了战吼选择，而它第 24 步抽上手之后、打出之前只有第 35 步的 BE_223（暗影）一次
        // 施放（BE_221 的两次施放都在它进手之前；第 24 步窗口里 BE_221#2 的完成事件也不该算——按零售口径
        // 「在手时施放」看的是施放开始那一刻，那一刻它还没进手）——引擎按 2 次门槛判成没就绪，战吼整段没跑
        // （p2 英雄差 6 点＝克苏恩的愤怒一次没触发），round18 报告第 38 步那族差异的根。
        // 重演侧的另一半：记录点名换上的替身没有手牌居住史（HistoryFacts 的 Residence 窗口为空），就算门槛
        // 改成 1、替身身上也数到 0 次——重演要把「在手时施放过暗影法术」按记录时间线补给替身
        // （sim/league/Replay 的采纳，不在本文件改）。
        private static int Remaining(IPlayable source)
        {
            var history = source.Game.HistoryFacts.Query;
            return Math.Max(0,1 - history.Casts(history.Residence(source.Id,Zone.HAND)).Count(f =>
                f.ControllerId == source.Controller.Id && f.SpellSchool == 6 && f.CasterKind == HistoryCastKind.Player && f.Outcome == HistoryCastOutcome.Completed));
        }
        private static bool Ready(IPlayable source) => Remaining(source) == 0;
        internal static void Configure(Card card)
        {
 card.Implemented = true; card.ConsumesHistory = true;
            card.PoweredUpWhen(Ready);
            card.HistoryDisplay(GameTag.TAG_SCRIPT_DATA_NUM_1,Remaining);
            card.Power = new Power { PowerTask = new DecisionBattlecryTask("client/BE_012/v1",
                new ConditionTask(EntityType.SOURCE,new SelfCondition(Ready)),
                new FlagTask(false,EffectContext.Task(_ => TaskState.STOP)),
                CthunRules.ExternalAbility("client/BE_012/ability")) };
        }
    }
}
