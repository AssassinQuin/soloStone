using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class EonarTheLifeBinder
    {

        // 丰饶收获（TTN_903t2，dbf 96708）：「将你的英雄的生命值恢复至满值。」
        [LeagueCard("TTN_903t2", 96708, Version = "3f1ab92b08ae")]
        internal static void ConfigureHarvest(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new HealFullTask(EntityType.HERO) };
        }
    }
}
