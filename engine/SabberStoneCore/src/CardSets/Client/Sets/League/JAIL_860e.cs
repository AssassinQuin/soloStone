using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class ChefNethrek
    {
        [LeagueCard("JAIL_860e",126046, StandardModule = true)]
        internal static void Timer(Card card)
        {
 card.Implemented=true;
            card.Power=new Power { Trigger=new Trigger(TriggerType.TURN_END) {
                SingleTask=new CustomTask((g,c,s,t,stack)=>{
                    if(!TurnQueueRules.Tick(s,atEnd:true)) return;
                    int oldMaximum=c.BaseMana;c.BaseMana=10;g.Facts.BaseManaChanged(c,oldMaximum,s);c.UsedMana=0;c.TemporaryMana=0;c.OverloadLocked=0;
                    ((Enchantment)s).Remove();
                }) } };
        }
    }
}
