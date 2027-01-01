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
    internal static partial class HamuulRunetotem
    {
        [LeagueCard("EDR_845e1", 117403, StandardModule = true)]
        internal static void Favor(Card card)
        {
 card.Implemented=true;
            card.Power=new Power { Trigger=new Trigger(TriggerType.AFTER_CAST) {
                TriggerSource=TriggerSource.FRIENDLY,
                SingleTask=new CustomTask((g,c,s,t,stack)=>{
                    if(--s[GameTag.TAG_SCRIPT_DATA_NUM_1]>0) return;
                    s[GameTag.TAG_SCRIPT_DATA_NUM_1]=3;
                    ImbueRules.Imbue(c,s);
                }) } };
        }
    }
}
