using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class CursedChains
    {
        [LeagueCard("CATA_496e",130559, StandardModule = true)]
        internal static void Lease(Card card)
        {
 card.Implemented=true;
            card.Power=new Power { Trigger=new Trigger(TriggerType.TURN_END) { EitherTurn=true,
                SingleTask=new CustomTask((g,c,s,t,stack)=>TemporaryRules.ControlEnd((Enchantment)s)) } };
        }
    }
}
