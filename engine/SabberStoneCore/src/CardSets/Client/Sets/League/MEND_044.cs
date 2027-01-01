using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class TranquilClearing
    {
        [LeagueCard("MEND_044", 123483, StandardModule = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { LocationActivation = new LocationActivation {
                Target = LocationTargetKind.Minion,
                Task = new CustomTask((g, c, s, t, stack) => {
                    if (!(t is Minion minion)) return;
                    Generic.AddEnchantmentBlock(g, Cards.FromId("MEND_044e4"), (IPlayable)s, minion);
                    PlayLockRules.Sleep(minion, (IPlayable)s, "MEND_044e3");
                })
            } };
        }
    }
}
