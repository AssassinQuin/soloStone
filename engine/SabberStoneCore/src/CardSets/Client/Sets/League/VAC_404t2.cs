// 夜影花茶（VAC_404t2）单卡行为文件：最后一杯——对随从和英雄各 2 点伤害，打完不再补。
// 挂钩点：LeagueCardAttribute 自动登记；本体与第二杯在 VAC_404.cs、VAC_404t1.cs。
using System.Collections.Generic;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 夜影花茶（VAC_404t2，dbf 108857）：1 费牧师暗影法术，夜影花茶（VAC_404）的最后一杯，不可收集。
    /// 卡面文本「对一个随从造成$2点伤害。对你的英雄造成$2点伤害。（最后一杯！）」。
    /// 规则出处（Hearthstone Wiki 的 Nightshade Tea 页，下载原页读过）：页面无 Rulings，按卡面文本实现；
    /// 最后一杯打完没有下一杯，行为在本文件自己的 Configure 里声明（米米尔隆小工具的写法）。
    /// 读法：与本体同一条（VAC_404.cs）：两段 $2 各吃法强，只能指定随从；自己的英雄那段照结算。
    /// </summary>
    internal static class NightshadeTeaLast
    {
        [LeagueCard("VAC_404t2", 108857, Version = "74d1a116f340")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 } });
            card.Power = new Power {
                PowerTask = ComplexTask.Create(
                    new DamageTask(2, EntityType.TARGET, true),
                    new DamageTask(2, EntityType.HERO, true))
            };
        }
    }
}
