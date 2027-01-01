using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class MorbidSwarm
    {
        [LeagueCard("EDR_813", 114967, StandardModule = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.PoweredUpWhen(CanFundDamage);
            card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 }, { PlayReq.REQ_MINION_TARGET, 0 } });
            card.TargetingAvailabilityPredicate = (c, _) => c.ChooseBoth && HasDamageBranch(c);
            card.PlayAvailabilityPredicate = (c, _) => !c.BoardZone.IsFull || HasDamageBranch(c);
            card.Power = new Power();
        }
    }
}
