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
    internal static partial class NespirahEnthralled
    {
        [LeagueCard("CATA_527t2", 122845, StandardModule = true)]
        internal static void Unshackled(Card card)
        {
 card.Implemented = true;
            card.Power = new Power { Trigger = Fel(new CustomTask((g, c, s, t, stack) => {
                var pool = OfflineCardPools.Candidates(g, c.HeroClass, Pool(), 122845)
                    .Where(candidate => candidate[(GameTag)2247] <= 0 &&
                        (candidate.ColossalAppendageIds == null || candidate.ColossalAppendageIds.Count == 0)).ToArray();
                if (pool.Length == 0) return;
                var chosen = pool[g.Random.Next(pool.Length)];
                var generated = Entity.FromCard(c, chosen, new EntityData { [GameTag.ZONE] = (int)Zone.HAND, [GameTag.DISPLAYED_CREATOR] = s.Id });
                Generic.AddHandPhase(c, generated);
                if (generated.Zone == c.HandZone)
                    CostRules.AddModifier((Playable)generated, EffectOperator.SET, 1);
            })) };
        }
    }
}
