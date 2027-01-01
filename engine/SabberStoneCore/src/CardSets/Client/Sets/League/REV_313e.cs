using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class PlantedEvidence
    {

        // 收获法术（REV_313e，dbf 77655）：安插证据的减费附魔，卡表文本「Costs (2) less this turn.」，
        // 卡表行自带 TAG_ONE_TURN_EFFECT（338=1），回合结束随一回合效果撤走。
        [LeagueCard("REV_313e", EnchantDbfId, Version = "3e20a19de1ec")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(2)) };
        }
    }
}
