using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class EscapeTheUnderfel
    {
        [LeagueCard("TLC_446", 117827, StandardModule = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            QuestDefinition.Register(new QuestDefinition(117827, 6, QuestRewardKind.CardToHand, "TLC_446t"));
            QuestRules.RegisterTemporaryPlay(117827);
            card.Power = new Power();
        }
    }
}
