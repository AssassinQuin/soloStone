using System.Linq;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 困倦的岛民（VAC_406）：「嘲讽。亡语：所有其他随从陷入沉睡。」
    /// 嘲讽来自定义里的 TAUNT 标签。「沉睡」按官方说明就是召唤失调（wiki：Falling asleep refers to
    /// summoning sickness），照随从进场的入眠写法（BoardZone.Add 的入口段）做：当前玩家的其他随从
    /// 入睡——有冲锋的不睡，突袭的保留对随从的突袭窗口；另一边的随从本来就睡着（各自回合开始才会
    /// 被叫醒），不用动。岛民自己已经死了，不在场上的名单里。
    /// </summary>
    internal static class SleepyResident
    {
        internal const int DbfId = 106542;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 32686ab1f060）。
        [LeagueCard("VAC_406", 106542, Version = "32686ab1f060")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { DeathrattleTask = new CustomTask(AllAsleep) };
        }

        private static void AllAsleep(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var all = controller.BoardZone.Interactable.Concat(controller.Opponent.BoardZone.Interactable);
            foreach (var minion in all)
            {
                if (minion == source || minion.Controller != game.CurrentPlayer || minion.HasCharge) continue;
                if (minion.IsRush)
                {
                    minion.AttackableByRush = true;
                    game.RushMinions.Add(minion.Id);
                }
                else
                    minion.IsExhausted = true;
            }
        }
    }
}
