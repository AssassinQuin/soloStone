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
        [LeagueCard("BE_327t",129236, StandardModule = true)]
        internal static void Summons(Card card)
        {
 card.Implemented=true;
            card.Power=new Power { PowerTask=new CustomTask((g,c,s,t,stack)=>{
                var context=new EffectContext(g,c.Id,s.Id);
                for(int i=0;i<2;i++)
                {
                    var chosen=context.PickRandomCard(Pool,recipeDbfId:129236);
                    if(chosen!=null) context.Summon(chosen.Id);
                }
            }) };
        }
    }
}
