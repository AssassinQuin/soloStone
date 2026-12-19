using System.Collections.Generic;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 月蚀（DMF_057，dbf 61449）：2 费的德鲁伊普通奥术法术，卡表文本「对一个随从造成$3点伤害。在本回合中，你的下一个法术的法力值消耗减少（2）点。」
    /// 规则出处（Hearthstone Wiki 的 Lunar Eclipse 页，2026-12-19 下载原页读过）：卡面「Deal 3 damage to a minion. Your next
    /// spell this turn costs (2) less.」；补丁记录读到最后一条是 Patch 20.0.0.77662（2021-03-25）法术学派改为奥术，之后没有改动。
    /// 页面没有备注一节。
    /// 伤害是对一个随从的目标伤害（REQ_TARGET_TO_PLAY + REQ_MINION_TARGET），走引擎的 DamageTask（$3 是法术伤害位）。
    /// 「下一个法术减（2）费」用卡表里这张卡自己的附魔「下一个你施放的法术法力值消耗减少（2）点」（DMF_057o，dbf 61457）：
    /// 它挂在控制者身上，带一张手牌光环（只算法术，ReduceCost(2)），在「施放法术」的事件上整个撤掉——所以正在被打出的那个
    /// 法术也吃到减费（出牌路径先算费用、后发施法事件）。撤的条件再加「施法者是当前玩家」：光环只在本回合存在（下面），
    /// 本回合里能施放法术的只有当前玩家自己，对手回合里残留的撤不掉也算不到。
    /// 「本回合」过期：附魔申报 TAG_ONE_TURN_EFFECT，回合结束时随引擎的一回合附魔一起清（Model/Entities/Enchantment 的
    /// OneTurnEffectEnchantments）——没等到下一个法术也在回合末消失。
    /// 写法同 CORE 的 Preparation（CorePreparation.ConfigureDiscount 的手牌光环）与责难（Sets/League/Rebuke.cs 的
    /// 「法术挂控制者附魔、附魔背光环」）。
    /// </summary>
    internal static class LunarEclipse
    {
        [LeagueCard("DMF_057", 61449, Version = "99174b7814d4")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 } });
            card.Power = new Power {
                PowerTask = ComplexTask.Create(
                    new DamageTask(3, EntityType.TARGET),
                    new AddEnchantmentTask("DMF_057o", EntityType.CONTROLLER))
            };
        }

        // 月蚀的附魔（DMF_057o，dbf 61457）：「The next spell you cast costs (2) less.」只作为月蚀的附魔出现。
        [LeagueCard("DMF_057o", 61457, Version = "0e183867a34d")]
        internal static void ConfigureDiscount(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Tags[GameTag.TAG_ONE_TURN_EFFECT] = 1;
            card.Power = new Power {
                Aura = new Aura(AuraType.HAND, Effects.ReduceCost(2)) {
                    Condition = SelfCondition.IsSpell,
                    RemoveTrigger = (TriggerType.CAST_SPELL, SelfCondition.IsCurrentPlayer)
                }
            };
        }
    }
}
