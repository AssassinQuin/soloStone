using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class MerchSeller
    {
        internal const int DbfId = 130822;
        internal static OfflinePoolFilter Pool() => OfflinePoolFilter.Random(type:CardType.SPELL);
    }
}

namespace SabberStoneCore.CardSets.Client
{
    internal static class MerchSellerPools
    {
        [OfflinePool("CORE_ETC_111", Sets.MerchSeller.DbfId)]
        internal static PoolRequirement[] Declare() => new[] {
            new PoolRequirement("merch-seller-spell", Sets.MerchSeller.Pool(), new[] { "NEUTRAL" }, destination: PoolDestination.Deck) };
    }
}
