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

        // 复制模块（TOY_330t97）：4 费 3/3。「战吼：召唤一个本随从的复制。」复制的是合成后的随从（数值、关键词一起复制）。
        [LeagueCard("TOY_330t97", 104949, Version = "325ee1df5d91")]
        internal static void ConfigureTwin(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new SummonCopyTask(EntityType.SOURCE) };
        }
    }
}
