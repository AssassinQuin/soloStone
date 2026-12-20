using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 时间线加速机（WON_139，dbf 102685）：4 费 2/4 机械。
    /// 「战吼：抽一张机械牌，并使其法力值消耗减少（2）点。」
    /// 牌库里随机抽一张机械（DrawWhere 的公平搜索），抽到后直接给这一张 -2 费
    /// （照引擎抽牌进手的费用效果写法；打出去以后对场上随从费用没有意义）。
    /// 牌库里没有机械就什么都不发生。
    /// </summary>
    internal static class TimelineAccelerator
    {
        internal const int DbfId = 102685;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 fff4f0a55a4e）。
        [LeagueCard("WON_139", 102685, Version = "fff4f0a55a4e")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                PowerTask = new CustomTask((g, c, s, t, k) => {
                    IPlayable drawn = new EffectContext(g, c.Id, s.Id, t?.Id, k)
                        .DrawWhere(p => p.Card.IsRace(Race.MECHANICAL));
                    if (drawn != null) Effects.ReduceCost(2).ApplyTo(drawn);
                })
            };
        }
    }
}
