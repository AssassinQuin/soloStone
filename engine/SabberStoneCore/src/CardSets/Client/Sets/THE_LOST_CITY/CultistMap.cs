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
    internal static class CultistMap
    {
        [LeagueCard("TLC_515", 117697, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented = true; card.ConsumesHistory = true;
            card.Power = new Power { PowerTask = new DecisionSpellTask("b16/cultist-map/v1",
                new DiscoverThenContinueTask(DiscoverEntitySource.Deck, DiscoverEntityAction.Draw)) };
        }
        [LeagueCard("TLC_515e", 121756, StandardModule = true)]
        internal static void ConfigureWatch(Card card) => ConfigureMapWatch(card, fromDeck: true, endsOnDormant: false);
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
