using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class CoreFlipperFriends
    {
        [LeagueCard("CORE_TSC_650", 117037, StandardModule = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ChooseOneOptions = new[] { "TSC_650a", "TSC_650d" };
            card.PrivateChooseOneOffer = true;
        }
        [LeagueCard("TSC_650a", 74953, StandardModule = true)]
        internal static void ConfigureOrca(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_NUM_MINION_SLOTS, 1 } });
            card.Power = new Power { PowerTask = new SummonTask("TSC_650t") };
        }
        [LeagueCard("TSC_650d", 74960, StandardModule = true)]
        internal static void ConfigureOtters(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_NUM_MINION_SLOTS, 1 } });
            card.Power = new Power { PowerTask = new SummonTask("TSC_650t4", 6) };
        }
        [LeagueCard("TSC_650t", 73463, StandardModule = true)]
        internal static void Configure0(Card card) => card.Implemented = true;
        [LeagueCard("TSC_650t4", 73553, StandardModule = true)]
        internal static void Configure1(Card card) => card.Implemented = true;
    }
}
