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
    internal static partial class ColdFeet
    {

        // JAM_006e：对手手牌里的随从牌 +5 费；对手回合结束即撤。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 eed49c574116）。
        [LeagueCard("JAM_006e", 98391, Version = "a5c2c24543b3")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Aura = new Aura(AuraType.OP_HAND, Effects.AddCost(5)) { Condition = OnlyMinions },
                Trigger = new Trigger(TriggerType.TURN_END) {
                    EitherTurn = true,
                    OwnerCondition = new SelfCondition(p => p is Enchantment e && e.Game.CurrentPlayer != e.Controller),
                    SingleTask = RemoveEnchantmentTask.Task
                }
            };
        }
    }
}
