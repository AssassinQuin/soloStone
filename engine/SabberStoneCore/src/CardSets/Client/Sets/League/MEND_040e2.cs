using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class AshWorm
    {
        [LeagueCard("MEND_040e2", 123663, StandardModule = true)]
        internal static void ConfigureCondition(Card card)
        {
            card.Implemented = true;
            card.Power = new Power();
        }
    }
}
