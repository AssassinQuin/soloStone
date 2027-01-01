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
    internal static partial class ParrotSanctuary
    {

        // VAC_409e：手牌里的战吼随从牌 -1 费；自己打出战吼随从后撤掉并把地标重新开启。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 c8b8c465dfdf）。
        [LeagueCard("VAC_409e", 114950, Version = "c8b8c465dfdf")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Aura = new Aura(AuraType.HAND, Effects.AddCost(-1)) { Condition = BattlecryMinionCard },
                Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD) {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = new SelfCondition(played => played.Card.Type == CardType.MINION
                        && played.Card[GameTag.BATTLECRY] == 1),
                    SingleTask = StateTaskList.Chain(RemoveEnchantmentTask.Task, ReopenLocation) } };
        }
    }
}
