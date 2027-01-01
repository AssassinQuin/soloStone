using SabberStoneCore.Enchants;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class TheDemonSeed
    {

        /// <summary>
        /// 枯萎化身塔姆辛（SW_091t4，dbf 67547）：「战吼：在本局对战的剩余时间里，你在你的回合受到的伤害
        /// 改为伤害你的对手。」战吼把枯萎化身（SW_091t5，改向附魔）挂到玩家身上，本局有效（塔姆辛退场也不撤）。
        /// </summary>
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 5966ee993f7b）。
        [LeagueCard("SW_091t4", 67547, Version = "5966ee993f7b")]
        internal static void ConfigureTamsin(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) =>
                new EffectContext(g, c.Id, s.Id).AddPlayerEffect("SW_091t5")) };
        }
    }
}
