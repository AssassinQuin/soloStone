// 夜影花茶（VAC_404）单卡行为文件：第一杯——对随从和英雄各 2 点伤害，打完下一杯进手牌。
// 挂钩点：LeagueCardAttribute 自动登记；后两杯在各自的单卡文件（VAC_404t1.cs、VAC_404t2.cs）。
using System.Collections.Generic;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 夜影花茶（VAC_404，dbf 106521）：1 费牧师普通暗影法术（度假岛的三杯饮料）。
    /// 卡面文本「对一个随从造成$2点伤害。对你的英雄造成$2点伤害。（还剩3杯！）」。
    /// 规则出处（Hearthstone Wiki 的 Nightshade Tea 页，下载原页读过）：页面无 Rulings，按卡面文本实现。
    /// 这瓶茶共三杯，打出去一杯就补一杯（杯数含本杯）：3 杯 → 还剩 2 杯（VAC_404t1）→
    /// 最后一杯（VAC_404t2）→ 到头。
    /// 读法：两段伤害各走 DamageTask（$2 吃法强），只能指定随从（REQ_TARGET_TO_PLAY + REQ_MINION_TARGET，
    /// 敌我随从都行——重演真局里 t1 打的是自己场的随从）；打完补的一杯进手牌（重演实测：真局里 VAC_404
    /// 打完后 VAC_404t1 从手牌打出、牌库数没动，与银樽海韵、“健康”饮品的同一条），手牌满那一杯进墓地
    /// （AddCardTo 的既有处理）；自己的英雄那段照结算，正好把自己打到 0 就输。
    /// </summary>
    internal static class NightshadeTea
    {
        [LeagueCard("VAC_404", 106521, Version = "5b0ad191eac1")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 } });
            card.Power = new Power {
                PowerTask = ComplexTask.Create(
                    new DamageTask(2, EntityType.TARGET, true),
                    new DamageTask(2, EntityType.HERO, true),
                    new AddCardTo("VAC_404t1", EntityType.HAND))
            };
        }
    }
}
