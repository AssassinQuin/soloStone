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
        private static readonly string[] Boons={"TIME_619e","TIME_619e2","TIME_619e3"};
        private static readonly string[] Pacts={"TIME_619e4","TIME_619e5","TIME_619e6"};
        private static readonly GameTag[] Keywords={GameTag.TAUNT,GameTag.LIFESTEAL,GameTag.RUSH};
        private static OfflinePoolFilter Filter()=>OfflinePoolFilter.Random(type:CardType.MINION);
        [OfflinePool("TIME_619",120183)]
        internal static PoolRequirement[] Pools()=>new[]{new PoolRequirement("bwonsamdi-exact-cost",Filter(),new[]{"DEATHKNIGHT"},PoolCostBinding.StackNumber,ordinaryCost:4,allowThinExactCost:true, destination: PoolDestination.Summon)};
        private static int Cost(Controller c)=>4+2*(c.AppliedEnchantments?.Count(e=>Boons.Contains(e.Card.Id))??0);
        private static int DisplayCost(IPlayable p)=>Cost(p.Controller);
        private static ISimpleTask[] Choice()=>new ISimpleTask[] {
            new DiscoverThenContinueTask("TIME_619t3","TIME_619t4","TIME_619t5"),
            new CustomTask((g,c,s,t,k)=> {
                var picked=k.Playables.FirstOrDefault(); if(picked==null) return;
                int index=picked.Card.Id.Last()-'3';
                Generic.AddEnchantmentBlock(g,Cards.FromId(Boons[index]),(IPlayable)s,c);
            }) };
    }
}
