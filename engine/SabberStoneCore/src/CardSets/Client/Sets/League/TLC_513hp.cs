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
        [LeagueCard("TLC_513hp", 119197, StandardModule = true)]
        internal static void ConfigureHeroPower(Card card)
        {
 card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => {
                for (int i = 0; i < 2; i++)
                {
                    var eligible = c.DeckZone.Where(p => !g.HistoryFacts.Query.StartedInDeck(p.Id, c.Id)).ToArray();
                    if (eligible.Length == 0) break;
                    Generic.Draw(c, eligible.Length == 1 ? eligible[0] : eligible[g.Random.Next(eligible.Length)]);
                }
            }) };
        }
    }
}
