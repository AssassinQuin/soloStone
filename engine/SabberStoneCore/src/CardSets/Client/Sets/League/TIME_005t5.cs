using SabberStoneCore.Identity;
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
    internal static partial class TimethiefRafaam
    {
        [LeagueCard("TIME_005t5",119444, StandardModule = true)]
        internal static void Mindflayer(Card card)
        {
 card.Implemented=true;
            PoweredUp.Register(card,HoldingOther);
            card.Power=new Power { PowerTask=new CustomTask((g,c,s,t,k)=> {
                if(HoldingOther((IPlayable)s)) new SummonCopyTask(EntityType.SOURCE).Process(g,c,s,t,k);
            }) };
        }
    }
}
