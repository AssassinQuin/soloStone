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
        [LeagueCard("EDR_813b", 117525, StandardModule = true)]
        internal static void ConfigureDamage(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 } });
            card.PlayAvailabilityPredicate = (c, _) => CorpseRules.CanSpend(c, 2);
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => {
                if (t != null && CorpseRules.TrySpend(c, 2)) new DamageTask(4, EntityType.TARGET, true).Process(g, c, s, t, stack);
            }) };
        }
    }
}
