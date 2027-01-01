// 死亡骑士多卡聚合文件（拆单卡走 LegacyConvert --rename-single 批次）；[LeagueCard] 反射自动注册。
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
    internal static partial class BloodBoil
    {

        // RLK_730e：「在你的对手回合结束时，受到2点伤害。」（随从口中的对手就是沸腾的施法者。）
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 0071c57d943f）。
        [LeagueCard("RLK_730e", 96195, Version = "0071c57d943f")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_END) {
                EitherTurn = true,
                OwnerCondition = new SelfCondition(p => p is Enchantment e && e.Controller == e.Game.CurrentPlayer),
                SingleTask = new CustomTask((game, controller, source, target, stack) => {
                    if (!(source is Enchantment enchantment) || !(enchantment.Target is Minion minion) ||
                        minion.Zone != minion.Controller.BoardZone) return;
                    int before = minion.Damage;
                    new EffectContext(game, controller.Id, source.Id, target?.Id, stack)
                        .Damage(minion.Id, 2);
                    // 吸血：这 2 点里真正打掉的（致命伤只算到死为止），给施法者的英雄回血。
                    int dealt = Math.Min(2, minion.Card.Health - before);
                    if (dealt > 0 && ((IPlayable)source).Card[GameTag.LIFESTEAL] == 1)
                        HealingRules.Lifesteal((IPlayable)source, dealt);
                }) } };
        }
    }
}
