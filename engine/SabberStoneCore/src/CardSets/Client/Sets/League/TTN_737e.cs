using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Effects;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class TitanographerOsk
    {
        [LeagueCard("TTN_737e",102034, StandardModule = true)]
        internal static void Frost(Card card)
        {
            Token(card);
            card.Power = new Power {
                Aura = new Aura(AuraType.HAND,Effects.ReduceCost(3)) { Condition=SelfCondition.IsSpell },
                Trigger = new Trigger(TriggerType.CAST_SPELL) { TriggerSource=TriggerSource.FRIENDLY, FastExecution=true,
                    SingleTask=new CustomTask((g,c,s,t,stack)=>{
                        var spell=g.CurrentEventData.EventSource;
                        var grant=Cards.FromId("TTN_737e").Clone();
                        grant.Power=new Power {
                            Enchant=new Enchant(new Effect(GameTag.SPELLPOWER,EffectOperator.ADD,3)),
                            Trigger=new Trigger(TriggerType.AFTER_CAST) { TriggerSource=TriggerSource.ENCHANTMENT_TARGET,
                                SingleTask=RemoveEnchantmentTask.Task }
                        };
                        Generic.AddEnchantmentBlock(g,grant,(IPlayable)s,spell);
                        ((Enchantment)s).Remove();g.AuraUpdate();
                    }) }
            };
        }
    }
}
