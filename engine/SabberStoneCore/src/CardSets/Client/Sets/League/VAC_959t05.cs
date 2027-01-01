using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class Griftah
    {

        // 伪劣追踪护符（VAC_959t05）：获取的 3 张传说变形成为同费用的普通卡牌。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 2093f6f94cdf）。
        [LeagueCard("VAC_959t05", 109034, Version = "2093f6f94cdf")]
        internal static void ConfigureLegendariesPhony(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                GiveLegendaries(g, c, s, t, k);
                var pool = Cards.RandomPool(g, PoolDestination.Hand, (IPlayable)s).All;
                foreach (var card2 in c.HandZone.ToArray())
                {
                    if (card2[GameTag.DISPLAYED_CREATOR] != s.Id) continue;
                    var commons = pool.Where(p => p[GameTag.RARITY] == (int)Rarity.COMMON
                        && p.Cost == card2.Card.Cost).ToArray();
                    if (commons.Length == 0) continue;
                    Generic.ChangeEntityBlock(c, card2, commons[g.Random.Next(commons.Length)], true);
                }
            }) };
        }
    }
}
