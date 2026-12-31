using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class TheForbiddenSequence
    {
        [StandardCard("TLC_460", 118183)]
        internal static void Configure(Card card)
        {
 card.Implemented = true;
            QuestDefinition.Register(new QuestDefinition(118183, 8, QuestRewardKind.CardToHand, "TLC_460t"));
            card.Power = new Power();
        }
    }
}
