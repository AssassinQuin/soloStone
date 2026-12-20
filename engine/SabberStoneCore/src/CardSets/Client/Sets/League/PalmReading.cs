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
    /// 解读手相（DMF_187）：「发现一张法术牌。使你手牌中所有法术牌的法力值消耗减少（1）点。」
    /// 发现走上游的类型化发现（DiscoverType.SPELL，职业+中立的法术池），选中的牌先进手牌，然后减费那一步才跑，
    /// 所以发现到手的那张也在减费范围里（文本顺序：先发现、后减费）。
    /// 减费是永久的费用修正（CostRules.AddModifier，和照亮 TSC_210 同一个办法），一直带着。
    /// </summary>
    internal static class PalmReading
    {
        internal const int DbfId = 61282;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 4ae457881d95）。
        [LeagueCard("DMF_187", 61282, Version = "4ae457881d95")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new DiscoverTask(DiscoverType.SPELL, ReduceHandSpells) };
        }

        // 手里的每一张法术牌减 1 费（含刚发现到手的那张；非法术不动）。
        private static readonly ISimpleTask ReduceHandSpells = new CustomTask((g, c, s, t, stack) =>
        {
            foreach (var spell in c.HandZone.Where(p => p.Card.Type == CardType.SPELL).ToArray())
                CostRules.AddModifier((Playable)spell, EffectOperator.SUB, 1);
        });
    }
}
