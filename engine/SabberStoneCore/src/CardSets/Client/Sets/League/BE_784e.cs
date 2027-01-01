using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class DoomsdayPrepper
    {
        // TIME_021 has no exported helper. Titan Bane has exactly the required text and lifetime.
        [LeagueCard("BE_784e", 132912, StandardModule = true)]
        internal static void ConfigureImmunity(Card card)
        {
 card.Implemented = true;
            card.Power = new Power {
                Aura = new Aura(AuraType.ATTACHED, new Effect(GameTag.IMMUNE, EffectOperator.ADD, 1)),
                Trigger = new Trigger(TriggerType.TURN_START) {
                    TriggerSource = TriggerSource.FRIENDLY, RemoveAfterTriggered = true,
                    SingleTask = RemoveEnchantmentTask.Task
                }
            };
        }
    }
}
