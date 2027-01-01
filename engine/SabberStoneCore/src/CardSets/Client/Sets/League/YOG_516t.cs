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

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class YoggSaronUnleashed
    {

        // 混沌统治（YOG_516t，dbf 101035）：「获得一个敌方随从的控制权。」引擎自己的控制路径（ControlTask，照
        // 冒牌上帝卡扎库斯、骗子葛拉克朗的写法）。
        [LeagueCard("YOG_516t", 101035, Version = "e94727114709")]
        internal static void ConfigureReign(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                [PlayReq.REQ_TARGET_TO_PLAY] = 0, [PlayReq.REQ_MINION_TARGET] = 0, [PlayReq.REQ_ENEMY_TARGET] = 0 });
            card.Power = new Power { PowerTask = new ControlTask(EntityType.TARGET) };
        }
    }
}
