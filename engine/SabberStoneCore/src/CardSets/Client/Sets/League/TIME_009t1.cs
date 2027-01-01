using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class GelbinOfTomorrow
    {
        [LeagueCard("TIME_009t1", 119919, StandardModule = true)]
        internal static void ConfigureGnomish(Card card) => AuraSpellRules.Declare(card, effect: new HealTask(4, EntityType.FRIENDS));
    }
}
