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

        // 阿卡玛 Prime（BT_713t，dbf 57156）：6 费 6/5 传说。「Permanently Stealthed.」潜行在定义标签里；
        // 「永久」：攻击不摘——AFTER_ATTACK（TriggerSource.SELF）把潜行点回去。
        [LeagueCard("BT_713t", 57156, Version = "7c2ddfbd9308")]
        internal static void ConfigureAkamaPrime(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK) {
                    TriggerSource = TriggerSource.SELF,
                    SingleTask = new CustomTask((game, controller, source, target, stack) => source[GameTag.STEALTH] = 1)
                }
            };
        }
    }
}
