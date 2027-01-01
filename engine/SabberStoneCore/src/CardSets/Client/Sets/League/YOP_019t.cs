using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class ConjureManaBiscuit
    {

        [LeagueCard("YOP_019t", BiscuitDbfId, Version = "edd4369a2b19")]
        internal static void ConfigureBiscuit(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                PowerTask = new CustomTask((game, controller, source, target, stack) => {
                    controller.UsedMana = Math.Max(0, controller.UsedMana - 2);
                })
            };
        }
    }
}
