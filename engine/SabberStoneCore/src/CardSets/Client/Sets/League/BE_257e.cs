using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class ThawFromIce
    {

        [LeagueCard("BE_257e", 129976, StandardModule = true)]
        internal static void ConfigureThaw(Card card)
        {
 card.Implemented = true;
            card.CopyHandTrigger = true; card.ExpiresOnHandExit = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_END) {
                SingleTask = new CustomTask((g, c, s, t, stack) => {
                    var held = (IPlayable)((Enchantment)s).Target;
                    if (held.Zone == c.HandZone && held.Cost > 0)
                        Generic.AddEnchantmentBlock(g, Cards.FromId("BE_257e2"), held, held);
                })
            } };
        }
    }
}
