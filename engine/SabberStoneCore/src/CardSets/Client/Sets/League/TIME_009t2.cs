using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class GelbinOfTomorrow
    {
        [LeagueCard("TIME_009t2", 119920, StandardModule = true)]
        internal static void ConfigureMekkatorque(Card card) => AuraSpellRules.Declare(card, effect:
            new CustomTask((g, c, s, t, stack) => {
                var candidates = c.BoardZone.Interactable.Where(m => !m.Untouchable && !m.IsDead).ToArray();
                if (candidates.Length == 0) return;
                var chosen = candidates[g.Random.Next(candidates.Length)];
                Generic.AddEnchantmentBlock(g, Cards.FromId("TIME_009t2e"), (IPlayable)s, chosen);
                chosen.HasDivineShield = true;
            }));
    }
}
