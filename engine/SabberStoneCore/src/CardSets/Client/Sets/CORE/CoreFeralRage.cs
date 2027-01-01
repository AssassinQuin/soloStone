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
    internal static class CoreFeralRage
    {
        [LeagueCard("CORE_OG_047", 69688, StandardModule = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ChooseOneOptions = new[] { "OG_047a", "OG_047b" };
            card.PrivateChooseOneOffer = true;
        }
        [LeagueCard("OG_047a", 38332, StandardModule = true, UsesLegacy = true)]
        internal static void Configure0(Card card) => card.Implemented = true;
        [LeagueCard("OG_047b", 38333, StandardModule = true, UsesLegacy = true)]
        internal static void Configure1(Card card) => card.Implemented = true;
        [LeagueCard("OG_047e", 38331, StandardModule = true, UsesLegacy = true)]
        internal static void Configure2(Card card) => card.Implemented = true;
    }
}
