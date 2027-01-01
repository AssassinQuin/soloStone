using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class Archaedas
    {
        internal static OfflinePoolFilter SpellPool() => OfflinePoolFilter.Discover(type: CardType.SPELL);
    }
}

namespace SabberStoneCore.CardSets.Client
{
    internal static class B18ArchaedasPools
    {
        [OfflinePool("BE_055", 129245)]
        internal static PoolRequirement[] Declare() => new[] {
            new PoolRequirement("archaedas-spell", Sets.Archaedas.SpellPool(), new[] { "WARRIOR" })
        };
    }
}
