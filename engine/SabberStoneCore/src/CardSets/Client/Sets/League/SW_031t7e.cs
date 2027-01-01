using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using SabberStoneCore.Tasks;
using SabberStoneCore.Enchants;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class CommandTheElements
    {

        // 风暴召唤者（SW_031t7e，dbf 70170）：玩家效果附魔「Spells cast twice.」。挂在玩家身上，本局有效；
        // 本方施放法术时（结算之前）记上「还要再结算一遍」，收尾走引擎的重复施放流程（莱妮莎同一条路）。
        [LeagueCard("SW_031t7e", StormcallerEnchantDbfId, Version = "c76337515e01")]
        internal static void ConfigureStormcaller(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.CAST_SPELL) {
                    TriggerSource = TriggerSource.FRIENDLY,
                    FastExecution = true,
                    SingleTask = new CustomTask((game, controller, source, target, stack) =>
                    {
                        if (!(target is Spell spell)) return;
                        spell[RepeatRules.Remaining] = 1;
                        spell[RepeatRules.Origin] = source.Id;
                    })
                }
            };
        }
    }
}
