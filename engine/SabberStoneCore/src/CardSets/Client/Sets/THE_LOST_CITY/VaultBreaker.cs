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
    internal static class VaultBreaker
    {
        [StandardCard("TLC_483", 120582)]
        internal static void Configure(Card card)
        {
            card.Implemented = true; card.ExcludeFromLegacyRandomPools = true;
            // Discovered cards cost (1) less: the card declares its own hook on the completion event
            // (Actions/DiscoverRules.AfterDiscover, friendly discovers only). The board-entry activation covers the
            // same set the old hardwire in DiscoverRealRules.Completed looped over: vaults in play, entry order being
            // OrderOfPlay order; a silenced vault loses the trigger in Minion.Silence, a dormant one is skipped in
            // Trigger.Process. The task reads the picked card as the event target, exactly as the hardwire passed it.
            card.Power = new Power { Trigger = DiscoverRules.AfterDiscover(new CustomTask((g, c, s, t, stack) => {
                if (t is Playable chosen) CostRules.AddModifier(chosen, EffectOperator.SUB, 1);
            })) };
        }
    }
}
