using System.Linq;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class DisguisedExecutioner
    {
        [LeagueCard("JAIL_461", 128052, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g,c,s,t,stack) => {
                var body = (Minion)s;
                if (body.Zone != c.BoardZone) return;
                var adjacent = body.GetAdjacentMinions().Where(m => !m.Untouchable && !m.ToBeDestroyed).ToArray();
                if (adjacent.Length == 0) return;
                g.OnRandomHappened(true);
                adjacent[g.Random.Next(adjacent.Length)].ToBeDestroyed = true;
            }) };
        }
    }
}
