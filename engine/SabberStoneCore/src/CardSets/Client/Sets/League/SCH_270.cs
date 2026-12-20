using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using SabberStoneCore.Actions;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 始生研习（SCH_270，dbf 59213）：1 费法术（法师/萨满双职业，通灵学园，奥术学派）。
    /// 卡表文本「<b>发现</b>一张<b>法术伤害</b>随从牌。你的下一张<b>法术伤害</b>随从牌法力值消耗减少（1）点。」
    /// 规则出处（Hearthstone Wiki 的 Primordial Studies 页，2026-12-20 下载原页读过）：卡面「Discover a Spell Damage
    /// minion. Your next one costs (1) less.」；页面没有备注一节，改动记录里 20.0 只是补奥术学派、
    /// 31.4 只是拆双职业组，27.4.2 的修复（Sif 的费用没被它减）与本卡实现无关。
    /// 「发现一张法术伤害随从牌」走引擎的按标签发现（DiscoverTask：随从、SPELLPOWER ≥ 1，选中进手牌）。
    /// 「你的下一张法术伤害随从牌法力值消耗减少（1）点」是本卡自己的附魔 SCH_270e（「Your next Spell Damage
    /// minion costs (1) less.」，dbf 59700，行在联赛 facts 里）：施放时发现之后挂到玩家身上，写法照月蚀的
    /// 减费附魔 DMF_057o（HAND 手牌光环 ReduceCost(1)、RemoveTrigger = 打出随从时撤）——正在被打出的那张
    /// 也吃到减费（出牌路径先算费用、后发事件）；条件是「法术伤害随从」（SPELLPOWER ≥ 1，与发现同一口径），
    /// 打出一张法术伤害随从整个撤掉， summon 的不算（PLAY_MINION 只在手里出牌的路上发）。
    /// 减费没有「本回合」字样，附魔常驻到被消费（行的标签里也确实没有一回合效果 338）。
    /// </summary>
    internal static class PrimordialStudies
    {
        internal const int DbfId = 59213;
        internal const string EnchantId = "SCH_270e";

        [LeagueCard("SCH_270", DbfId, Version = "acd3a8bb7c8e")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                PowerTask = ComplexTask.Create(
                    new DiscoverTask(CardType.MINION, CardClass.INVALID,
                        (GameTag.SPELLPOWER, RelaSign.GEQ, 1), ChoiceAction.HAND),
                    new AddEnchantmentTask(EnchantId, EntityType.CONTROLLER))
            };
        }
    }

    // 符文研习（SCH_270e，dbf 59700）：附魔「Your next Spell Damage minion costs (1) less.」。
    // 挂在玩家身上，手牌光环把法术伤害随从牌便宜 (1)；打出一张法术伤害随从时整个撤掉
    // （DMF_057o 同一条写法）。没有「本回合」，行里也没有一回合效果标签，常驻到被消费。
    internal static class RunicStudies
    {
        [LeagueCard("SCH_270e", 59700, Version = "ef57ca085860")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                Aura = new Aura(AuraType.HAND, Effects.ReduceCost(1)) {
                    Condition = new SelfCondition(p => p is Minion && p[GameTag.SPELLPOWER] >= 1),
                    RemoveTrigger = (TriggerType.PLAY_MINION,
                        new SelfCondition(p => p[GameTag.SPELLPOWER] >= 1))
                }
            };
        }
    }
}
