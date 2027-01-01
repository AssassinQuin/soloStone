// ULD_208 的联赛单卡行为文件：[LeagueCard] 反射自动注册，挂钩点见 LeagueCardAttribute。
﻿using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 卡塔图防御者（ULD_208，dbf 53409）：6 费 3/4 的中立稀有随从，亡灵。卡表文本「嘲讽，复生。亡语：为你的英雄恢复#3点生命值。」
    /// 规则出处（Hearthstone Wiki 的 Khartut Defender 页，2026-12-14 下载原页读过）：卡面「Deathrattle: Restore 3 Health to your
    /// hero.」；补丁记录里卡面的最后一条改动是「Patch 25.0.0.158725 (2022-11-29): Minion type is now Undead (previously: no minion type).」；
    /// 页面没有备注一节。
    /// 定义在引擎自带的卡牌文件里，数值和卡表一致，所以联赛没有它的行、没有指纹可钉：挂无版本 [LeagueCard] 自动注册。
    /// 嘲讽和复生在定义标签里；亡语回 3 点血，按生命上限封顶。死亡结算里亡语先于复生（Model/Game.cs 的 GraveYard）。
    /// </summary>
    internal static class KhartutDefender
    {
        internal const int DbfId = 53409;

        [LeagueCard("ULD_208", 53409, UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { DeathrattleTask = new HealTask(3, EntityType.HERO) };
        }
    }
}
