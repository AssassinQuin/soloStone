using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class AldorAttendant
    {

        // 奥尔多侍从（BT_020e，dbf 57473）：卡表文本「Reduced Cost.」。本局对战中圣契费用减 1，手牌和牌库里。
        [LeagueCard("BT_020e", 57473, Version = "20e54ec310c8")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Aura = FamilyRules.CostLess(CardFamily.Libram, 1) };
        }
    }
}
