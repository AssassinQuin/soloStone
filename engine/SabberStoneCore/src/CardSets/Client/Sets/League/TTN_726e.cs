// 焦油飞溅（TTN_726）：先叠加本回合随从受伤倍率，再结算目标伤害。
using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class TarSlick
    {

        /// <summary>登记焦油飞溅的附魔定义及其回合期限。</summary>
        [LeagueCard("TTN_726e", 97734, Version = "d55ba8cb3ba5")]
        internal static void ConfigureOily(Card card)
        {
            card.Implemented = true;
            card.Tags[GameTag.TAG_ONE_TURN_EFFECT] = 1;
        }
    }
}
