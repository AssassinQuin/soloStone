using System;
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
namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class GodfatherKazakus
    {
        [LeagueCard("CAP_405",127067, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented=true;
            card.Power=new Power { PowerTask=new DecisionBattlecryTask("client/CAP_405/v1",
                new DiscoverThenContinueTask(FirstOffers),
                new CustomTask((g,c,s,t,stack) => stack.Number1=stack.Playables.Last().Card.AssetId),
                new DiscoverThenContinueTask(SecondOffers),
                new CustomTask((g,c,s,t,stack) => stack.Number2=stack.Playables.Last().Card.AssetId),
                new DiscoverThenContinueTask("CAP_405tb1b","CAP_405tb2b","CAP_405tb3b"),
                new CustomTask(Generate)) };
        }
    }
}
