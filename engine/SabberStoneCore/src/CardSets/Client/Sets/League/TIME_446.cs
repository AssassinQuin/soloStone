using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Tasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class TheEternalHold
    {
        [LeagueCard("TIME_446",120999, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented=true;
            card.Power=new Power { LocationActivation=new LocationActivation { Task=new CustomTask(Resolve) } };
        }
    }
}
