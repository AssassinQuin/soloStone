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
    internal static partial class DiscsOfNorgannon
    {
        [LeagueCard("BE_250", 129112, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => {
                DrawReplacementRules.MoveSpellsToTop(c);
                if (c.AppliedEnchantments?.Any(e => e.Card.Id == "BE_250e") != true)
                    Enchantment.GetInstance(c, (IPlayable)s, c, Cards.FromId("BE_250e"));
            }) };
        }
    }
}
