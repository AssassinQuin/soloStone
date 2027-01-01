using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Enchants;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class ChillVibes
    {

        // 压轴召唤的清冷元素（ETC_369t）：3/3 嘲讽，数值和嘲讽都来自定义。
        [LeagueCard("ETC_369t", 97075, Version = "a90ceaf6c688")]
        internal static void ConfigureElemental(Card card)
        {
            card.Implemented = true;
        }
    }
}
