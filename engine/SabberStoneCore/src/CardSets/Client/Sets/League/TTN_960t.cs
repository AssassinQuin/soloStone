using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class SargerasTheDestroyer
    {

        // 扭曲虚空（TTN_960t，dbf 97703）：11 费 0/1，UNTOUCHABLE（卡表标签）。「在你的回合结束时，召唤两个 3/2 的小鬼。」
        // 回合结束触发不带 EitherTurn，只在它主人的回合结束时点亮（同失控模块）。军团入侵之后，它召唤的小鬼带 +2 生命和嘲讽。
        [LeagueCard("TTN_960t", 97703, Version = "14cadb6b4005")]
        internal static void ConfigurePortal(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_END) {
                SingleTask = new CustomTask((g, c, s, t, k) => SummonFromTheNether(g, c, (Minion)s, Imp, 2))
            } };
        }
    }
}
