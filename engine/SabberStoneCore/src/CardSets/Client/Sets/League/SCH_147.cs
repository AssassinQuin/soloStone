using System;
using System.Linq;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 骨网之卵（SCH_147，dbf 59605）：2 费 0/2 的术士随从，卡表文本「亡语：召唤两只2/1的蜘蛛。
    /// 如果你弃掉这张牌，触发其亡语。」
    /// 规则出处（Hearthstone Wiki 的 Boneweb Egg 页，2026-12-15 下载原页读过）：卡面即全部，
    /// 补丁记录里只有 18.0 新增一条，Notes 没有。
    /// 亡语的两只蜘蛛按召唤计（SummonTask 自己停在满场，能放几只放几只）；死在场上放死掉的位置
    /// （SummonSide.DEATHRATTLE）。弃牌路径走 DISCARD 事件（TriggerActivation.HAND、来源 SELF，
    /// 同炉石燃料 FurnaceFuel 的写法），从手里弃掉时蜘蛛按默认位置（最右）进场；满场时同样放不下就不放。
    /// 衍生物骨网蜘蛛（SCH_147t，dbf 60256）：1 费 2/1 的野兽，白板，没有文本。
    /// </summary>
    internal static class BonewebEgg
    {
        internal const int DbfId = 59605;
        internal const int SpiderDbfId = 60256;
        internal const string SpiderId = "SCH_147t";

        [LeagueCard("SCH_147", DbfId, Version = "c394dfd4e8ea")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                DeathrattleTask = new SummonTask(SpiderId, 2, SummonSide.DEATHRATTLE),
                Trigger = new Trigger(TriggerType.DISCARD) {
                    TriggerActivation = TriggerActivation.HAND,
                    TriggerSource = TriggerSource.SELF,
                    SingleTask = new SummonTask(SpiderId, 2, SummonSide.DEFAULT)
                }
            };
        }

        [LeagueCard(SpiderId, SpiderDbfId, Version = "c0ca2414ce10")]
        internal static void ConfigureSpider(Card card)
        {
            // 白板衍生物：数值由定义行来，没有行为。
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
        }
    }
}
