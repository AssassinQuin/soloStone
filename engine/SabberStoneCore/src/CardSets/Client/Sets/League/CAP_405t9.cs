using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class GodfatherKazakus
    {
        [LeagueCard("CAP_405t9",132848, StandardModule = true)]
        internal static void Tonic(Card card) => ConfigurePart(card,new SummonTask("CORE_LOOT_368"));
    }
}
