using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class ZilliaxDeluxe3000
    {

        // 病毒模块（TOY_330t96）：4 费 2/5。「无法被法术和英雄技能锁定，剧毒。」两个关键词都来自定义标签。
        [LeagueCard("TOY_330t96", 104948, Version = "fc0bfba7cbaf")]
        internal static void ConfigureVirus(Card card)
        {
            card.Implemented = true;
        }
    }
}
