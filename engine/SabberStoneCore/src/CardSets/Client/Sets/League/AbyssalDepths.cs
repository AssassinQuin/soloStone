using SabberStoneCore.Enchants;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 无底海渊（TSC_608，dbf 71922）：3 费法术。「抽取你法力值消耗最低的两张随从牌。」
    /// 牌库里的随从按费用从低到高排（并列按牌库原顺序），抽最便宜的两张；
    /// 随从不足就抽现有的，没有随从就不抽、也不吃疲劳。
    /// </summary>
    internal static class AbyssalDepths
    {
        internal const int DbfId = 71922;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 baacf840dee9）。
        [LeagueCard("TSC_608", 71922, Version = "baacf840dee9")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                foreach (var minion in c.DeckZone.Where(p => p.Card.Type == CardType.MINION)
                    .OrderBy(p => p.Cost).Take(2).ToArray())
                    Generic.Draw(c, minion);
            }) };
        }
    }
}
