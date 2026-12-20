using System.Linq;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 余震（DEEP_010）：「对所有随从造成 $1 点伤害，造成三次。如果你在上个回合施放过法术，则法力值消耗减少（2）点。」
    /// 三次是先后结算的三次伤害（吃法强）。费用修饰是 AdaptiveCostEffect：满足条件时减 2。
    /// 「上个回合施放过法术」从对局历史事实里读（引擎自己的途径，不存额外的计数）：
    /// 自己上一个回合里由自己施放并结算完的法术算（玩家打出的，或“再施放一次”重复的）；
    /// 被反制的、别的效果代为施放的和抽到时施放的不算，口径同 CATACLYSM 的 RavenousFelfisher。
    /// 还没有上一个回合（对局的第一回合）时不算。
    /// </summary>
    internal static class Aftershocks
    {
        internal const int DbfId = 102175;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 edc086d6dfc9）。
        [LeagueCard("DEEP_010", 102175, Version = "edc086d6dfc9")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ConsumesHistory = true;
            card.PoweredUpWhen(CastSpellLastTurn);
            card.Power = new Power {
                Aura = new AdaptiveCostEffect(p => CastSpellLastTurn(p) ? 2 : 0),
                PowerTask = ComplexTask.Create(
                    new DamageTask(1, EntityType.ALLMINIONS, true),
                    new DamageTask(1, EntityType.ALLMINIONS, true),
                    new DamageTask(1, EntityType.ALLMINIONS, true))
            };
        }

        private static bool CastSpellLastTurn(IPlayable source)
        {
            var history = source.Game.HistoryFacts.Query;
            int controller = source.Controller.Id;
            return history.Casts(history.PreviousTurnOf(controller)).Any(f => f.ControllerId == controller
                && f.Outcome == HistoryCastOutcome.Completed
                && (f.CasterKind == HistoryCastKind.Player || f.CasterKind == HistoryCastKind.Repeat));
        }
    }
}
