using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Enchants;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class Guidance
    {

        // 衍生牌灵力之路（YOP_024t，dbf 63148）：「Add both spells to your hand. Overload (1)」。
        // 它是选项实体：选中的效果（两张进手 + 过载（1））由灵魂指引的 Resolve 执行（两张候选记在
        // 灵魂指引身上，YOP_024t 自己看不到）。本身不进任何池、不可收集，行为空。
        [LeagueCard("YOP_024t", 63148, Version = "3c501e519fad")]
        internal static void ConfigurePath(Card card)
        {
            card.Implemented = true;
        }
    }
}
