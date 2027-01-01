using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class MirrexTheCrystalline
    {
        [LeagueCard("DINO_407", 118481, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented = true;
            card.Power = new Power { HandEntryTask = new CustomTask((g, c, s, t, stack) =>
                HandProgressRules.EnrollHeldForm((IPlayable)s, "DINO_407e")) };
        }
    }
}
