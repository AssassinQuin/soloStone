using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 列车难题（WW_436，dbf 103462）：3 费的术士史诗法术。卡表文本
    /// 「弃掉你法力值最低的法术牌。召唤两节3/3并具有突袭的矿车。快枪：无需弃牌。」
    /// 规则出处（Hearthstone Wiki 的 Trolley Problem 页，2026-12-19 下载原页读过；弃牌的平局规则查它的
    /// Discard 页，2026-12-19）：两个页面都没有备注一节，补丁记录只有 28.0.0.189017（2023-11-07）「Added.」。
    /// 弃牌：候选是手牌里的法术牌，费用取当前费用（Discard 页 Mana Giant 的例子：被减过费的按减后的费用比）；
    /// 费用最低的有并列时随机弃一张（Discard 页：「Cost-related discard effects will discard randomly one of
    /// them」，费用最高的飞翼焊装同一条路）；手牌里没有法术就不弃。弃牌走引擎的弃牌路径（DiscardTask，
    /// 不触发亡语、触发「被弃掉」的监听）。快枪（KeywordRules.Quickdraw）成立时不弃——只免弃牌，召唤照常。
    /// 召唤：两节矿车 WW_437t（3 费 3/3，突袭在定义标签里），满场时召唤得下几节算几节（循环里逐个查
    /// IsFull，采矿伤亡同一条路）。矿车是白板代币（文本只有突袭，标签齐全）。
    /// </summary>
    internal static class TrolleyProblem
    {
        internal const int DbfId = 103462;
        internal const string TramId = "WW_437t";
        internal const int TramDbfId = 103464;

        [LeagueCard("WW_436", DbfId, Version = "6b60f1065871")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power
            {
                PowerTask = ComplexTask.Create(
                    ChooseLowestCostSpell,
                    ComplexTask.Conditional(new SelfCondition(me => !KeywordRules.Quickdraw(me)),
                        new DiscardTask(EntityType.STACK)),
                    SummonTrams),
            };
        }

        // 挑出费用最低的法术（并列随机），放在栈上给弃牌任务；没有法术就什么都不放。
        private static readonly ISimpleTask ChooseLowestCostSpell = new CustomTask((g, c, s, t, stack) => {
            stack.Playables = new List<IPlayable>();
            IPlayable[] spells = c.HandZone.Where(p => p is Spell).ToArray();
            if (spells.Length == 0) return;
            int lowest = spells.Min(p => p.Cost);
            IPlayable[] tied = spells.Where(p => p.Cost == lowest).ToArray();
            stack.Playables.Add(tied[tied.Length == 1 ? 0 : g.Random.Next(tied.Length)]);
            if (tied.Length > 1) g.OnRandomHappened(true);
        });

        private static readonly ISimpleTask SummonTrams = new CustomTask((g, c, s, t, stack) => {
            for (int i = 0; i < 2 && !c.BoardZone.IsFull && g.State != State.COMPLETE; i++)
                Generic.SummonBlock.Invoke(g, (Minion)Entity.FromCard(c, Cards.FromId(TramId)), -1, s);
        });

        // 矿车（WW_437t，dbf 103464）：3 费 3/3 突袭，白板。
        [LeagueCard("WW_437t", TramDbfId, Version = "6d732bc02b7f")]
        internal static void ConfigureTram(Card card) => card.Implemented = true;
    }
}
