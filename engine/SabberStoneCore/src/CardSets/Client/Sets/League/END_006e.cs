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
    internal static partial class Chronikar
    {
        [LeagueCard("END_006e",123974, StandardModule = true)]
        internal static void Timer(Card card)
        {
 card.Implemented = true;
            // Unpinned_ChronikarOwnTurns: each next own start grants a separate one-turn buff.
            card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_START) {
                Condition = SelfCondition.IsMyTurn,
                SingleTask = new CustomTask((g,c,s,t,stack) => {
                    Effects.Attack_N(3).ApplyTo(c.Hero,true);
                    if (--s[GameTag.TAG_SCRIPT_DATA_NUM_1] <= 0) ((Enchantment)s).Remove();
                })
            } };
        }
    }
}
