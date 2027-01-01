using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class TheRatKing
    {

        [LeagueCard("SW_323e", 64982, Version = "82bace9a65bf")]
        internal static void ConfigureSlumber(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.DEATH) {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = new CustomTask((game, controller, source, target, stack) => {
                    // 触发挂在 Make 建的 helper 附魔上：parent 是睡着的那只本体，计数随它走。
                    if (!(source is Enchantment helper) || !(helper.Target is Minion parent)
                        || parent.IsSilenced || !parent.IsDormant || parent.Controller != controller
                        || parent.Zone != controller.BoardZone || !controller.BoardZone.Slots.Contains(parent)
                        || parent.AppliedEnchantments?.Contains(helper) != true) return;
                    parent[SlumberDeaths] = parent[SlumberDeaths] + 1;
                    if (parent[SlumberDeaths] >= SlumberDeathsNeeded) DormantRules.Awaken(parent);
                })
            } };
        }
    }
}
