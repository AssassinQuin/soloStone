using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Tasks;
using SabberStoneCore.Triggers;


namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 阳光汲取者莱妮莎（VAC_507）：「潜行者游客。你的法力值消耗小于或等于（2）点的法术会施放两次。」
    /// 「潜行者游客」是组牌规则（套牌里可以放潜行者牌），对局里没有行为；狂野联赛的对局不检查职业，所以这里没有东西要配。
    /// 「会施放两次」：本方从手里打出费用不超过 2 的法术时（CAST_SPELL 触发，法术结算之前），给它记上「还要再结算一遍」
    /// （RepeatRules.Remaining / Origin）。之后的收尾走引擎自己的重复施放流程，和「下一张法术施放两次」那几张牌同一条路：
    /// 原来的那一次结算完，同一个目标再施放一次（算 Repeat 施放）。
    /// 费用看实际付的（TAG_LAST_KNOWN_COST_IN_HAND），所以被减到 2 的 3 费法术也算。
    /// 奥秘、任务不走这条收尾流程，所以不会「施放两次」（本来第二次也只会因为同名而失败）。
    /// </summary>
    internal static class SunsapperLynessa
    {
        internal const int DbfId = 105682;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 c30280b957e0）。
        [LeagueCard("VAC_507", 105682, Version = "c30280b957e0")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.CAST_SPELL) {
                    TriggerSource = TriggerSource.FRIENDLY,
                    FastExecution = true,
                    SingleTask = new CustomTask(MarkToCastTwice)
                }
            };
        }

        private static void MarkToCastTwice(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is Spell spell) || spell[GameTag.TAG_LAST_KNOWN_COST_IN_HAND] > 2) return;
            spell[RepeatRules.Remaining] = 1;
            spell[RepeatRules.Origin] = source.Id;
        }
    }
}
