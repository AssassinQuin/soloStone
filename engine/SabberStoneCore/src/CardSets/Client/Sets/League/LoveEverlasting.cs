using System.Linq;
using SabberStoneCore.Auras;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 真爱永恒（ETC_335）：「你每个回合使用的第一张法术牌的法力值消耗减少（2）点。此效果持续到你在你的回合中
    /// 未使用法术牌为止。」打出时给施法者挂一个持续到被摘掉为止的附魔永恒真爱（ETC_335e）。
    /// 减费是附魔上的手牌光环（写法和上游「每回合第一张法术费用为 (0)」的 DAL_609 相同）：这个回合还没打过法术时开着，
    /// 施放一个法术就关掉，下个回合开始再开。到期挂在附魔的回合结束触发上：自己的回合结束时这个回合一张法术都没打过，
    /// 附魔就摘掉（引擎在回合结束触发之后才清 CardsPlayedThisTurn，这时查得到）；打出它的那个回合它自己算打过法术。
    /// 身上已经有一个时不叠加（第二张什么都不做）。
    /// 真实游戏里它是一个展示在英雄旁边的目标（Objective），引擎的目标规则类要求数据里有它的身份标签
    /// （卡表没有），所以这里写成挂在控制者身上的附魔：效果相同，只是不在秘密区里显示。
    /// </summary>
    internal static class LoveEverlasting
    {
        internal const int DbfId = 90959;
        internal const int EnchantDbfId = 90960;
        internal const string EnchantmentId = "ETC_335e";

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 f694da9795f9）。
        [LeagueCard("ETC_335", 90959, Version = "f694da9795f9")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                PowerTask = new CustomTask((g, c, s, t, stack) => {
                    if (c.AppliedEnchantments?.Any(e => e.Card.Id == EnchantmentId) == true) return;
                    Generic.AddEnchantmentBlock(g, Cards.FromId(EnchantmentId), (IPlayable)s, c);
                })
            };
        }

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 c60fcf858783）。
        [LeagueCard("ETC_335e", 90960, Version = "c60fcf858783")]
        internal static void ConfigureEnchantment(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Aura = new SwitchingAura(AuraType.HAND, SelfCondition.SpellsPlayedThisTurn(0), TriggerType.CAST_SPELL,
                        Effects.ReduceCost(2)) { Condition = SelfCondition.IsSpell },
                Trigger = new Trigger(TriggerType.TURN_END) {
                    Condition = SelfCondition.NotPlayedAnySpellThisTurn,
                    SingleTask = RemoveEnchantmentTask.Task
                }
            };
        }
    }
}
