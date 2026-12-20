using SabberStoneCore.Enchants;
using SabberStoneCore.Tasks;
using System.Linq;
using SabberStoneCore.Conditions;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 贪婪的伴侣（WW_901）：「战吼：如果你手牌中有其他法力值消耗为2的牌，获取一张幸运币。」
    /// 「其他」不算它自己：手牌里除本牌之外还有当前费用为 2 的牌才给幸运币（GAME_005）。
    /// 手牌满时硬币放不进去，就没了。
    /// </summary>
    internal static class GreedyPartner
    {
        internal const int DbfId = 98704;

        private static readonly SelfCondition HoldingAnotherTwoCost = new SelfCondition(p =>
            p.Controller.HandZone.Any(other => other != p && other.Cost == 2));

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 3c0d93ff562d）。
        [LeagueCard("WW_901", 98704, Version = "3c0d93ff562d")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                PowerTask = ComplexTask.Conditional(HoldingAnotherTwoCost,
                    new AddCardTo(Cards.FromId("GAME_005"), EntityType.HAND))
            };
        }
    }
}
