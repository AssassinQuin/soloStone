using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class WelcomeHome
    {
        [LeagueCard("TIME_EVENT_997", 123416, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented = true;
            card.PlayAvailabilityPredicate = (c, _) => LocationRules.ReopenTargets(c).Length != 0;
            card.Power = new Power { BattlecryLocationTarget = LocationTargetKind.Location,
                PowerTask = new CustomTask((g,c,s,t,stack) => {
                    // Character-only legacy spell dispatch retains a location target on the source entity.
                    var target = t as BoardObject ?? (g.IdEntityDic.TryGetValue(((IPlayable)s).CardTarget, out var e) ? e as BoardObject : null);
                    if (target == null && ((IPlayable)s).CardTarget == 0) {
                        var locations = LocationRules.ReopenTargets(c);
                        if (locations.Length != 0) target = locations[g.Random.Next(locations.Length)];
                    }
                    if (!LocationRules.ValidReopenTarget(c, target)) return;
                    LocationRules.Reopen(target);
                    Generic.AddEnchantmentBlock(g, Cards.FromId("TIME_EVENT_997e"), (IPlayable)s, target);
                    if (s[GameTag.PREMIUM] != 0) target.AppliedEnchantments.Last(e => e.Card.Id == "TIME_EVENT_997e")[GameTag.PREMIUM] = s[GameTag.PREMIUM];
                }) };
        }
    }
}
