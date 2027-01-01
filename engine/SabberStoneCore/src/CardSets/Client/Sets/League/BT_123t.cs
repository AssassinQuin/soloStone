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

        // 卡加斯 Prime（BT_123t，dbf 56656）：8 费 10/10 传说。「Rush. Whenever this attacks and kills a minion, gain 10 Armor.」
        // 突袭在定义里；「攻击并杀死随从拿 10 护甲」走 AfterAttackRules（stack.Number1 是被打目标，
        // 事件本身只有攻击者）：攻击结算完之后它已经不在场上就是被打死了。
        [LeagueCard("BT_123t", 56656, Version = "38d1b283f5d2")]
        internal static void ConfigureKargathPrime(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK) {
                    TriggerSource = TriggerSource.SELF,
                    SingleTask = AfterAttackRules.Register(56656, new CustomTask((game, controller, source, target, stack) => {
                        if (game.IdEntityDic[stack.Number1] is Minion slain && slain.Zone != slain.Controller.BoardZone)
                            new ArmorTask(10).Process(game, controller, source, null, stack);
                    }))
                }
            };
        }
    }
}
