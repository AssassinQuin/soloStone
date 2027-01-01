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
    internal static partial class SeekGuidance
    {

        /// <summary>
        /// 圣徒泽瑞拉（SW_433t3，dbf 65723）：5 费 7/7 嘲讽，卡表文本「嘲讽，战吼：将净化的碎片洗入你的牌库。」
        /// 种族德莱尼是行里的 CARDRACE=2（页面补丁 31.0.0.210009 改的）。数值和嘲讽都在行里，战吼洗入净化的碎片
        /// （写法同 FinalShowdown 的洗下一段）。
        /// </summary>
        [LeagueCard("SW_433t3", XyrellaDbfId, Version = "1556fe376076")]
        internal static void ConfigureXyrella(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) =>
                Generic.ShuffleIntoDeck(c, s, Entity.FromCard(c, Cards.FromId(ShardId)))) };
        }
    }
}
