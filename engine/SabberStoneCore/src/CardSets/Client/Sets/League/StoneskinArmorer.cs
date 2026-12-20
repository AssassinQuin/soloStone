using System.Linq;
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
    /// 岩肤护甲商（TTN_469）：「战吼：在本回合中，如果你的护甲值发生变化，抽两张牌。」
    /// 「护甲值变化」从对局历史事实里读（引擎自己的途径，不存额外的计数）：本回合自己获得过护甲
    /// （ArmorGains），或者自己的英雄本回合有伤害被护甲吸收（Damage 里英雄的 ArmorDamage），都算变化。
    /// 先涨后跌回原样也算变过；别的玩家的不算。
    /// </summary>
    internal static class StoneskinArmorer
    {
        internal const int DbfId = 97697;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 5f730938913f）。
        [LeagueCard("TTN_469", 97697, Version = "5f730938913f")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ConsumesHistory = true;
            card.PoweredUpWhen(ArmorChangedThisTurn);
            card.Power = new Power {
                PowerTask = ComplexTask.Conditional(new SelfCondition(ArmorChangedThisTurn), new DrawTask(2))
            };
        }

        private static bool ArmorChangedThisTurn(IPlayable source)
        {
            var history = source.Game.HistoryFacts.Query;
            int controller = source.Controller.Id;
            var turn = history.ThisTurn;
            return history.ArmorGains(turn).Any(f => f.ControllerId == controller)
                || history.Damage(turn).Any(f => f.VictimType == CardType.HERO && f.VictimControllerId == controller
                    && f.ArmorDamage > 0);
        }
    }
}
