using System.Linq;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Actions;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class DecimatorOlgra
    {

        // 嗜血渴望（REV_934e，dbf 87082）：「Increased stats.」每个受伤随从挂一次的 +1/+1 数值附魔。
        [LeagueCard("REV_934e", EnchantDbfId, Version = "527311761ac6")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(1)) };
        }
    }
}
