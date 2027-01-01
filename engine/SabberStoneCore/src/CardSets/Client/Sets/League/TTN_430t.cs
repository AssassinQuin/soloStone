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
    internal static partial class CreationProtocol
    {

        // 熔锻后的造物协议（TTN_430t）：发现的复制到手，再获取一张它的复制。
        [LeagueCard("TTN_430t", 97264, Version = "59b51493a405")]
        internal static void ConfigureForged(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new DecisionSpellTask("league/ttn-430t-creation-protocol-forged/v1",
                new DiscoverThenContinueTask(DeckMinionOffers, DiscoverRealRules.PrepareDiscover), ToHand(2)) };
        }
    }
}
