using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class Fleshshape
    {
        internal const int DbfId = 130565;
        [LeagueCard("BE_571", DbfId, StandardModule = true)]
        internal static void Configure(Card card) => AssembleRules.Configure(card);

        [OfflinePool("BE_571", DbfId)]
        internal static PoolRequirement[] DeclarePools() => new[] {
            new PoolRequirement("assemble-catalog", AssembleRules.Pool, new[] { "DEATHKNIGHT" }, destination: PoolDestination.Other)
        };

        [LeagueCard("BE_571e", 130566, StandardModule = true)]
        internal static void ConfigureBuff(Card card)
        {
 card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) };
        }
    }
}
