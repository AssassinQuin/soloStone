using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class TomeTranslator
    {
        [LeagueCard("BE_327",129235, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented=true;
            card.Power=new Power {
                HandEntryTask=new CustomTask((g,c,s,t,stack)=>{
                    s[Selected]=Cards.FromId(Forms[g.Random.Next(Forms.Length)]).AssetId;
                    s[GameTag.TAG_SCRIPT_DATA_NUM_1]=2;
                    TurnQueueRules.Arm(s,c,2);
                }),
                Trigger=new Trigger(TriggerType.TURN_START) { TriggerActivation=TriggerActivation.HAND,
                    SingleTask=new CustomTask((g,c,s,t,stack)=>{
                        if (s.Zone!=c.HandZone) return;
                        bool due=TurnQueueRules.Tick(s);
                        s[GameTag.TAG_SCRIPT_DATA_NUM_1]=s[(GameTag)32801];
                        if(due) Reveal((IPlayable)s);
                    }) },
                PowerTask=new CustomTask((g,c,s,t,stack)=>{
                    var revealed=Reveal((IPlayable)s);
                    revealed.Power.PowerTask.Process(g,c,revealed,t,stack);
                }) };
        }
    }
}
