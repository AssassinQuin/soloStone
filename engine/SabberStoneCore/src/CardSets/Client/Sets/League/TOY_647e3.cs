using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class MagtheridonUnreleased
    {

        [LeagueCard("TOY_647e3", 104969, Version = "390a9f2e253f")]
        internal static void ConfigureOvertime(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_END) {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = new CustomTask((game, controller, source, target, stack) => {
                    if (source is not Enchantment helper || helper.Target is not Minion parent
                        || parent.IsSilenced || !parent.IsDormant || parent.Controller != controller
                        || game.CurrentPlayer != controller
                        || parent.Zone != controller.BoardZone
                        || parent.AppliedEnchantments?.Contains(helper) != true) return;
                    new DamageTask(3, EntityType.ENEMIES).Process(game, controller, source, target, stack);
                })
            } };
        }
    }
}
