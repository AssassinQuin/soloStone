using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Triggers;
using SabberStoneCore.Tasks.SimpleTasks;
namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class MedivhTheHallowed
    {
        [LeagueCard("TIME_890t",120064, StandardModule = true)]
        internal static void ConfigureAtiesh(Card card)
        {
            card.Implemented=true;
            card.Power=new Power {
                Aura=new AdaptiveCostEffect(s=>0,EffectOperator.SET,new SelfCondition(s=>s.Controller.BoardZone.AnyInteractable(m=>m.Card.Id=="TIME_890"))),
                Trigger=new Trigger(TriggerType.EQUIP_WEAPON) { TriggerSource=TriggerSource.SELF,
                    SingleTask=new CustomTask((g,c,s,t,stack)=>new Aura(AuraType.CONTROLLER,
                        new Effect(GameTag.SPELLPOWER_DOUBLE,EffectOperator.ADD,1)).Activate((IPlayable)s)) } };
        }
    }
}
