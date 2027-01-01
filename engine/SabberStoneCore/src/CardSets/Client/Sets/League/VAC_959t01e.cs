using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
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
    internal static partial class Griftah
    {

        // 情感之力（VAC_959t01e）：回合结束把被夺走的随从交还给对手。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 73eca14d4c27）。
        [LeagueCard("VAC_959t01e", 108977, Version = "02f7d259cfd7")]
        internal static void ConfigureControlRevert(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.TURN_END) {
                    SingleTask = new ControlTask(EntityType.TARGET, opposite: true)
                }
            };
        }
    }
}
