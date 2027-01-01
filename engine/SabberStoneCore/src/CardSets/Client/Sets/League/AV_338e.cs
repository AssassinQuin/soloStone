using System.Collections.Generic;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Effects;
using SabberStoneCore.Triggers;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class HoldTheBridge
    {

        // 士气高涨（AV_338e，dbf 74887）：卡表文本「+2/+1。」坚守桥梁的附魔，沉默可去。
        [LeagueCard("AV_338e", 74887, Version = "ab76b66471a0")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(1)) };
        }
    }
}
