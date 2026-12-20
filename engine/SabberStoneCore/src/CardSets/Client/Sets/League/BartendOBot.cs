using SabberStoneCore.Enchants;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 机器调酒师（WW_408，dbf 100367）：2 费 2/3。「战吼：抽一张流放牌并将其放在你手牌中的最左边。」
    /// 用引擎的按条件抽牌（EffectContext.DrawWhere，牌库里没有流放牌就不抽、不吃疲劳），
    /// 抽到后把它挪到手牌最左（HandZone.Remove + Add(entity, 0)，写法同塞瑞纳·霞术师的排牌）。
    /// </summary>
    internal static class BartendOBot
    {
        internal const int DbfId = 100367;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 c5deff26ca90）。
        [LeagueCard("WW_408", 100367, Version = "c5deff26ca90")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                var ctx = new EffectContext(g, c.Id, s.Id, t?.Id, k);
                var drawn = ctx.DrawWhere(p => p.Card[GameTag.OUTCAST] == 1);
                if (drawn == null || drawn.Zone != c.HandZone) return;
                c.HandZone.Remove(drawn);
                c.HandZone.Add(drawn, 0);
            }) };
        }
    }
}
