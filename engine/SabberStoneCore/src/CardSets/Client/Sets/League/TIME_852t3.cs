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
    internal static partial class AzureQueenSindragosa
    {
        [LeagueCard("TIME_852t3",119525, StandardModule = true)]
        internal static void Oathstone(Card card)
        {
 card.Implemented=true; card.ConsumesHistory=true;
            card.Power=new Power { PowerTask=new CustomTask((g,c,s,t,k)=> {
                var deaths=g.HistoryFacts.Query.Deaths().Where(f=>f.ControllerId==c.Id && (f.Races.Contains(Race.DRAGON) || f.Races.Contains(Race.ALL))).ToArray();
                var ctx=new EffectContext(g,c.Id,s.Id);
                foreach(var death in deaths.ChooseNElements(deaths.Length,g.Random))
                { if(c.BoardZone.IsFull) break; ctx.Summon(death.Definition.ReadDefinition().Id); }
            }) };
        }
    }
}
