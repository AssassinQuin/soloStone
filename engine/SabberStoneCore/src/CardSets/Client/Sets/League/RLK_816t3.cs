using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class SisterSvalna
    {

        [LeagueCard("RLK_816t3", 85059, Version = "cee87a916e9a")]
        internal static void ConfigureVision(Card card)
        {
            card.Implemented = true;
            card.Tags[ReturnToHand] = 1;
            card.Power = new Power {
                PowerTask = new DiscoverTask(CardType.SPELL, CardClass.INVALID,
                    (GameTag.SPELL_SCHOOL, RelaSign.EQ, LeagueSpellSchool.Shadow), ChoiceAction.HAND)
            };
        }
    }
}
