using System;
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
    internal static partial class CultistMap
    {
        internal static void ConfigureMapWatch(Card card, bool fromDeck, bool endsOnDormant)
        {
 card.Implemented = true;
            DiscoverRealRules.DeclareMapWatch(card, fromDeck, endsOnDormant);
            card.Power = new Power { PowerTask = StateTaskList.Suspendable("b16/" + card.Id + "/follow-up",
                new DiscoverThenContinueTask(DiscoverRealRules.RetainedOffers, DiscoverRealRules.PrepareRetained),
                new CustomTask(DiscoverRealRules.DeliverRetained)) };
        }
    }
}
