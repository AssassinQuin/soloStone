using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class EmeraldBounty
    {
        [LeagueCard("EDR_234", 114281, StandardModule = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => {
                for (int i = 0; i < 2; i++)
                    PlayLockRules.LockHand(Generic.Draw(c), (IPlayable)s, "EDR_234e2", 2);
            }) };
        }

        [LeagueCard("EDR_234e2", 116401, StandardModule = true)]
        internal static void ConfigureLock(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = PlayLockRules.Expiry() };
        }
    }
}
