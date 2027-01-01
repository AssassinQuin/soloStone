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
    internal static partial class MuradinHighKing
    {
        [LeagueCard("TIME_209t2e",121003, StandardModule = true)]
        internal static void AvatarBuff(Card card)
        {
            card.Implemented=true;
            card.Power=new Power { Enchant=new Enchant(Effects.Attack_N(2)) { IsOneTurnEffect=true },
                Trigger=new Trigger(TriggerType.AFTER_ATTACK) { TriggerSource=TriggerSource.ENCHANTMENT_TARGET,
                    SingleTask=new DamageTask(2,EntityType.ENEMIES) } };
        }
    }
}
