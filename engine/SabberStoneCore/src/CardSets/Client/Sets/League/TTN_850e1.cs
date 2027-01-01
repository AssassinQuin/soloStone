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
    internal static partial class Helya
    {

        // TTN_850e1：「疫病不会终结。」对手抽到疫病时再洗一份同名疫病回去。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 e551fdec4c74）。
        [LeagueCard("TTN_850e1", 102033, Version = "e551fdec4c74")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.DRAW) {
                TriggerSource = TriggerSource.ENEMY,
                SingleTask = new CustomTask((game, controller, source, target, stack) => {
                    if (!(target is IPlayable drawn) || !IsPlague(drawn.Card)) return;
                    var victim = controller.Opponent;
                    if (victim.DeckZone.IsFull) return;
                    Generic.ShuffleIntoDeck(victim, source, Entity.FromCard(victim, Cards.FromId(drawn.Card.Id)));
                }) } };
        }
    }
}
