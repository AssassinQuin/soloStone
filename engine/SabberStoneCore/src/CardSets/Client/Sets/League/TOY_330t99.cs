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

        // 完美模块（TOY_330t99）：5 费 3/2。圣盾、嘲讽、吸血、突袭，都来自定义标签。
        [LeagueCard("TOY_330t99", 104951, Version = "cf17c03f6f86")]
        internal static void ConfigurePerfect(Card card)
        {
            card.Implemented = true;
        }
    }
}
