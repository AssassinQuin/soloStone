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
    internal static partial class CoreFlipperFriends
    {
        [LeagueCard("CORE_TSC_650", 117037, StandardModule = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ChooseOneOptions = new[] { "TSC_650a", "TSC_650d" };
            card.PrivateChooseOneOffer = true;
        }
    }
}
