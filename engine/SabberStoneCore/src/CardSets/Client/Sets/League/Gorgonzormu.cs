using System;
using SabberStoneCore.Enchants;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.RandomPools;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 戈贡佐姆（VAC_955，dbf 108346）：3 费 3/3。
    /// 「战吼：获取一张法力值消耗为（2）的奶酪。奶酪可以召唤三个法力值消耗为（1）的随从，且每回合都会升级。」
    /// 奶酪（VAC_955t，2 费法术）进手牌。施放时召唤 3 个随机随从，费用 = 1 + 升级次数（上限 10）；
    /// 奶酪在手牌里时，每到持有者的回合开始升一级（TAG_SCRIPT_DATA_NUM_1 记升级次数，封顶 9）。
    /// 随机随从照引擎的同费牌池（MatchRandomPool.MinionsOfCost）挑；那个费用没有随从时这轮就不再召唤。
    /// </summary>
    internal static class Gorgonzormu
    {
        internal const int DbfId = 108346;
        internal const int CheeseDbfId = 109395;   // VAC_955t：美味奶酪

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 e6c5cd954b43）。
        [LeagueCard("VAC_955", 108346, Version = "e6c5cd954b43")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                PowerTask = new CustomTask((g, c, s, t, k) =>
                    new EffectContext(g, c.Id, s.Id, t?.Id, k).AddToHand("VAC_955t"))
            };
        }

        // VAC_955t：美味奶酪。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 47ed09f56968）。
        [LeagueCard("VAC_955t", 109395, Version = "47ed09f56968")]
        internal static void ConfigureCheese(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                PowerTask = new CustomTask(SummonThree),
                Trigger = new Trigger(TriggerType.TURN_START) {
                    TriggerActivation = TriggerActivation.HAND,
                    SingleTask = new CustomTask((g, c, s, t, k) => {
                        if (s[Level] < 9) s[Level]++;
                    })
                }
            };
        }

        /// <summary>升级次数记在奶酪自己身上的槽位。</summary>
        private const GameTag Level = GameTag.TAG_SCRIPT_DATA_NUM_1;

        private static void SummonThree(Game game, Controller controller, IEntity source,
            IPlayable target, TaskStack stack)
        {
            var ctx = new EffectContext(game, controller.Id, source.Id, target?.Id, stack);
            int level = Math.Min(10, source[Level] + 1);
            for (int i = 0; i < 3 && !controller.BoardZone.IsFull; i++)
            {
                if (!MatchRandomPool.For(game).TryMinionsOfCost(level, out var pool) || pool.Count == 0) return;
                Card card = pool[game.Random.Next(pool.Count)];
                game.OnRandomHappened(pool.Count > 1);
                ctx.Summon(card.Id);
            }
        }
    }
}
