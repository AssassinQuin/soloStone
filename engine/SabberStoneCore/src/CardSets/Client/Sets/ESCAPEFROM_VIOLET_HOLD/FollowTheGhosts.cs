using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class FollowTheGhosts
    {
        private static ISimpleTask Payload() => new CustomTask((g, c, s, t, stack) => {
            new SummonTask("CAP_802t", SummonSide.SPELL).Process(g, c, s, t, stack);
            FollowRules.Handoff((IPlayable)s, "CAP_802e1");
        });
    }
}
