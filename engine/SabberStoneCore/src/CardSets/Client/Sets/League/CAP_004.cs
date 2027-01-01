using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class DisguisedOperator
    {
        [LeagueCard("CAP_004", 127055, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented = true;
            card.Power = new Power { DeathrattleTask = new CustomTask((g,c,s,t,stack) => {
                for (int i = 0; i < 2 && g.State != State.COMPLETE; i++) Generic.Draw(c.Opponent);
            }) };
        }
    }
}
