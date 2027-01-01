using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Enchants;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class TitanforgedTraps
    {

        // 熔锻后的泰坦锻造陷阱（TTN_302t）：发现并施放两个秘密。
        [LeagueCard("TTN_302t", 95968, Version = "1d774e0089c0")]
        internal static void ConfigureForged(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new DecisionSpellTask("league/ttn-302t-titanforged-traps-forged/v1",
                new DiscoverThenContinueTask(SecretOffers(ForgedDbfId), DiscoverRealRules.PrepareDiscover), CastChosen,
                new DiscoverThenContinueTask(SecretOffers(ForgedDbfId), DiscoverRealRules.PrepareDiscover), CastChosen) };
        }
    }
}
