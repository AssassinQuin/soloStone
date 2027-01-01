using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class DisguisedOperator
    {
        [LeagueCard("CAP_004", 127055, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented = true;
            card.Power = new Power { DeathrattleTask = new CustomTask((g,c,s,t,stack) => {
                for (int i = 0; i < 2 && g.State != State.COMPLETE; i++) Generic.Draw(c.Opponent);
            }) };
        }
        [LeagueCard("CAP_004a", 130030, StandardModule = true)]
        [LeagueCard("CAP_004b", 130031, StandardModule = true)]
        internal static void Side(Card card)
 { card.Implemented = true; card.Power = new Power(); }
    }
}
