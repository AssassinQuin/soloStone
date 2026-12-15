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
    /// <summary>
    /// 白骨领主霜语（RLK_591，dbf 86317）：6 费 6/6 的中立传说随从，亡灵。卡表文本「亡语：在本局对战的剩余时间内，
    /// 每回合中你的第一张牌法力值消耗为（0）点。你的英雄会在3回合后死亡。」
    /// 规则出处（Hearthstone Wiki 的 Bonelord Frostwhisper 页，2026-12-14 下载原页读过）：卡面「Deathrattle: For the rest of
    /// the game, your first card each turn costs (0). You die in 3 turns.」；补丁记录里的关键一条：「Patch 34.4.0.233275
    /// (2026-01-13): Fixed a bug where Bonelord Frostwhisper's mana discount ended after Husk, Eternal Reaper's Deathrattle
    /// triggered.」——折扣是整局的，别的东西触发过之后也不掉。
    /// 亡语把两样东西挂到自己英雄身上（CostRules 的 Enchantment.GetInstance，手牌锁 Restrict 同一条路）：
    /// 「巫妖死亡计数」（RLK_591e）带全部触发——回合开始把减费附魔挂上手里每张没有的牌；抽到牌时补挂（No.34.4 的修法：
    /// 折扣跟整局，抽到也免费）；打出第一张牌后把手里所有减费附魔摘掉；自己的回合结束数一个数（落地那回合不计，
    /// 计数在附魔的脚本标签里，从 3 起减，减到 0 的那个回合结束消灭自己的英雄）。
    /// 「巫妖死亡诅咒减费」（RLK_591e1）挂在每张手牌上：COST −99（花费到不了 0 以下，费用出口有下限）。
    /// 「巫妖的死亡诅咒」（RLK_591e2）跟着挂上英雄，只是标记。
    /// 读法（页面上没有写从谁的回合数起）：负责人 2026-12-14 定了只数自己的回合——落地那回合不计，之后第三个自己的
    /// 回合结束英雄死。
    /// </summary>
    internal static class BonelordFrostwhisper
    {
        internal const int DbfId = 86317;

        [LeagueCard("RLK_591", DbfId, Version = "c65209e25d13")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                DeathrattleTask = new CustomTask((game, controller, source, target, stack) => {
                    var curse = Enchantment.GetInstance(controller, (IPlayable)source, controller.Hero, Cards.FromId("RLK_591e"));
                    curse[GameTag.TAG_SCRIPT_DATA_NUM_1] = 3;                     // 还剩几个自己的回合
                    curse[GameTag.TAG_SCRIPT_DATA_NUM_2] = game.Turn;             // 落地的回合（不计入）
                    curse.Power.Trigger?.Activate(curse);
                    Generic.AddEnchantmentBlock(game, Cards.FromId("RLK_591e2"), (IPlayable)source, controller.Hero);
                    // 折扣从落地那一刻起算：这一回合还没打过牌的话，手里剩下的牌立刻免费。
                    if (controller.NumCardsPlayedThisTurn == 0) ApplyDiscounts(controller);
                })
            };
        }

        // 巫妖死亡计数（RLK_591e，dbf 86615）：「Your hero dies in @ turns.」四条触发都在它身上（见上）。
        [LeagueCard("RLK_591e", 86615, Version = "9d056b6f3e60")]
        internal static void ConfigureCounter(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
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

        // 巫妖死亡诅咒减费（RLK_591e1，dbf 130009）：「Costs (0).」挂在手牌上的减费附魔（−99，出口有下限）。
        [LeagueCard("RLK_591e1", 130009, Version = "9d056b6f3e60")]
        internal static void ConfigureDiscount(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(99)) };
        }

        // 巫妖的死亡诅咒（RLK_591e2，dbf 86616）：「Your hero dies in @ turns.」挂在英雄身上的标记，没有数值。
        [LeagueCard("RLK_591e2", 86616, Version = "13e2cd5e6c32")]
        internal static void ConfigureCurse(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power();
        }

        // 手里每张牌的免费：费用覆盖层 SET 0，记在减费附魔的 dbf 名下（第一张打出后按 id 一次摘干净）。
        private const int DiscountDbf = 130009;

        private static void ApplyDiscounts(Controller controller)
        {
            foreach (Playable handCard in controller.HandZone.OfType<Playable>().ToArray())
                CostRules.AddModifier(handCard, EffectOperator.SET, 0, handCard.Game.Turn, DiscountDbf);
        }
    }
}
