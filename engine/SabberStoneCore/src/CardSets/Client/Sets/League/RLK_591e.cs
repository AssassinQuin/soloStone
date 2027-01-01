using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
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
    internal static partial class BonelordFrostwhisper
    {

        // 巫妖死亡计数（RLK_591e，dbf 86615）：「Your hero dies in @ turns.」四条触发都在它身上（见上）。
        [LeagueCard("RLK_591e", 86615, Version = "ded647afe2f1")]
        internal static void ConfigureCounter(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Trigger = new MultiTrigger(
                    // 自己的回合开始：把减费附魔挂上手里每张没有的牌。
                    new Trigger(TriggerType.TURN_START) {
                        SingleTask = new CustomTask((game, controller, source, target, stack) => ApplyDiscounts(controller))
                    },
                    // 抽到牌时补挂（折扣跟整局：第一张牌还没打出去，抽到的也免费）。
                    new Trigger(TriggerType.DRAW) {
                        OwnerCondition = new SelfCondition(me => me.Controller.NumCardsPlayedThisTurn == 0),
                        SingleTask = new CustomTask((game, controller, source, target, stack) => ApplyDiscounts(controller))
                    },
                    // 打出第一张牌之后：把手里所有减费摘掉（第二张起照常收费）。
                    new Trigger(TriggerType.AFTER_PLAY_CARD) {
                        SingleTask = new CustomTask((game, controller, source, target, stack) => {
                            if (controller.NumCardsPlayedThisTurn != 1) return;
                            CostRules.RemoveEnchantment(game, DiscountDbf);
                        })
                    },
                    // 自己的回合结束：计数减一（落地那回合不计），减到 0 的回合结束消灭自己的英雄。
                    new Trigger(TriggerType.TURN_END) {
                        SingleTask = new CustomTask((game, controller, source, target, stack) => {
                            if (source[GameTag.TAG_SCRIPT_DATA_NUM_2] == game.Turn) return;
                            int left = source[GameTag.TAG_SCRIPT_DATA_NUM_1];
                            if (left > 1) { source[GameTag.TAG_SCRIPT_DATA_NUM_1] = left - 1; return; }
                            new DestroyTask(EntityType.HERO).Process(game, controller, source, null, stack);
                        })
                    })
            };
        }
    }
}
