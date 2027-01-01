using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class Magmaw
    {

        [LeagueCard("CATA_550t", 122866, StandardModule = true)]
        internal static void ConfigureBody(Card card)
        {
 card.Implemented = true;
            card.Power = new Power { DeathrattleTask = new CustomTask((g, c, s, t, stack) => {
                var candidates = c.BoardZone.Interactable.Where(m => !m.ToBeDestroyed).ToArray();
                if (candidates.Length == 0) return;
                var recipient = candidates[g.Random.Next(candidates.Length)]; g.OnRandomHappened(true);
                Generic.AddEnchantmentBlock(g, Cards.FromId("CATA_550e1"), (IPlayable)s, recipient);
            }) };
        }
    }
}
