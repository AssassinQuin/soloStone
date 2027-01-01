using System.Collections.Generic;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class PowerInfusion
    {

        // 能量灌注（EX1_194e，dbf 61897）：卡表文本「+2/+6。」能量灌注的附魔，沉默可去。
        [LeagueCard("EX1_194e", 61897, Version = "7f8fc0bcc613")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(6)) };
        }
    }
}
