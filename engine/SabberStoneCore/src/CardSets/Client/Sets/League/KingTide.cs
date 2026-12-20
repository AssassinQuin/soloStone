using System;
using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Auras;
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
    /// 海潮之王泰德（VAC_524，dbf 106375）：4 费随从。「战吼：直到你的下个回合结束，双方玩家的
    /// 法术的法力值消耗为（5）点。」双方手上各挂一张费用附魔：VAC_524e 管自己的手牌（HAND）、
    /// VAC_524e2 管对面的手牌（OP_HAND），都是 SetCost(5) 只作用法术。附魔的移除时机是
    /// 「施放者的下一个回合结束」：挂上时把施放回合记在附魔的私有标签上，回合结束触发的
    /// OwnerCondition 要求「是施放者的回合结束、且不是施放当时那个回合」。
    /// </summary>
    internal static class KingTide
    {
        internal const int DbfId = 106375;
        internal const int HandEnchantmentDbfId = 106376;        // VAC_524e 己方手牌法术 5 费
        internal const int OpponentHandEnchantmentDbfId = 109149; // VAC_524e2 对面手牌法术 5 费

        /// <summary>附魔挂上时所在的回合（私有标签，随附魔实体保存）。</summary>
        private const GameTag CastTurn = (GameTag)32561;

        /// <summary>移除条件：施放者的回合结束、且不是施放当时的回合。</summary>
        private static readonly SelfCondition ExpireAtMyNextTurnEnd = new SelfCondition(me =>
            me.Controller == me.Game.CurrentPlayer && me[CastTurn] != me.Game.Turn);

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 b2b0b2e78b0a）。
        [LeagueCard("VAC_524", 106375, Version = "b2b0b2e78b0a")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = StateTaskList.Chain(
                new AddEnchantmentTask("VAC_524e", EntityType.CONTROLLER),
                new AddEnchantmentTask("VAC_524e2", EntityType.OP_CONTROLLER),
                new CustomTask(StampTurn)) };
        }

        // 把施放回合记到两张附魔上（附魔实体的 controller 都是施放者，一张在施放者身上、一张在对面的控制器实体上）。
        private static void StampTurn(Game g, Controller c, IEntity s, IPlayable t, TaskStack k)
        {
            foreach (Controller controller in new[] { c, c.Opponent })
                foreach (Enchantment enchantment in controller.AppliedEnchantments ?? new List<Enchantment>())
                    if (enchantment.Card.Id == "VAC_524e" || enchantment.Card.Id == "VAC_524e2")
                        enchantment[CastTurn] = g.Turn;
        }

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 a40390302d8e）。
        [LeagueCard("VAC_524e", 106376, Version = "a40390302d8e")]
        internal static void ConfigureHandEnchantment(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Aura = new Auras.Aura(AuraType.HAND, Effects.SetCost(5)) {
                Condition = SelfCondition.IsSpell,
                RemoveTrigger = (TriggerType.TURN_END, ExpireAtMyNextTurnEnd)
            } };
        }

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 a40390302d8e）。
        [LeagueCard("VAC_524e2", 109149, Version = "a40390302d8e")]
        internal static void ConfigureOpponentHandEnchantment(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Aura = new Auras.Aura(AuraType.OP_HAND, Effects.SetCost(5)) {
                Condition = SelfCondition.IsSpell,
                RemoveTrigger = (TriggerType.TURN_END, ExpireAtMyNextTurnEnd)
            } };
        }
    }
}
