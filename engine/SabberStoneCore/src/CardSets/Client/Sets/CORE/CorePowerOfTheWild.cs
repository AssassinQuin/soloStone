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
    internal static class CorePowerOfTheWild
    {
        [LeagueCard("CORE_EX1_160", 69593, StandardModule = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ChooseOneOptions = new[] { "EX1_160a", "EX1_160b" };
            card.PrivateChooseOneOffer = true;
        }
        [LeagueCard("EX1_160a", 60, StandardModule = true, UsesLegacy = true)]
        internal static void Configure0(Card card) => card.Implemented = true;
        [LeagueCard("EX1_160b", 835, StandardModule = true, UsesLegacy = true)]
        internal static void Configure1(Card card) => card.Implemented = true;
        [LeagueCard("EX1_160t", 812, StandardModule = true, UsesLegacy = true)]
        internal static void Configure2(Card card) => card.Implemented = true;
        [LeagueCard("EX1_160be", 980, StandardModule = true, UsesLegacy = true)]
        internal static void Configure3(Card card) => card.Implemented = true;
    }
}
