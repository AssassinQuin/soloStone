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

        [LeagueCard("JAIL_987", 126938, StandardModule = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { LocationActivation = new LocationActivation {
                Target = LocationTargetKind.None,
                Task = new CustomTask((g, c, s, t, stack) => {
                    var selected = OfflineCardPools.Pick(g, Filter(), c.HeroClass, 126938);
                    if (selected != null) PlayLockRules.LockHand(Generic.DrawCard(c, selected), (IPlayable)s, "JAIL_987e", 0);
                })
            } };
        }
    }
}
