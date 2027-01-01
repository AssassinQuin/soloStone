// 玛维·影歌（BT_737）：战吼选一个随从、使其休眠 2 回合；挂钩点在 Actions/DormantRules.Make（本卡不自带休眠定义）。
using SabberStoneCore.Enchants;
using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 玛维·影歌（BT_737，dbf 57197）：4 费 4/3 中立传奇随从。
    /// 卡面文本「战吼： 选择一个随从。使其休眠2回合。」
    /// 规则出处（Hearthstone Wiki 的 Maiev Shadowsong 页，下载原页读过）：页面无 Rulings/Notes，
    /// 机制标签 Battlecry、Dormant-granting、Targeted 确认「战吼选一个目标、目标休眠」，按卡面文本实现。
    /// 读法：休眠 2 回合走引擎现成的 DormantRules.Make（倒计时式：2 回合、无唤醒条件、无监听；
    /// TOY_647 玛瑟里顿未发售版与监狱长玛维 JAIL_850 同一条路）。「2 回合」按休眠随从自己控制方的
    /// 回合开始各减 1（DormantRules.TickControllerStart 只数持有者的回合）；目标敌我不限
    /// （REQ_TARGET_TO_PLAY + REQ_MINION_TARGET 两条出牌条件，不加敌方/友方限制）；目标离场、垂死或
    /// 0 血时 Make 自己返回 false，战吼空过。
    /// </summary>
    internal static class MaievShadowsong
    {
        [LeagueCard("BT_737", 57197, Version = "2071c2598ad3")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // 排除出 Legacy 随机池不需要写：Cards.cs 的随机池过滤已按 LeagueFacts.IsLeagueAdded 排掉新增卡
            // （ExcludeFromLegacyRandomPools 是只读计算属性，骨架模板赋值过它，CS0200）。
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 } });
            card.Power = new Power
            {
                PowerTask = new CustomTask((game, controller, source, target, stack) => {
                    DormantRules.Make(target as Minion, 2, null, source);
                })
            };
        }
    }
}
