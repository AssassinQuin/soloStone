using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class LowSecurityWing
    {
        internal static OfflinePoolFilter Filter() => new OfflinePoolFilter(classMode: PoolClassMode.Exact,
            exactClass: CardClass.SHAMAN, type: CardType.MINION);
    }
}

namespace SabberStoneCore.CardSets.Client
{
    internal static class B15PlayLockPools
    {
        [OfflinePool("JAIL_987", 126938)]
        internal static PoolRequirement[] DeclarePools() => new[] {
            new PoolRequirement("low-security-shaman-minion", Sets.LowSecurityWing.Filter(), new[] { "SHAMAN" })
        };
    }
}
