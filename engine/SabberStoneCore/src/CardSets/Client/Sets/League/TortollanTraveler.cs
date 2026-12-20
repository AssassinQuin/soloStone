using SabberStoneCore.Actions;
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
    /// 始祖龟旅行者（VAC_518）：嘲讽。「亡语：抽一张其他嘲讽随从牌，其法力值消耗减少（2）点。」
    /// 从牌库里随机抽一张嘲讽随从牌（不是这张卡自己，重印也不算），抽到手（手牌没满）就给它挂衍生附魔
    /// VAC_518e（费用减 2）。抽牌走 EffectContext.DrawWhere（同 BE 的 Efflorescence），牌库里没有就不抽。
    /// </summary>
    internal static class TortollanTraveler
    {
        internal const int DbfId = 105892;
        internal const int TravellingDbfId = 111933;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 4c0ae41bcfd3）。
        [LeagueCard("VAC_518", 105892, Version = "4c0ae41bcfd3")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                DeathrattleTask = new CustomTask((g, c, s, t, k) => {
                    var drawn = new EffectContext(g, c.Id, s.Id).DrawWhere(p =>
                        p is Minion && p.Card.Taunt && !p.Card.IsSameCardAs(s.Card));
                    if (drawn != null && drawn.Zone == c.HandZone)
                        Generic.AddEnchantmentBlock(g, Cards.FromId("VAC_518e"), (IPlayable)s, drawn);
                })
            };
        }

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 d920cc33d727）。
        [LeagueCard("VAC_518e", 111933, Version = "d920cc33d727")]
        internal static void ConfigureTravelling(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(2)) };
        }
    }
}
