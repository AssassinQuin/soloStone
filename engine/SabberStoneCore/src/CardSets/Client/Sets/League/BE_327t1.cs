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
        [LeagueCard("BE_327t1",131120, StandardModule = true)]
        internal static void Discount(Card card)
        {
 card.Implemented=true;
            card.Power=new Power { PowerTask=new CustomTask((g,c,s,t,stack)=>
                Generic.AddEnchantmentBlock(g,Cards.FromId("BE_327te"),(IPlayable)s,c)) };
        }
    }
}
