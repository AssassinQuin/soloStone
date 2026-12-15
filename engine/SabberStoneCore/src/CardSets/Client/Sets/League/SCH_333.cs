using System;
using System.Linq;
using SabberStoneCore.Enchants;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 自然研习（SCH_333，dbf 59163）：1 费德鲁伊自然法术，卡表文本「发现一张法术牌。你的下一张法术牌
    /// 法力值消耗减少（1）点。」
    /// 规则出处（Hearthstone Wiki 的 Nature Studies 页，2026-12-15 下载原页读过）：卡面即全部；
    /// 20.2 补丁是自然学派入表，行为改动只有 18.4 一条 Notes：「自然研习的法力减费在被反制时清除」。
    /// 发现走 DecisionSpellTask（选择开着时打出的收尾等答案），法术池用 CoreCostPools.Spell()，
    /// 离线池声明见 CoreCostPools.Declarations 的 "SCH_333" 行。减费挂在控制器附魔 SCH_333e
    /// （手牌法术 -1 光环，任一己方法术打出时移除）——同伊利达雷研习（CORE_YOP_001）的现成形状；
    /// 18.4 那条「被反制也清除」走的就是 PLAY_CARD 这个打出事件本身：反制的结算记在打出之后
    /// （AV_113 的反制实现同一路径），打出事件发生附魔即移除。
    /// </summary>
    internal static class NatureStudies
    {
        internal const int DbfId = 59163;
        internal const int EnchantDbfId = 60329;
        internal const string EnchantId = "SCH_333e";

        /// <summary>发现选择的挂起配方键，模块名带版本（全局登记、一次一份）。</summary>
        private const string RecipeKey = "league/sch-333/v1";

        [LeagueCard("SCH_333", DbfId, Version = "0371191dc5e6")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new DecisionSpellTask(RecipeKey,
                new DiscoverThenContinueTask(CoreCostPools.Spell(), recipeDbfId: DbfId),
                new CustomTask((g, c, s, t, stack) => {
                    foreach (var chosen in stack.Playables)
                    {
                        Generic.RemoveFromZone(c, chosen);
                        Generic.AddHandPhase(c, chosen);
                    }
                    stack.Playables.Clear();
                }),
                new AddEnchantmentTask(EnchantId, EntityType.CONTROLLER)) };
        }

        [LeagueCard(EnchantId, EnchantDbfId, Version = "9ccc2d6fa3de")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                Aura = new SabberStoneCore.Auras.Aura(SabberStoneCore.Auras.AuraType.HAND,
                    SabberStoneCore.Enchants.Effects.ReduceCost(1)) {
                    Condition = new SabberStoneCore.Conditions.SelfCondition(p => p.Card.Type == CardType.SPELL)
                },
                Trigger = new SabberStoneCore.Triggers.Trigger(SabberStoneCore.Enums.TriggerType.PLAY_CARD) {
                    TriggerSource = SabberStoneCore.Enums.TriggerSource.FRIENDLY,
                    Condition = new SabberStoneCore.Conditions.SelfCondition(p => p.Card.Type == CardType.SPELL),
                    SingleTask = SabberStoneCore.Tasks.SimpleTasks.RemoveEnchantmentTask.Task
                }
            };
        }
    }
}
