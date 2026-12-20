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
    /// <summary>
    /// 指挥官西瓦拉（TSC_087，dbf 77609）：4 费随从。「战吼：如果你在本牌在你手中时施放过三个
    /// 法术，则将那些法术置回你的手牌。」「在手中时」从对局历史事实里读：这张实体最近一次进手牌
    /// 的记录之后、本玩家亲手施放并结算完成的法术（文本里的还剩几个是客户端显示，不落引擎）。
    /// 凑满三个就按施放顺序把三张的复本放回手牌（手牌满了按上限烧掉）；不够三个什么都不做。
    /// </summary>
    internal static class CommanderSivara
    {
        internal const int DbfId = 77609;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 f2160c39488d）。
        [LeagueCard("TSC_087", 77609, Version = "f2160c39488d")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) =>
            {
                long handEntry = s.Game.HistoryFacts.Query.HandEntries()
                    .LastOrDefault(f => f.EntityId == s.Id)?.Sequence ?? 0;
                List<SpellCastFact> casts = LeagueMageCasts.PlayerCasts(c)
                    .Where(f => f.Sequence > handEntry)
                    .Take(3)
                    .ToList();
                if (casts.Count < 3) return;
                foreach (var fact in casts)
                    Generic.AddHandPhase(c, Entity.FromCard(c, fact.Definition.ReadDefinition()));
            }) };
        }
    }
}
