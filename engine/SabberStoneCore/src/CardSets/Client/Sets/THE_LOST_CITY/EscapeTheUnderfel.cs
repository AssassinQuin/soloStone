using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class EscapeTheUnderfel
    {
        [LeagueCard("TLC_446", 117827, StandardModule = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            QuestDefinition.Register(new QuestDefinition(117827, 6, QuestRewardKind.CardToHand, "TLC_446t"));
            QuestRules.RegisterTemporaryPlay(117827);
            card.Power = new Power();
        }

        [LeagueCard("TLC_446t", 118227, StandardModule = true)]
        internal static void Reward(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new SummonTask("TLC_446t1", SummonSide.DEFAULT) };
        }

        [LeagueCard("TLC_446t1", 120968, StandardModule = true)]
        internal static void Rift(Card card)
        {
            card.Implemented = true;
            card.Power = new Power();
        }
    }
}
