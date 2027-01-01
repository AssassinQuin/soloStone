using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class GodfatherKazakus
    {
        [LeagueCard("CAP_405t6",132850, StandardModule = true)]
        internal static void Contract(Card card) => ConfigurePart(card,new CustomTask((g,c,s,t,stack) => {
            for(int i=0;i<3;i++) {
                var picked=OfflineCardPools.Pick(g,Minions(),c.HeroClass,127067, PoolDestination.Summon);
                if(picked!=null) new SummonTask(picked.Id).Process(g,c,s,t,stack);
            }
        }));
    }
}
