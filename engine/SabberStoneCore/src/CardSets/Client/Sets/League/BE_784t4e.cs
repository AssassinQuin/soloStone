using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Costs;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class YshaarjTitanBane
    {
        [LeagueCard("BE_784t4e",132131, StandardModule = true)]
        internal static void Domain(Card card) {
            Token(card); card.Power = new Power { Aura = new Aura(AuraType.HAND,Effects.ReduceCost(5)),
                Trigger = new Trigger(TriggerType.PLAY_CARD) { TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = RemoveEnchantmentTask.Task } };
        }
    }
}
