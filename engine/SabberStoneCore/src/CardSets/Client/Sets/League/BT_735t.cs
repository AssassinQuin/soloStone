using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class Alar
    {

        // 奥的灰烬（BT_735t，dbf 57982）：1 费 0/3。「At the start of your turn, transform this into Al'ar.」
        // TURN_START 默认只在它自己的回合开始发（引擎的 Validate）。
        [LeagueCard("BT_735t", 57982, Version = "0d16652b5aed")]
        internal static void ConfigureToken(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.TURN_START) {
                    SingleTask = new CustomTask((game, controller, source, target, stack) =>
                        new EffectContext(game, controller.Id, source.Id, target?.Id, stack).Transform(source.Id, "BT_735"))
                }
            };
        }
    }
}
