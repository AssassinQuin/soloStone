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
    internal static partial class CoreFeralRage
    {
        [LeagueCard("CORE_OG_047", 69688, StandardModule = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ChooseOneOptions = new[] { "OG_047a", "OG_047b" };
            card.PrivateChooseOneOffer = true;
        }
    }
}
