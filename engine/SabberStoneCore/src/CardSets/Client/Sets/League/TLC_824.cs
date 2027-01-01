using SabberStoneCore.Conditions;
using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using SabberStoneCore.CardSets.Client;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class OddMap
    {
        [LeagueCard("TLC_824", DbfId, StandardModule = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new DecisionSpellTask("client/TLC_824/v1",
                new CustomTask((g, c, s, t, stack) => stack.Number = c.SetasideZone.Select(p => p.Id).DefaultIfEmpty().Max()),
                new DiscoverThenContinueTask(Filter(), recipeDbfId: DbfId),
                new CustomTask((g, c, s, t, stack) => {
                    var chosen = stack.Playables.SingleOrDefault();
                    if (chosen == null) return;
                    var others = c.SetasideZone.Where(p => p.Id > stack.Number && p.Id != chosen.Id
                        && p[GameTag.DISPLAYED_CREATOR] == s.Id).Select(p => p.Card).Distinct().ToArray();
                    Generic.AddHandPhase(c, c.SetasideZone.Remove(chosen));
                    if (chosen.Zone != c.HandZone || others.Length == 0) return;
                    Generic.AddEnchantmentBlock(g, Cards.FromId("TLC_824e"), (IPlayable)s, c);
                    var effect = c.AppliedEnchantments.Last(e => e.Card.Id == "TLC_824e");
                    PayloadRules.StoreCard(effect, 1, chosen.Card, (PayloadPolicy)0)[PayloadRules.Value] = chosen.Id;
                    foreach (var other in others) PayloadRules.StoreCard(effect, 2, other, (PayloadPolicy)0);
                })) };
        }
    }
}
