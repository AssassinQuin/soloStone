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
    internal static partial class HatchingCeremony
    {
        [LeagueCard("DINO_405", 118413, StandardModule = true)]
        internal static void Configure(Card card) => ObjectiveRules.Declare(card, 2,
            new AddEnchantmentTask("DINO_405e", EntityType.MINIONS), ownerEnd: true);
    }
}
