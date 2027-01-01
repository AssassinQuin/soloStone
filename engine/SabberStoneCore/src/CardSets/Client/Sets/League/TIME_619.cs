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
    internal static partial class TalanjiOfTheGraves
    {
        [LeagueCard("TIME_619",120183, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented=true; card.ConsumesHistory=true;
            card.ExcludedFromGeneration = true; // 生成排除：客户端 tag 2936（Fabled 特殊卡不生成）。
            var start=new CustomTask((g,c,s,t,k)=> {
                var ctx=new EffectContext(g,c.Id,s.Id);
                if(g.HistoryFacts.Query.Deaths().Any(f=>f.ControllerId==c.Id && f.DefinitionKnown && f.Definition.ReadDefinition().Id=="TIME_619t"))
                    ctx.Summon("TIME_619t");
                else ctx.DrawWhere(p=>p.Card.Id=="TIME_619t");
            });
            card.Power=new Power { PowerTask=new DecisionBattlecryTask("client/TIME_619/v1",new ISimpleTask[]{start}.Concat(Choice()).ToArray()) };
        }
    }
}
