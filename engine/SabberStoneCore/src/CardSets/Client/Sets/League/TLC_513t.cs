using System.Linq;
using SabberStoneCore.Enchants;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class LieInWait
    {
        [LeagueCard("TLC_513t", 117224, StandardModule = true)]
        internal static void ConfigureHero(Card card)
        {
 card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => {
                if (c.AppliedEnchantments?.Any(e => e.Card.Id == "TLC_513e2") != true)
                {
                    var effect = Enchantment.GetInstance(c, (IPlayable)s, c, Cards.FromId("TLC_513e2"));
                    effect.Power.Trigger.Activate(effect);
                }
                for (int i = 0; i < 2 && !c.BoardZone.IsFull; i++)
                    Generic.SummonBlock(g, (Minion)Entity.FromCard(c, Cards.FromId("TLC_513t2")), -1, s);
            }) };
        }
    }
}
