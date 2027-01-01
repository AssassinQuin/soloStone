using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Effects;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class ZuramatsPrison
    {
        [LeagueCard("JAIL_887", 126497, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented = true;
            card.Power = new Power {
                LocationActivation = new LocationActivation {
                    RequiresFreeSlot = true,
                    TargetCondition = (c, t) => !c.HandZone.IsEmpty,
                    Task = StateTaskList.Suspendable("b16.prison.v1", new SelectEntityThenContinueTask(),
                        new CustomTask((g, c, s, t, stack) => {
                            var chosen = stack.Playables.LastOrDefault();
                            if (chosen != null && chosen.Zone == c.HandZone)
                            {
                                Card identity = Cards.FromId(chosen.Card.Id);
                                long before = g.HistoryFacts.Query.Discards().Count();
                                Generic.DiscardBlock(c, chosen);
                                if (g.HistoryFacts.Query.Discards().Skip((int)before).Any(f => f.EntityId == chosen.Id))
                                {
                                    PayloadRules.StoreCard(s, Discards, identity, PayloadPolicy.Copy);
                                    new EffectContext(g, c.Id, s.Id).SummonAtLocation("JAIL_887t3");
                                }
                            }
                            s[GameTag.LOCATION_ACTION_COOLDOWN] = 1;
                        }))
                },
                DeathrattleTask = new CustomTask((g, c, s, t, stack) => {
                    if (c.BoardZone.IsFull) return;
                    var freed = (Minion)Entity.FromCard(c, Cards.FromId("JAIL_887t2"),
                        new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id }, c.SetasideZone);
                    foreach (var entry in PayloadRules.Entries(s, Discards))
                        PayloadRules.StoreCard(freed, Discards, entry.Card);
                    int alternate = 0;
                    int position = SummonTask.GetPosition(s, SummonSide.LEFT, 0, ref alternate);
                    Generic.RemoveFromZone(c, freed);
                    Generic.SummonBlock(g, freed, Math.Clamp(position, 0, c.BoardZone.SlotCount), s);
                })
            };
        }
    }
}
