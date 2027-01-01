using System;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class PluckyPodling
    {

        [LeagueCard("EDR_529", DbfId, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented = true;
            TransformRules.Register(card.Id, (source, intended) => {
                int cost = intended.Cost >= 10 ? intended.Cost : Math.Min(10, intended.Cost + 2);
                return new EffectContext(source.Game, source.Controller.Id, source.Id, stack: new TaskStack { Number = cost })
                    .PickRandomCard(Filter(), PoolCostBinding.StackNumber, DbfId);
            });
        }
    }
}
