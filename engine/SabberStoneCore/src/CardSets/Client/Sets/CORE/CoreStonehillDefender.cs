using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class CoreStonehillDefender
    {
        [LeagueCard("Core_UNG_072", 112923, StandardModule = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => CoreIdentityPools.Discover(g, c, s, 112923, CoreIdentityPools.Taunt())) };
        }
    }
}
