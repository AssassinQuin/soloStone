using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class AshWorm
    {
        [LeagueCard("MEND_040", 123472, StandardModule = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Dormant = new DormantDefinition(null, "MEND_040e2", awakenCondition: SelfCondition.IsBoardFull);
            card.Power = new Power();
        }
        [LeagueCard("MEND_040e2", 123663, StandardModule = true)]
        internal static void ConfigureCondition(Card card)
        {
            card.Implemented = true;
            card.Power = new Power();
        }
    }
}
