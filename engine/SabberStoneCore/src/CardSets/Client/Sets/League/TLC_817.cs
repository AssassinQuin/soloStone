using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class ReachEquilibrium
    {
        [LeagueCard("TLC_817", 117544, StandardModule = true, Version = "bf400fd9ca35")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            QuestDefinition.Register(new QuestDefinition(117544, 4, QuestRewardKind.CardToHand, "TLC_817t5"));
            QuestRules.RegisterGroup(117544, "TLC_817t", "TLC_817t2");
            QuestRules.RegisterHandPair("TLC_817t3", "TLC_817t4", "TLC_817t5");
            card.Power = new Power();
        }
    }
}
