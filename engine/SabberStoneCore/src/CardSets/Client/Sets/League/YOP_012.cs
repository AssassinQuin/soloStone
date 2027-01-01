using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class Deathwarden
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 bb4f2ab7f302）。
        [LeagueCard("YOP_012", 61950, Version = "901398ceed10")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Trigger = new MultiTrigger(
                    new Trigger(TriggerType.SUMMON) {
                        TriggerSource = TriggerSource.ALL_MINIONS,
                        SingleTask = new CustomTask(Sweep)
                    },
                    new Trigger(TriggerType.AFTER_PLAY_CARD) {
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = new CustomTask(Sweep)
                    },
                    new Trigger(TriggerType.TURN_START) {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask(Sweep)
                    },
                    new Trigger(TriggerType.TURN_START) {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask(Reap)
                    })
            };
        }
    }
}
