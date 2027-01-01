using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class Chisel
    {
        internal const int DbfId = 130973;
        [LeagueCard("BE_740", DbfId, StandardModule = true)]
        internal static void Configure(Card card) => AssembleRules.Configure(card);

        [OfflinePool("BE_740", DbfId)]
        internal static PoolRequirement[] DeclarePools() => new[] {
            new PoolRequirement("assemble-catalog", AssembleRules.Pool, new[] { "WARRIOR" }, destination: PoolDestination.Other)
        };

        [LeagueCard("BE_740e", 131154, StandardModule = true)]
        internal static void ConfigureBuff(Card card)
        {
 card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(3)) };
        }
    }
}
