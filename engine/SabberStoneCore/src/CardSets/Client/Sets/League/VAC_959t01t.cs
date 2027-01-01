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

        // 迷情护符（VAC_959t01t，真品）：「直到你的回合结束，夺取一个敌方随从的控制权。」
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 e084ec1633be）。
        [LeagueCard("VAC_959t01t", 108978, Version = "d78196bf32ae")]
        internal static void ConfigureMindControl(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 },
                { PlayReq.REQ_ENEMY_TARGET, 0 }, { PlayReq.REQ_NUM_MINION_SLOTS, 1 } });
            card.Power = new Power {
                PowerTask = ComplexTask.Create(
                    new ControlTask(EntityType.TARGET),
                    new AddEnchantmentTask("VAC_959t01e", EntityType.TARGET))
            };
        }
    }
}
