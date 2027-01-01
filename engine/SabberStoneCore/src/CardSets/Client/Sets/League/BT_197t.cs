// 铁锈特使拉斯维克斯的亡语和九种终极传说随从的效果。
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class EnvoyRustwix
    {

        // 圣物守卫 Prime（BT_197t，dbf 57172）：7 费 6/8 传说。「Taunt, Lifesteal. Elusive on your opponent's turn.」
        // 嘲讽、吸血在定义里；「对手的回合无法被选中」：自己的回合结束点亮 ELUSIVE（标签 1211，引擎枚举没有这个名字），
        // 自己的回合开始摘掉。ELUSIVE 的拦选在引擎的目标表里（CanBeTargetedBy）。
        [LeagueCard("BT_197t", 57172, Version = "2aa6efa2bcf0")]
        internal static void ConfigureReliquaryPrime(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Trigger = new MultiTrigger(
                    new Trigger(TriggerType.TURN_END) {
                        SingleTask = new CustomTask((game, controller, source, target, stack) => source[Elusive] = 1)
                    },
                    new Trigger(TriggerType.TURN_START) {
                        SingleTask = new CustomTask((game, controller, source, target, stack) => source[Elusive] = 0)
                    },
                    // 定义行里 ELUSIVE 常亮（1211=1）：入场那一刻在自己的回合，先摘掉。
                    new Trigger(TriggerType.AFTER_SUMMON) {
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = new CustomTask((game, controller, source, target, stack) => source[Elusive] = 0)
                    })
            };
        }
    }
}
