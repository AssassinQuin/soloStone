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
    internal static partial class BonewebEgg
    {

        [LeagueCard("SCH_147t", SpiderDbfId, Version = "979dc2b4e65c")]
        internal static void ConfigureSpider(Card card)
        {
            // 白板衍生物：数值由定义行来，没有行为。
            card.Implemented = true;
        }
    }
}
