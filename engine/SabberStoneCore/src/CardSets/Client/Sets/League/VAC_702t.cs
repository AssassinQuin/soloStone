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
    internal static partial class MarinTheManager
    {

        // 扎罗格的王冠（VAC_702t）：发现一张传说随从，召唤它的两个复制。上游的寻宝宝藏 LOOT_998j 是同一张
        // 效果（发现本身按 SUMMON 结算召唤第一只，回答后的复制任务召唤第二只），照抄它的脚本；
        // 场上至少要有一个空位（REQ_NUM_MINION_SLOTS）。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 8813b83004a4）。
        [LeagueCard("VAC_702t", 114400, Version = "91d4be86b40e")]
        internal static void ConfigureCrown(Card card)
        {
            Token(card);
            card.SetPlayRequirements(new Dictionary<PlayReq, int> { [PlayReq.REQ_NUM_MINION_SLOTS] = 1 });
            card.Power = new Power { PowerTask = new DiscoverTask(DiscoverType.LEGENDARY_MINIONS,
                new CopyTask(EntityType.TARGET, Zone.PLAY)) };
        }
    }
}
