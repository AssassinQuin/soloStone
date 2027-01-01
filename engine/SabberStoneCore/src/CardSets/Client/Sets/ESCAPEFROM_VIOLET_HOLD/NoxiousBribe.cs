using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Effects;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class NoxiousBribe
    {
        internal static OfflinePoolFilter Filter() => OfflinePoolFilter.Discover(keyword: GameTag.CHOOSE_ONE);
    }
}

namespace SabberStoneCore.CardSets.Client
{
    internal static class B17TargetingConditionsPools
    {
        [OfflinePool("JAIL_861", 126054)]
        internal static PoolRequirement[] Declare() => new[] {
            new PoolRequirement("noxious-bribe-choose-one", Sets.NoxiousBribe.Filter(), new[] { "DRUID" }) };
    }
}
