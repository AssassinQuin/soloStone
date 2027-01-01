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
    internal static partial class StaffOfTrickery
    {
        internal const int DbfId = 126243;
        internal static OfflinePoolFilter Filter() => new OfflinePoolFilter(classMode: PoolClassMode.Exact, exactClass: CardClass.DRUID);
        internal static PoolRequirement[] DeclarePools() => new[] { new PoolRequirement("druid-card", Filter(), new[] { "DRUID" }) };
    }
}

namespace SabberStoneCore.CardSets.Client
{
    internal static class B17StaffOfTrickeryPools
    {
        [OfflinePool("JAIL_875", 126243)]
        internal static PoolRequirement[] DeclarePools() => Sets.StaffOfTrickery.DeclarePools();
    }
}
