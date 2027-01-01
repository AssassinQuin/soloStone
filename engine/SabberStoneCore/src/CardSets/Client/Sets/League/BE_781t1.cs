using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Effects;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class FetidDevourer
    {
        [LeagueCard("BE_781t1", 131169, StandardModule = true)]
        internal static void ConfigureForm(Card card)
        {
 card.Implemented=true;
            card.SetPlayRequirements(new Dictionary<PlayReq,int>());
            int blood=card[GameTag.COST_BLOOD],frost=card[GameTag.COST_FROST],unholy=card[GameTag.COST_UNHOLY];
            var steps=new List<ISimpleTask>();
            for(int i=0;i<blood;i++)
            {
                // Unpinned_FetidBattlecryChoices: rebuild each offer after deaths, before draws/summons.
                steps.Add(new SelectEntityThenContinueTask(new SelectorSpec(SelectorSource.Board,SelectorSide.Enemy,cardType:CardType.MINION)));
                steps.Add(EffectContext.Task(ctx=>{
                    if(ctx.LastChosenEntityId!=0)ctx.RunLegacy(new CustomTask((g,c,s,t,stack)=> { t.Destroy(); g.DeathProcessingAndAuraUpdate(); }),ctx.LastChosenEntityId);
                    return TaskState.COMPLETE;
                }));
            }
            if(frost>0)steps.Add(new CustomTask((g,c,s,t,stack)=>{
                for(int i=0;i<frost;i++)
                {
                    var drawn=Generic.Draw(c);
                    if(drawn!=null && drawn.Zone==c.HandZone)drawn.Cost-=3;
                }
            }));
            if(unholy>0)steps.Add(new CustomTask((g,c,s,t,stack)=>{
                var ctx=new EffectContext(g,c.Id,s.Id,stack:new TaskStack {Number=3*unholy});
                for(int i=0;i<2;i++)
                {
                    if(c.BoardZone.IsFull)continue;
                    var chosen=ctx.PickRandomCard(B14H4BEPools.Minion(),PoolCostBinding.StackNumber,DbfId);
                    if(chosen!=null)ctx.Summon(chosen.Id,s.Zone==c.BoardZone?((IPlayable)s).ZonePosition+1+i:-1);
                }
            }));
            card.Power=new Power {
                PowerTask=steps.Count==0?null:new DecisionBattlecryTask("client/"+card.Id+"/h4-v1",steps.ToArray()),
                Trigger=new Trigger(TriggerType.AFTER_PLAY_CARD) {
                    TriggerActivation=TriggerActivation.HAND,TriggerSource=TriggerSource.FRIENDLY,
                    Condition=new SelfCondition(p=>p.Card[GameTag.COST_BLOOD]+p.Card[GameTag.COST_FROST]+p.Card[GameTag.COST_UNHOLY]>0),
                    SingleTask=new CustomTask((g,c,s,t,stack)=>{
                        if(!(s is Minion minion) || minion.Zone!=c.HandZone || t==null)return;
                        int b=t.Card[GameTag.COST_BLOOD],f=t.Card[GameTag.COST_FROST],u=t.Card[GameTag.COST_UNHOLY];
                        var target=Forms.Select(Cards.FromId).SingleOrDefault(x=>x[GameTag.COST_BLOOD]==b && x[GameTag.COST_FROST]==f && x[GameTag.COST_UNHOLY]==u);
                        if(target==null)return;
                        // Unpinned transition policy: keep identity/slot, discard outside attachments and reset live costs/stats.
                        using var handBuff=g.History?g.PowerHistory.HandBuff(minion):null;
                        Generic.ChangeEntityBlock(c,minion,target,true);
                    }) }
            };
        }
    }
}
