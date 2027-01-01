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
        [LeagueCard("JAIL_875", DbfId, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.AFTER_ATTACK) {
                TriggerSource = TriggerSource.HERO,
                SingleTask = AfterAttackRules.Register(DbfId,
                    new DiscoverThenContinueTask(Filter(), recipeDbfId: DbfId),
                    new CustomTask((g, c, s, t, stack) => {
                        var chosen = stack.Playables.LastOrDefault();
                        if (chosen == null) return;
                        using (c.HandZone.DeferCardStateEntry())
                        {
                            Generic.AddHandPhase(c, c.SetasideZone.Remove(chosen));
                            if (chosen.Zone == c.HandZone)
                                Generic.AddEnchantmentBlock(g, Cards.FromId("JAIL_875e"), (IPlayable)s, chosen, stack.Number);
                        }
                    }))
            } };
        }
    }
}
