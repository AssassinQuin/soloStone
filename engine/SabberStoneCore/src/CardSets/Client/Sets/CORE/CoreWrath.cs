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
    internal static class CoreWrath
    {
        [LeagueCard("CORE_EX1_154", 76288, StandardModule = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 }, { PlayReq.REQ_MINION_TARGET, 0 } });
            card.ChooseOneOptions = new[] { "EX1_154a", "EX1_154b" };
            card.PrivateChooseOneOffer = true;
        }
        [LeagueCard("EX1_154a", 253, StandardModule = true, UsesLegacy = true)]
        internal static void Configure0(Card card) => card.Implemented = true;
        [LeagueCard("EX1_154b", 137, StandardModule = true, UsesLegacy = true)]
        internal static void Configure1(Card card) => card.Implemented = true;
    }
}
