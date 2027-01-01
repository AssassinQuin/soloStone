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
        [LeagueCard("BE_327te",134937, StandardModule = true)]
        internal static void DiscountActor(Card card)
        {
 card.Implemented=true;
            card.Power=new Power { Aura=new Aura(AuraType.HAND,Effects.ReduceCost(4)) {
                Condition=SelfCondition.IsSpell, RemoveTrigger=(TriggerType.CAST_SPELL,null) } };
        }
    }
}
