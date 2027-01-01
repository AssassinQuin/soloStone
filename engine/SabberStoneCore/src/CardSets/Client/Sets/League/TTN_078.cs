// 猎人多卡聚合文件（拆单卡走 LegacyConvert --rename-single 批次）；[LeagueCard] 反射自动注册。
﻿using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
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
    internal static partial class ObserverOfMyths
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 ea9f726c0a42）。
        [LeagueCard("TTN_078", 97047, Version = "e89ee99e4e5e")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.AFTER_SUMMON) {
                TriggerSource = TriggerSource.FRIENDLY,
                // 触发器的 Condition 拿到的是事件源（被召唤的随从），持有者自己的判断走 OwnerCondition。
                Condition = new SelfCondition(source => source is Minion summoned && summoned.Zone == summoned.Controller.BoardZone),
                OwnerCondition = new SelfCondition(owner => owner is Minion self
                    && self.Zone == self.Controller.BoardZone && !self.IsDormant),
                SingleTask = new CustomTask((game, controller, source, target, stack) => {
                    // 触发器任务里 source 是持有者（本随从），事件源（被召唤的随从）作为 target 进来。
                    if (!(source is Minion self) || !(target is Minion summoned) ||
                        summoned.AttackDamage <= self.AttackDamage) return;
                    new AddEnchantmentTask(EnchantId, EntityType.MINIONS).Process(game, controller, source, target, stack);
                }) } };
        }
    }
}
