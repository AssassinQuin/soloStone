using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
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
    internal static partial class BonelordFrostwhisper
    {

        // 巫妖的死亡诅咒（RLK_591e2，dbf 86616）：「Your hero dies in @ turns.」挂在英雄身上的标记，没有数值。
        [LeagueCard("RLK_591e2", 86616, Version = "13e2cd5e6c32")]
        internal static void ConfigureCurse(Card card)
        {
            card.Implemented = true;
            card.Power = new Power();
        }
    }
}
