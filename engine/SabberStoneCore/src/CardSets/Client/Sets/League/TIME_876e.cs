using System.Linq;
using SabberStoneCore.Conditions;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class Shapeshifter
    {
        [LeagueCard("TIME_876e", 119842, StandardModule = true)]
        internal static void ConfigureRecurrence(Card card)
        {
 card.Implemented = true;
            card.CopyHandTrigger = true; card.ExpiresOnHandExit = true;
            card.Power = new Power { RetainInHeldForm = true,
                Enchant = new Enchant(GameTag.SHIFTING_MINION, EffectOperator.SET, 1),
                Trigger = TurnStart(TriggerActivation.PLAY) };
        }
    }
}
