using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class Dreamwarden
    {
        [LeagueCard("EDR_256", 116674, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented = true;
            card.PoweredUpWhen(HasNonoriginal);
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => {
                var eligible = Eligible((IPlayable)s);
                if (eligible.Length == 0) return;
                Generic.Draw(c, cardToDraw: eligible[g.Random.Next(eligible.Length)]);
                Generic.AddEnchantmentBlock(g, Cards.FromId("EDR_256e"), (IPlayable)s, (IPlayable)s);
            }) };
        }
    }
}
