using System;
using System.Linq;
using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class LadyAzshara
    {
        [LeagueCard("TIME_211t2",119930, StandardModule = true)]
        internal static void City(Card card)
        {
 card.Implemented=true;
            bool empowered=card.Id=="TIME_211t2t";
            card.Power=new Power { LocationActivation=new LocationActivation { Target=LocationTargetKind.Minion,
                TargetCondition=(c,t)=>t.Controller==c,RequiresFreeSlot=true,
                Task=new CustomTask((g,c,s,t,k)=> {
                    var copyStack=new TaskStack {Playables=new List<IPlayable>()};
                    new SummonCopyTask(EntityType.TARGET,addToStack:true,side:SummonSide.LEFT).Process(g,c,s,t,copyStack);
                    if(empowered && copyStack.Playables.LastOrDefault() is Minion copy)
                        Generic.AddEnchantmentBlock(g,Cards.FromId("TIME_211t2te"),(IPlayable)s,copy,copy.AttackDamage,copy.Health);
                    s[GameTag.LOCATION_ACTION_COOLDOWN]=1;
                }) } };
        }
    }
}
