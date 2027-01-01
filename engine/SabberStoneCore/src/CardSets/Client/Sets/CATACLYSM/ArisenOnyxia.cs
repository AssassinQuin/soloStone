using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Costs;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
namespace SabberStoneCore.CardSets.Client
{
    internal static class ArisenOnyxiaPools
    {
        [OfflinePool("CATA_155t1", 125416)]
        internal static PoolRequirement[] DeclareOtherWingPools() => DeclarePools();
        [OfflinePool("CATA_155t", 124139)]
        internal static PoolRequirement[] DeclarePools() => new[] {
            new PoolRequirement("onyxia-wing-exact-cost-minion", OfflinePoolFilter.Random(type: CardType.MINION),
                new[] { "DEATHKNIGHT" }, PoolCostBinding.StackNumber, 2)
        };
    }
}
